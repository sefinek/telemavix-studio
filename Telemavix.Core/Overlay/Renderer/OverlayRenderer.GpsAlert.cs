using System.Globalization;
using SkiaSharp;
using Telemavix.Core.Localization;
using Telemavix.Core.Telemetry;
using Telemavix.Core.Telemetry.External;

namespace Telemavix.Core.Overlay;

/// <summary>
///     The GPS alert (GpsAlertElement): a panel that says what the GPS is doing while there's something to say - searching for
///     a first fix, the signal lost or the camera's telemetry stopped (for how long, the position held), back (after how long), the recording paused and
///     resumed, or a reading the processing corrected (GpsOutliers) - and fades out after the widget's ShowSeconds. It also says that the scooter or the thermometer
///     disconnected and connected again (SensorNotices). Nothing the rest of the time. The notices come from the whole set of frames once (GpsAlerts), so a frame draws the same whatever was drawn before it.
/// </summary>
public sealed partial class OverlayRenderer
{
	// How long a notice of something that has happened stays up (GpsAlertElement.ShowSeconds), and how long one takes to fade in and out.
	public const double GpsShowSecondsDefault = 4, GpsShowSecondsMin = 2, GpsShowSecondsMax = 10;
	private const double GpsAlertFadeSeconds = 0.35;

	// A shorter stretch without a fix is no loss to a drawn route (GpsLossTracker).
	internal const double GpsLossMinSeconds = 1;

	// A shorter loss or pause says nothing on screen: a flash of "lost" and "back" only distracts, and a tap on pause and resume or the sliver a
	// phone's clock leaves beside a longer pause is no news. The timelines still mark each.
	internal const double GpsNoticeMinSeconds = 3;

	// "{time}" as it is once the lines are in capitals (GpsAlertLines).
	private const string GpsTimeToken = "{TIME}";

	private static readonly SKColor GpsSearchingColor = SKColor.Parse("#4FC3F7");
	private static readonly SKColor GpsLostColor = SKColor.Parse("#F7C51E");
	private static readonly SKColor GpsBackColor = SKColor.Parse("#3DDC84");
	private static readonly SKColor GpsCorrectedColor = SKColor.Parse("#FF8A3D");
	private static readonly SKColor GpsPausedColor = SKColor.Parse("#C9CED6");
	private static readonly SKColor GpsGlyphColor = SKColor.Parse("#111317");

	private static readonly float[] GpsSearchingArcRadii = [10f, 19f];
	private static readonly (float X, float Y)[] GpsTargetTicks = [(0f, -1f), (0f, 1f), (-1f, 0f), (1f, 0f)];

	private readonly SKPaint _gpsAlertPaint = new() { IsAntialias = true };
	// One set per different options, or two alert widgets would throw out each other's and work it out anew in every frame.
	private readonly Dictionary<(double ShowSeconds, bool Scooter, bool Thermometer), GpsAlerts> _gpsAlerts = [];
	private const int GpsAlertSetsKept = 8;
	private GpsAlertLook? _gpsAlertLook;

	internal enum GpsNotice
	{
		Searching,
		Lost,
		Found,
		Back,
		Corrected,
		Paused,
		Resumed,
		TelemetryLost,
		TelemetryBack,
		ScooterLost,
		ScooterBack,
		ThermometerLost,
		ThermometerBack
	}

	/// <summary>
	///     One notice, up from Start until End on the frames' timeline (the output's, after cuts). Since (a loss) and Lasted (how
	///     long the loss before "back" was) are in recording seconds, so a cut through a loss doesn't make it look shorter.
	/// </summary>
	internal readonly record struct GpsAlertEvent(GpsNotice Notice, double Start, double End, double Since, double Lasted, GpsCorrection What);

	/// <summary>The notices in time order, and the stretches they make together (a loss and its "back" run on) - what fades in and out.</summary>
	internal sealed record GpsAlerts(List<GpsAlertEvent> Events, List<(double Start, double End)> Shown);

	/// <summary>The lines (by GpsAlertMessage) and the panel for one font and set of texts - worked out when they change, not every frame.</summary>
	private sealed record GpsAlertLook(string? Family, GpsAlertTexts Texts, SKRect Box, string[] Titles, string[] Details);

