using Telemavix.Core.Overlay;
using Telemavix.Core.Telemetry;
using static Telemavix.Core.Overlay.OverlayRenderer;

namespace Telemavix.Tests.Overlay;

/// <summary>The GPS alert widget: on screen only while the GPS has something to say.</summary>
[TestClass]
public sealed class GpsAlertTests
{
	private const double Hz = 30;

	/// <summary>`seconds` at Hz with a fix everywhere, then shaped by `shape`.</summary>
	private static List<DerivedFrame> Frames(double seconds, Func<TelemetryFrame, TelemetryFrame> shape)
	{
		return
		[
			.. Enumerable.Range(0, (int)(seconds * Hz)).Select(i =>
			{
				double t = i / Hz;
				TelemetryFrame raw = shape(new TelemetryFrame(i, t, 50, 20, 200, null, 0, 1, 0));
				return new DerivedFrame(raw, 20, 0, 0, t, 0, 0, new SunPosition(120, 30), 0, 0, 1, 0, 0);
			})
		];
	}

	/// <summary>20 s: no fix from 4 s to 7.5 s, the readings at 8 s corrected.</summary>
	private static List<DerivedFrame> LossAndCorrection()
	{
		return Frames(20, f => f with
		{
			HasGpsFix = f.SampleTimeSeconds is < 4 or >= 7.5,
			GpsCorrected = f.SampleTimeSeconds is >= 8 and < 8.2 ? GpsCorrection.Position : GpsCorrection.None
		});
	}

	private static int DrawnPixels(double seconds, GpsAlertElement? element = null)
	{
		List<DerivedFrame> frames = LossAndCorrection();
		GpsAlertElement alert = element ?? new GpsAlertElement { X = 1920, Y = 400 };
		using var renderer = new OverlayRenderer(3840, 2160, 200, [alert], frames, 20, false);
		byte[] pixels = new byte[renderer.FrameBufferSize()];
		renderer.RenderInto(TelemetryProcessor.FindNearest(frames, seconds), pixels, premultiplied: true);
		int drawn = 0;
		for (int i = 3; i < pixels.Length; i += 4)
		{
			if (pixels[i] > 0) drawn++;
		}

		return drawn;
	}

	[TestMethod]
	public void Shown_WhileLost_AndWhenItsBack_AndAfterACorrection()
	{
		Assert.IsTrue(DrawnPixels(4.5) > 10_000, "the signal lost");
		Assert.IsTrue(DrawnPixels(7.8) > 10_000, "back, for a moment");
		Assert.IsTrue(DrawnPixels(8.5) > 10_000, "a reading corrected");
	}

	[TestMethod]
	public void ItsOwnTimingAndAnimation_AreIgnored()
	{
		var timed = new GpsAlertElement
		{
			X = 1920, Y = 400, AppearAtSeconds = 9, DisappearAtSeconds = 9.5, AnimationType = OverlayAnimationType.SlideUp
		};

		Assert.AreEqual(DrawnPixels(4.5), DrawnPixels(4.5, timed), "drawn the same during the loss, before its own appear time");
		Assert.AreEqual(0, DrawnPixels(2, timed));
	}

	[TestMethod]
	public void Nothing_WhileTheGpsIsFine()
	{
		Assert.AreEqual(0, DrawnPixels(2));
		Assert.AreEqual(0, DrawnPixels(15));
	}

	[TestMethod]
	public void ShortDropout_SaysNothing()
	{
		List<DerivedFrame> frames = Frames(10, f => f with { HasGpsFix = f.SampleTimeSeconds is < 4 or >= 4 + GpsNoticeMinSeconds / 2 });

		Assert.AreEqual(0, FindGpsAlerts(frames).Events.Count);
	}

	[TestMethod]
	public void APause_SaysItIsPausedAndThenResumed_NotThatTheSignalWasLost()
	{
		List<DerivedFrame> frames = Frames(12, f => f.SampleTimeSeconds is >= 3 and < 8 ? f with { HasGpsFix = false, TimerPaused = true } : f);

		List<GpsAlertEvent> events = FindGpsAlerts(frames).Events;

		CollectionAssert.AreEqual(new[] { GpsNotice.Paused, GpsNotice.Resumed }, events.Select(e => e.Notice).ToArray());
		Assert.AreEqual(3, events[0].Start, 1e-9);
		Assert.AreEqual(8, events[0].End, 1e-9);
		Assert.AreEqual(5, events[1].Lasted, 1e-9);
	}

	[TestMethod]
	public void AShortPause_SaysNothing()
	{
		List<DerivedFrame> frames = Frames(10, f => f.SampleTimeSeconds is >= 3 and < 4 ? f with { HasGpsFix = false, TimerPaused = true } : f);

		Assert.AreEqual(0, FindGpsAlerts(frames).Events.Count);
	}

	[TestMethod]
	public void ALossWithinATrack_SaysTheSignalCameBack_ThoughTheRouteRestartsThere()
	{
		List<DerivedFrame> frames = Frames(10, f => f with
		{
			HasGpsFix = f.SampleTimeSeconds is < 4 or >= 8,
			StartsAfterGap = f.FrameNumber == (int)(8 * Hz),
			GapWithinRecording = f.FrameNumber == (int)(8 * Hz)
		});

		CollectionAssert.AreEqual(new[] { GpsNotice.Lost, GpsNotice.Back }, FindGpsAlerts(frames).Events.Select(e => e.Notice).ToArray());
	}