	/// <summary>A message's built-in lines, in the interface's language.</summary>
	public static GpsAlertText DefaultGpsAlertText(GpsAlertMessage message)
	{
		return message switch
		{
			GpsAlertMessage.Searching => new GpsAlertText(CoreStrings.Overlay_GpsSearching, CoreStrings.Overlay_GpsSearchingDetail),
			GpsAlertMessage.Lost => new GpsAlertText(CoreStrings.Overlay_GpsLost, CoreStrings.Overlay_GpsLostDetail),
			GpsAlertMessage.Found => new GpsAlertText(CoreStrings.Overlay_GpsFound, CoreStrings.Overlay_GpsAfterDetail),
			GpsAlertMessage.Back => new GpsAlertText(CoreStrings.Overlay_GpsBack, CoreStrings.Overlay_GpsAfterDetail),
			GpsAlertMessage.PositionCorrected => new GpsAlertText(CoreStrings.Overlay_GpsCorrected, CoreStrings.Overlay_GpsPositionDetail),
			GpsAlertMessage.SpeedCorrected => new GpsAlertText(CoreStrings.Overlay_GpsCorrected, CoreStrings.Overlay_GpsSpeedDetail),
			GpsAlertMessage.Paused => new GpsAlertText(CoreStrings.Overlay_GpsPaused, CoreStrings.Overlay_GpsPausedDetail),
			GpsAlertMessage.Resumed => new GpsAlertText(CoreStrings.Overlay_GpsResumed, CoreStrings.Overlay_GpsResumedDetail),
			GpsAlertMessage.TelemetryLost => new GpsAlertText(CoreStrings.Overlay_TelemetryLost, CoreStrings.Overlay_GpsLostDetail),
			GpsAlertMessage.TelemetryBack => new GpsAlertText(CoreStrings.Overlay_TelemetryBack, CoreStrings.Overlay_GpsAfterDetail),
			GpsAlertMessage.ScooterLost => new GpsAlertText(CoreStrings.Overlay_ScooterLost, CoreStrings.Overlay_SensorLostDetail),
			GpsAlertMessage.ScooterBack => new GpsAlertText(CoreStrings.Overlay_ScooterBack, CoreStrings.Overlay_SensorBackDetail),
			GpsAlertMessage.ThermometerLost => new GpsAlertText(CoreStrings.Overlay_ThermometerLost, CoreStrings.Overlay_SensorLostDetail),
			GpsAlertMessage.ThermometerBack => new GpsAlertText(CoreStrings.Overlay_ThermometerBack, CoreStrings.Overlay_SensorBackDetail),
			_ => new GpsAlertText(CoreStrings.Overlay_GpsCorrected, CoreStrings.Overlay_GpsPositionAndSpeedDetail)
		};
	}

	/// <summary>The lines each message is drawn with, by GpsAlertMessage: the user's where set, else the built-in, in capitals like every widget's caption.</summary>
	internal static (string[] Titles, string[] Details) GpsAlertLines(GpsAlertTexts texts)
	{
		// Not a static field: the default preset, built while this class initializes, measures the panel through here.
		GpsAlertMessage[] messages = Enum.GetValues<GpsAlertMessage>();
		string[] titles = new string[messages.Length], details = new string[messages.Length];
		foreach (GpsAlertMessage message in messages)
		{
			GpsAlertText? own = texts.For(message);
			GpsAlertText? builtIn = own is { Title: not null, Detail: not null } ? null : DefaultGpsAlertText(message);
			titles[(int)message] = (own?.Title ?? builtIn!.Title!).ToUpperInvariant();
			details[(int)message] = (own?.Detail ?? builtIn!.Detail!).ToUpperInvariant();
		}

		return (titles, details);
	}

	/// <summary>A detail line with "{time}" at its widest - what the panel's width is measured with.</summary>
	internal static string GpsDetailAtWidest(string detail, GpsAlertMessage message)
	{
		return detail.Replace(GpsTimeToken, message switch
		{
			GpsAlertMessage.Searching or GpsAlertMessage.Lost or GpsAlertMessage.TelemetryLost or GpsAlertMessage.Paused or GpsAlertMessage.Resumed
				or GpsAlertMessage.ScooterLost or GpsAlertMessage.ScooterBack or GpsAlertMessage.ThermometerLost or GpsAlertMessage.ThermometerBack => "000:00",
			GpsAlertMessage.Found or GpsAlertMessage.Back or GpsAlertMessage.TelemetryBack => "0000.0",
			_ => ""
		}, StringComparison.Ordinal);
	}

	internal GpsAlerts GpsAlertsFor(GpsAlertElement element)
	{
		(double Show, bool Scooter, bool Thermometer) options = (Math.Clamp(element.ShowSeconds, GpsShowSecondsMin, GpsShowSecondsMax), element.ShowScooter, element.ShowThermometer);
		if (_gpsAlerts.TryGetValue(options, out GpsAlerts? known)) return known;

		if (_gpsAlerts.Count >= GpsAlertSetsKept) _gpsAlerts.Clear();
		return _gpsAlerts[options] = FindGpsAlerts(_allFrames, options.Show, options.Scooter, options.Thermometer);
	}

	private void DrawGpsAlert(SKCanvas canvas, DerivedFrame frame, GpsAlertElement element)
	{
		double t = frame.Raw.SampleTimeSeconds;
		GpsAlerts alerts = GpsAlertsFor(element);
		if (ActiveGpsNotice(alerts, t) is not { } notice) return;

		float alpha = 1f;
		foreach ((double start, double end) in alerts.Shown)
		{
			if (t < start || t >= end) continue;

			alpha = (float)Math.Clamp(Math.Min((t - start) / GpsAlertFadeSeconds, (end - t) / GpsAlertFadeSeconds), 0, 1);
			break;
		}

		if (alpha <= 0f) return;

		GpsAlertTexts texts = element.Texts ?? new GpsAlertTexts();
		if (_gpsAlertLook is not { } look || look.Family != element.FontFamily || look.Texts != texts)
		{
			(string[] titles, string[] details) = GpsAlertLines(texts);
			_gpsAlertLook = look = new GpsAlertLook(element.FontFamily, texts,
				OverlayElementBounds.GpsAlertBox(element.FontFamily, titles, details), titles, details);
		}

		SKRect box = look.Box;
		const float radius = OverlayElementBounds.GpsAlertHeight / 2;
		int message = (int)MessageOf(notice);
		string title = look.Titles[message];
		string detail = look.Details[message];
		if (detail.Contains(GpsTimeToken, StringComparison.Ordinal))
			detail = detail.Replace(GpsTimeToken, GpsTimeText(notice, frame.Raw.RecordingTimeSeconds), StringComparison.Ordinal);
		SKColor color = GpsNoticeColor(notice.Notice);

		SKPaint fill = PanelFillPaint(element);
		fill.Color = fill.Color.WithAlpha((byte)(fill.Color.Alpha * alpha));
		canvas.DrawRoundRect(box, radius, radius, fill);

		_gpsAlertPaint.Style = SKPaintStyle.Stroke;
		const float inset = OverlayElementBounds.GpsAlertBorder / 2;
		_gpsAlertPaint.StrokeWidth = OverlayElementBounds.GpsAlertBorder;
		_gpsAlertPaint.Color = color.WithAlpha((byte)(150 * alpha));
		canvas.DrawRoundRect(SKRect.Inflate(box, -inset, -inset), radius - inset, radius - inset, _gpsAlertPaint);

		float iconRadius = OverlayElementBounds.GpsAlertIcon / 2;
		var iconCenter = new SKPoint(box.Left + OverlayElementBounds.GpsAlertGap + iconRadius, box.MidY);
		_gpsAlertPaint.Style = SKPaintStyle.Fill;
		_gpsAlertPaint.Color = color.WithAlpha((byte)(255 * alpha));
		canvas.DrawCircle(iconCenter, iconRadius, _gpsAlertPaint);
		DrawGpsGlyph(canvas, notice.Notice, iconCenter, iconRadius, alpha);

		float textX = iconCenter.X + iconRadius + OverlayElementBounds.GpsAlertGap;
		SKColor outline = OutlineColorOf(element);
		DrawOutlined(canvas, title, textX, box.Top + OverlayElementBounds.GpsAlertTitleBaseline,
			TextFont(element, OverlayElementBounds.GpsAlertTitleSize), color, opacity: alpha, outlineColor: outline, outlineWidthScale: element.OutlineWidth);
		DrawOutlined(canvas, detail, textX, box.Top + OverlayElementBounds.GpsAlertDetailBaseline,
			TextFont(element, OverlayElementBounds.GpsAlertDetailSize), TextColorOf(element), opacity: alpha, outlineColor: outline,
			outlineWidthScale: element.OutlineWidth);
	}