	[TestMethod]
	public void Back_CountsTheLossInRecordingTime_ThroughACut()
	{
		// 4 s of the recording cut out in the middle of a loss: 1 s of it in the output, 5 s in the recording.
		List<DerivedFrame> frames = Frames(10, f => f with
		{
			HasGpsFix = f.SampleTimeSeconds is < 4 or >= 5,
			SourceTimeSeconds = f.SampleTimeSeconds < 4.5 ? f.SampleTimeSeconds : f.SampleTimeSeconds + 4
		});

		List<GpsAlertEvent> events = FindGpsAlerts(frames).Events;

		Assert.AreEqual(2, events.Count);
		Assert.AreEqual(GpsNotice.Lost, events[0].Notice);
		Assert.AreEqual(4, events[0].Since, 1e-9);
		Assert.AreEqual(GpsNotice.Back, events[1].Notice);
		Assert.AreEqual(5, events[1].Start, 1e-9);
		Assert.AreEqual(5, events[1].Lasted, 1e-9);
	}

	[TestMethod]
	public void EachFile_SearchesForItsFirstFix_AndALossBeforeAStopIsNotBack()
	{
		// File 1: no fix until 4 s, lost from 8 s to its end at 12 s. File 2, after a stop: no fix until 16 s.
		List<DerivedFrame> frames = Frames(20, f => f with
		{
			HasGpsFix = f.SampleTimeSeconds is >= 4 and < 8 or >= 16,
			StartsAfterGap = f.FrameNumber == (int)(12 * Hz)
		});

		GpsNotice[] notices = [.. FindGpsAlerts(frames).Events.Select(e => e.Notice)];

		CollectionAssert.AreEqual(new[] { GpsNotice.Searching, GpsNotice.Found, GpsNotice.Lost, GpsNotice.Searching, GpsNotice.Found }, notices);
	}

	[TestMethod]
	[DataRow(GpsShowSecondsDefault)]
	[DataRow(GpsShowSecondsMax)]
	public void ANoticeOfWhatHappened_StaysUpForTheWidgetsTime_ALossForAsLongAsItLasts(double seconds)
	{
		List<GpsAlertEvent> events = FindGpsAlerts(LossAndCorrection(), seconds).Events;

		Assert.AreEqual(3.5, events[0].End - events[0].Start, 0.11);
		Assert.AreEqual(seconds, events[1].End - events[1].Start, 1e-9);
	}

	[TestMethod]
	public void CorrectionsCloseTogether_AreOneNotice()
	{
		List<DerivedFrame> frames = Frames(12, f => f with
		{
			GpsCorrected = f.SampleTimeSeconds switch
			{
				>= 3 and < 3.1 => GpsCorrection.Position,
				>= 4 and < 4.1 => GpsCorrection.Speed,
				>= 9 and < 9.1 => GpsCorrection.Position,
				_ => GpsCorrection.None
			}
		});

		List<GpsAlertEvent> events = FindGpsAlerts(frames).Events;

		Assert.AreEqual(2, events.Count);
		Assert.AreEqual(GpsCorrection.Position | GpsCorrection.Speed, events[0].What);
		Assert.AreEqual(3, events[0].Start, 1e-9);
		Assert.IsTrue(events[0].End > 7, "stays up from the last correction of the run");
		Assert.AreEqual(GpsCorrection.Position, events[1].What);
	}

	[TestMethod]
	public void Repair_MarksWhatItCorrected()
	{
		List<TelemetryFrame> frames =
		[
			.. Enumerable.Range(0, 100).Select(i => new TelemetryFrame(i, i / 10.0, 50 + i * 1.0 / 111_320, 20, 200, null, 0, 1, 0, 10))
		];
		frames[50] = frames[50] with { GpsSpeedMs = 40 };

		List<DerivedFrame> derived = TelemetryProcessor.Process(frames, null);

		Assert.AreEqual(GpsCorrection.Speed, derived[50].Raw.GpsCorrected);
		Assert.IsTrue(derived.Where((_, i) => i != 50).All(f => f.Raw.GpsCorrected == GpsCorrection.None));
	}

	[TestMethod]
	public void OwnText_TakesThePlaceOfTheBuiltIn_LineByLine()
	{
		GpsAlertTexts texts = new GpsAlertTexts().With(GpsAlertMessage.Lost, new GpsAlertText("Sygnał zgubiony"));

		(string[] titles, string[] details) = GpsAlertLines(texts);

		Assert.AreEqual("SYGNAŁ ZGUBIONY", titles[(int)GpsAlertMessage.Lost]);
		Assert.AreEqual(DefaultGpsAlertText(GpsAlertMessage.Lost).Detail!.ToUpperInvariant(), details[(int)GpsAlertMessage.Lost]);
		Assert.AreEqual(DefaultGpsAlertText(GpsAlertMessage.Back).Title!.ToUpperInvariant(), titles[(int)GpsAlertMessage.Back]);
	}

	[TestMethod]
	public void NoLineOfItsOwn_StoredAsNone()
	{
		GpsAlertTexts texts = new GpsAlertTexts().With(GpsAlertMessage.Found, new GpsAlertText("A", "B")).With(GpsAlertMessage.Found, new GpsAlertText());

		Assert.AreEqual(new GpsAlertTexts(), texts);
	}

	[TestMethod]
	public void Panel_FitsALongerOwnText()
	{
		GpsAlertTexts texts = new GpsAlertTexts().With(GpsAlertMessage.Searching, new GpsAlertText(new string('W', 40)));

		Assert.IsTrue(OverlayElementBounds.GpsAlertBox(null, texts).Width > OverlayElementBounds.GpsAlertBox(null, null).Width);
	}

	[TestMethod]
	public void NeedsAFix_SomewhereInTheRecording()
	{
		Assert.IsTrue(OverlayDataRequirements.IsSupported(OverlayElementType.GpsAlert, new OverlayAvailability(true, false, false, false, false)));
		Assert.IsFalse(OverlayDataRequirements.IsSupported(OverlayElementType.GpsAlert, new OverlayAvailability(false, true, true)));
	}
}