	/// <summary>
	///     The notice up at `t`: a loss or a pause while it lasts, otherwise the newest - a correction right after the signal came back is the news.
	///     A scooter or a thermometer has its moment over a loss still going on, which is back on the panel right after.
	/// </summary>
	internal static GpsAlertEvent? ActiveGpsNotice(GpsAlerts alerts, double t)
	{
		GpsAlertEvent? best = null, lasting = null;
		foreach (GpsAlertEvent alert in alerts.Events)
		{
			if (t < alert.Start || t >= alert.End) continue;
			if (alert.Notice is GpsNotice.Searching or GpsNotice.Lost or GpsNotice.TelemetryLost or GpsNotice.Paused) lasting ??= alert;
			else if (best is not { } current || alert.Start >= current.Start) best = alert;
		}

		return best is { } happened && IsSensorNotice(happened.Notice) ? best : lasting ?? best;
	}

	private static bool IsSensorNotice(GpsNotice notice)
	{
		return notice is GpsNotice.ScooterLost or GpsNotice.ScooterBack or GpsNotice.ThermometerLost or GpsNotice.ThermometerBack;
	}

	private static GpsAlertMessage MessageOf(GpsAlertEvent notice)
	{
		return notice.Notice switch
		{
			GpsNotice.Searching => GpsAlertMessage.Searching,
			GpsNotice.Lost => GpsAlertMessage.Lost,
			GpsNotice.Found => GpsAlertMessage.Found,
			GpsNotice.Back => GpsAlertMessage.Back,
			GpsNotice.Paused => GpsAlertMessage.Paused,
			GpsNotice.Resumed => GpsAlertMessage.Resumed,
			GpsNotice.TelemetryLost => GpsAlertMessage.TelemetryLost,
			GpsNotice.TelemetryBack => GpsAlertMessage.TelemetryBack,
			GpsNotice.ScooterLost => GpsAlertMessage.ScooterLost,
			GpsNotice.ScooterBack => GpsAlertMessage.ScooterBack,
			GpsNotice.ThermometerLost => GpsAlertMessage.ThermometerLost,
			GpsNotice.ThermometerBack => GpsAlertMessage.ThermometerBack,
			_ => notice.What switch
			{
				GpsCorrection.Position => GpsAlertMessage.PositionCorrected,
				GpsCorrection.Speed => GpsAlertMessage.SpeedCorrected,
				_ => GpsAlertMessage.PositionAndSpeedCorrected
			}
		};
	}

	private static SKColor GpsNoticeColor(GpsNotice notice)
	{
		return notice switch
		{
			GpsNotice.Searching => GpsSearchingColor,
			GpsNotice.Lost or GpsNotice.TelemetryLost or GpsNotice.ScooterLost or GpsNotice.ThermometerLost => GpsLostColor,
			GpsNotice.Found or GpsNotice.Back or GpsNotice.TelemetryBack or GpsNotice.Resumed or GpsNotice.ScooterBack or GpsNotice.ThermometerBack => GpsBackColor,
			GpsNotice.Paused => GpsPausedColor,
			_ => GpsCorrectedColor
		};
	}

	/// <summary>What "{time}" says at `recordingSeconds`: a loss counting in recording time (like its Since), how long it lasted once it's over.</summary>
	private static string GpsTimeText(GpsAlertEvent notice, double recordingSeconds)
	{
		switch (notice.Notice)
		{
			case GpsNotice.Searching or GpsNotice.Lost or GpsNotice.TelemetryLost or GpsNotice.Paused or GpsNotice.ScooterLost or GpsNotice.ThermometerLost:
				return Clock(recordingSeconds - notice.Since);
			case GpsNotice.Resumed or GpsNotice.ScooterBack or GpsNotice.ThermometerBack:
				return Clock(notice.Lasted);
			case GpsNotice.Found or GpsNotice.Back or GpsNotice.TelemetryBack:
				return notice.Lasted.ToString("0.0", CultureInfo.InvariantCulture);
			default:
				return "";
		}
	}

	private static string Clock(double seconds)
	{
		// Whole seconds between two frames come out as 8.9999, which would read as 8.
		var span = TimeSpan.FromSeconds(Math.Max(0, Math.Floor(seconds + 0.001)));
		return $"{(int)span.TotalMinutes}:{span.Seconds:00}";
	}

	/// <summary>The icon's mark in the panel's dark: signal waves while searching, "!" lost, a tick back, two bars paused, a triangle resumed, a target corrected.</summary>
	private void DrawGpsGlyph(SKCanvas canvas, GpsNotice notice, SKPoint center, float radius, float alpha)
	{
		_gpsAlertPaint.Color = GpsGlyphColor.WithAlpha((byte)(255 * alpha));
		_gpsAlertPaint.StrokeCap = SKStrokeCap.Round;
		_gpsAlertPaint.StrokeJoin = SKStrokeJoin.Round;
		float unit = radius / 32;
		switch (notice)
		{
			case GpsNotice.Searching:
				_gpsAlertPaint.Style = SKPaintStyle.Stroke;
				_gpsAlertPaint.StrokeWidth = 4.5f * unit;
				var dot = new SKPoint(center.X, center.Y + 12 * unit);
				foreach (float r in GpsSearchingArcRadii)
				{
					var arc = new SKRect(dot.X - r * unit, dot.Y - r * unit, dot.X + r * unit, dot.Y + r * unit);
					canvas.DrawArc(arc, 225, 90, false, _gpsAlertPaint);
				}

				_gpsAlertPaint.Style = SKPaintStyle.Fill;
				canvas.DrawCircle(dot, 4 * unit, _gpsAlertPaint);
				break;
			case GpsNotice.Lost or GpsNotice.TelemetryLost or GpsNotice.ScooterLost or GpsNotice.ThermometerLost:
				_gpsAlertPaint.Style = SKPaintStyle.Fill;
				canvas.DrawRoundRect(SKRect.Create(center.X - 3.5f * unit, center.Y - 17 * unit, 7 * unit, 22 * unit), 3.5f * unit, 3.5f * unit, _gpsAlertPaint);
				canvas.DrawCircle(center.X, center.Y + 13 * unit, 4.2f * unit, _gpsAlertPaint);
				break;
			case GpsNotice.Found or GpsNotice.Back or GpsNotice.TelemetryBack or GpsNotice.ScooterBack or GpsNotice.ThermometerBack:
				_gpsAlertPaint.Style = SKPaintStyle.Stroke;
				_gpsAlertPaint.StrokeWidth = 6 * unit;
				canvas.DrawLine(center.X - 12 * unit, center.Y + 1 * unit, center.X - 3 * unit, center.Y + 10 * unit, _gpsAlertPaint);
				canvas.DrawLine(center.X - 3 * unit, center.Y + 10 * unit, center.X + 13 * unit, center.Y - 9 * unit, _gpsAlertPaint);
				break;
			case GpsNotice.Paused:
				_gpsAlertPaint.Style = SKPaintStyle.Fill;
				canvas.DrawRoundRect(SKRect.Create(center.X - 11 * unit, center.Y - 14 * unit, 8 * unit, 28 * unit), 3 * unit, 3 * unit, _gpsAlertPaint);
				canvas.DrawRoundRect(SKRect.Create(center.X + 3 * unit, center.Y - 14 * unit, 8 * unit, 28 * unit), 3 * unit, 3 * unit, _gpsAlertPaint);
				break;
			case GpsNotice.Resumed:
				_gpsAlertPaint.Style = SKPaintStyle.Fill;
				using (var triangle = new SKPathBuilder())
				{
					triangle.MoveTo(center.X - 8 * unit, center.Y - 14 * unit);
					triangle.LineTo(center.X + 15 * unit, center.Y);
					triangle.LineTo(center.X - 8 * unit, center.Y + 14 * unit);
					triangle.Close();
					using SKPath play = triangle.Detach();
					canvas.DrawPath(play, _gpsAlertPaint);
				}

				break;
			default:
				_gpsAlertPaint.Style = SKPaintStyle.Stroke;
				_gpsAlertPaint.StrokeWidth = 4 * unit;
				canvas.DrawCircle(center, 10 * unit, _gpsAlertPaint);
				foreach ((float dx, float dy) in GpsTargetTicks)
					canvas.DrawLine(center.X + dx * 14 * unit, center.Y + dy * 14 * unit, center.X + dx * 20 * unit, center.Y + dy * 20 * unit, _gpsAlertPaint);
				_gpsAlertPaint.Style = SKPaintStyle.Fill;
				canvas.DrawCircle(center, 3.5f * unit, _gpsAlertPaint);
				break;
		}
	}

	/// <summary>
	///     Every notice over the frames: each stretch without a fix of at least GpsNoticeMinSeconds (searching before a file's
	///     first one - the recording's start or after a stop - lost otherwise; a paused timer is no loss) and its end ("back"), each pause just as long
	///     and its end ("resumed"), and each run of corrected readings - those closer together than a notice stays up are one
	///     notice. A loss and corrections never run across a gap between files. Frames without a single fix have nothing to say about the GPS.
	/// </summary>
	internal static GpsAlerts FindGpsAlerts(IReadOnlyList<DerivedFrame> frames, double showSeconds = GpsShowSecondsDefault, bool scooter = true, bool thermometer = true)
	{
		List<GpsAlertEvent> events = SensorNotices(frames, showSeconds, scooter, thermometer);
		bool anyFix = frames.Any(f => f.Raw.HasGpsFix);
		int lossStart = -1, pauseStart = -1, correctedStart = -1, lastCorrected = -1;
		bool hadFix = false;
		GpsCorrection what = GpsCorrection.None;
		for (int i = 0; i <= frames.Count; i++)
		{
			TelemetryFrame? raw = i < frames.Count ? frames[i].Raw : null;
			bool newFile = raw is { StartsAfterGap: true, GapWithinRecording: false };

			if (pauseStart >= 0 && raw is not { TimerPaused: true })
			{
				TelemetryFrame first = frames[pauseStart].Raw, until = raw ?? frames[^1].Raw;
				double lasted = until.RecordingTimeSeconds - first.RecordingTimeSeconds;
				if (lasted >= GpsNoticeMinSeconds)
				{
					events.Add(new GpsAlertEvent(GpsNotice.Paused, first.SampleTimeSeconds, until.SampleTimeSeconds, first.RecordingTimeSeconds, 0, GpsCorrection.None));
					if (raw is not null)
						events.Add(new GpsAlertEvent(GpsNotice.Resumed, until.SampleTimeSeconds, until.SampleTimeSeconds + showSeconds, 0, lasted, GpsCorrection.None));
				}

				pauseStart = -1;
			}

			if (lossStart >= 0 && (raw is null || raw.HasGpsFix || raw.TimerPaused || newFile))
			{
				TelemetryFrame first = frames[lossStart].Raw, until = raw ?? frames[^1].Raw;
				double lasted = until.RecordingTimeSeconds - first.RecordingTimeSeconds;
				if (lasted >= GpsNoticeMinSeconds)
				{
					// Named by how it began: telemetry that stopped coming says so, whatever the position did before it.
					GpsNotice lost = first.TelemetryFrozen ? GpsNotice.TelemetryLost : hadFix ? GpsNotice.Lost : GpsNotice.Searching;
					GpsNotice back = first.TelemetryFrozen ? GpsNotice.TelemetryBack : hadFix ? GpsNotice.Back : GpsNotice.Found;
					events.Add(new GpsAlertEvent(lost, first.SampleTimeSeconds, until.SampleTimeSeconds,
						first.RecordingTimeSeconds, 0, GpsCorrection.None));
					if (raw is { HasGpsFix: true } && !newFile)
					{
						events.Add(new GpsAlertEvent(back, raw.SampleTimeSeconds, raw.SampleTimeSeconds + showSeconds,
							0, lasted, GpsCorrection.None));
					}
				}

				lossStart = -1;
			}

			if (correctedStart >= 0 && (raw is null || raw.GpsCorrected == GpsCorrection.None || newFile))
			{
				double start = frames[correctedStart].Raw.SampleTimeSeconds, end = frames[i - 1].Raw.SampleTimeSeconds + showSeconds;
				// Merged only with the notice still up and nothing else since, so a loss in between keeps its place.
				if (lastCorrected >= 0 && lastCorrected == events.Count - 1 && start <= events[lastCorrected].End)
				{
					events[lastCorrected] = events[lastCorrected] with { End = end, What = events[lastCorrected].What | what };
				}
				else
				{
					events.Add(new GpsAlertEvent(GpsNotice.Corrected, start, end, 0, 0, what));
					lastCorrected = events.Count - 1;
				}

				correctedStart = -1;
				what = GpsCorrection.None;
			}

			if (raw is null) break;

			if (newFile)
			{
				hadFix = false;
				lastCorrected = -1;
			}

			if (anyFix && !raw.HasGpsFix && !raw.TimerPaused && lossStart < 0) lossStart = i;
			if (raw is { HasGpsFix: false, TimerPaused: true } && pauseStart < 0) pauseStart = i;
			if (raw.HasGpsFix) hadFix = true;
			if (raw.GpsCorrected != GpsCorrection.None)
			{
				if (correctedStart < 0) correctedStart = i;
				what |= raw.GpsCorrected;
			}
		}

		events.Sort((a, b) => a.Start.CompareTo(b.Start));
		List<(double Start, double End)> shown = [];
		foreach (GpsAlertEvent alert in events)
		{
			if (shown.Count > 0 && alert.Start <= shown[^1].End) shown[^1] = (shown[^1].Start, Math.Max(shown[^1].End, alert.End));
			else shown.Add((alert.Start, alert.End));
		}

		return new GpsAlerts(events, shown);
	}

	/// <summary>
	///     The scooter or the thermometer that had been giving readings and stopped for at least GpsNoticeMinSeconds, and its return. The loss is up for `showSeconds`
	///     only: a device left behind would otherwise keep the panel up for the rest of the ride. Two devices at once take turns.
	/// </summary>
	private static List<GpsAlertEvent> SensorNotices(IReadOnlyList<DerivedFrame> frames, double showSeconds, bool scooter, bool thermometer)
	{
		List<GpsAlertEvent> found = [];
		if (scooter) FindSensorNotices(found, frames, showSeconds, p => p.Vehicle is not null, GpsNotice.ScooterLost, GpsNotice.ScooterBack);
		if (thermometer) FindSensorNotices(found, frames, showSeconds, p => p.Ambient is not null, GpsNotice.ThermometerLost, GpsNotice.ThermometerBack);

		List<GpsAlertEvent> queued = [];
		foreach (GpsAlertEvent notice in found.OrderBy(n => n.Start))
		{
			double start = notice.Start;
			if (queued.Count > 0 && queued[^1] is var last && last.End > start)
			{
				if (IsScooterNotice(last.Notice) != IsScooterNotice(notice.Notice))
				{
					start = last.End;
				}
				else if (last.Start < start)
				{
					queued[^1] = last with { End = start };
				}
				else
				{
					start = last.Start;
					queued.RemoveAt(queued.Count - 1);
				}
			}

			queued.Add(notice with { Start = start, End = start + showSeconds });
		}

		return queued;
	}

	private static bool IsScooterNotice(GpsNotice notice) => notice is GpsNotice.ScooterLost or GpsNotice.ScooterBack;

	private static void FindSensorNotices(List<GpsAlertEvent> notices, IReadOnlyList<DerivedFrame> frames, double showSeconds, Func<PhoneReading, bool> connected, GpsNotice lost, GpsNotice back)
	{
		bool had = false;
		int lossStart = -1;
		for (int i = 0; i <= frames.Count; i++)
		{
			TelemetryFrame? raw = i < frames.Count ? frames[i].Raw : null;
			// With nothing from the phone at all (a pause, a gap) there's no telling the device's link was lost.
			PhoneReading? phone = raw is { TimerPaused: false } ? raw.Phone : null;
			bool newFile = raw is { StartsAfterGap: true, GapWithinRecording: false }, here = phone is not null && connected(phone);

			if (lossStart >= 0 && (phone is null || here || newFile))
			{
				TelemetryFrame first = frames[lossStart].Raw, until = raw ?? frames[^1].Raw;
				double lasted = until.RecordingTimeSeconds - first.RecordingTimeSeconds;
				if (lasted >= GpsNoticeMinSeconds)
				{
					notices.Add(new GpsAlertEvent(lost, first.SampleTimeSeconds, first.SampleTimeSeconds + showSeconds, first.RecordingTimeSeconds, 0, GpsCorrection.None));
					if (here && !newFile)
						notices.Add(new GpsAlertEvent(back, until.SampleTimeSeconds, until.SampleTimeSeconds + showSeconds, 0, lasted, GpsCorrection.None));
				}

				lossStart = -1;
				had = false;
			}

			if (newFile) had = false;
			if (here) had = true;
			else if (phone is not null && had && lossStart < 0) lossStart = i;
		}
	}
}
