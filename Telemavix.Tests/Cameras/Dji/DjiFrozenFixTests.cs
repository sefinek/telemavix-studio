using Telemavix.Cameras.Dji;
using Telemavix.Core.Overlay;
using Telemavix.Core.Telemetry;

namespace Telemavix.Tests.Cameras.Dji;

[TestClass]
public sealed class DjiFrozenFixTests
{
	private const int Fps = 10;
	private static readonly DateTime Start = new(2026, 11, 30, 10, 32, 0);

	/// <summary>A frame of `seconds` into the recording, with the position and the whole second the camera's GPS data carries.</summary>
	private static TelemetryFrame Frame(int index, double latitude, int second)
	{
		return new TelemetryFrame(index, (double)index / Fps, latitude, 16.4, 113, Start.AddSeconds(second), 0, 0, 1, 0.4);
	}

	[TestMethod]
	public void APositionAndClockHeldForSeconds_AreNoFix_AfterTheFirstSecond()
	{
		// 2 s of travel, 10 s of the same reading, 2 s of travel again.
		List<TelemetryFrame> frames =
		[
			.. Enumerable.Range(0, 20).Select(i => Frame(i, 53 + i * 1e-5, i / Fps)),
			.. Enumerable.Range(20, 100).Select(i => Frame(i, 53.1, 2)),
			.. Enumerable.Range(120, 20).Select(i => Frame(i, 53.2 + i * 1e-5, i / Fps))
		];

		(double start, double end) = DjiFrozenFix.Mark(frames).Single();
		GpsGaps gaps = TelemetryProcessor.FindGpsGaps(frames);
		Assert.IsEmpty(gaps.Losses, "a stopped feed is not listed as a lost signal");
		Assert.AreEqual((start, end), gaps.TelemetryStops.Single());

		Assert.AreEqual(3.0, start, 1e-9);
		Assert.AreEqual(11.9, end, 1e-9);
		Assert.IsTrue(frames.Take(30).All(f => f.HasGpsFix && f.GpsTimestamp is not null && f.GpsSpeedMs is not null));
		Assert.IsTrue(frames.Skip(30).Take(90).All(f => f is { HasGpsFix: false, TelemetryFrozen: true, GpsTimestamp: null, GpsSpeedMs: null, Latitude: 53.1 }));
		Assert.IsTrue(frames.Skip(120).All(f => f.HasGpsFix));

		IEnumerable<OverlayRenderer.GpsNotice> notices = OverlayRenderer.FindGpsAlerts(TelemetryProcessor.Process(frames, camera: null)).Events
			.Select(e => e.Notice).Where(n => n != OverlayRenderer.GpsNotice.Corrected);
		CollectionAssert.AreEqual(new[] { OverlayRenderer.GpsNotice.TelemetryLost, OverlayRenderer.GpsNotice.TelemetryBack }, notices.ToArray(), "a stopped feed is not told as a lost signal");
	}

	[TestMethod]
	public void StandingStill_KeepsTheFix_AsTheClockTicks()
	{
		List<TelemetryFrame> frames = [.. Enumerable.Range(0, 200).Select(i => Frame(i, 53, i / Fps))];

		Assert.IsEmpty(DjiFrozenFix.Mark(frames));
		Assert.IsTrue(frames.All(f => f.HasGpsFix));
	}

	[TestMethod]
	public void ALateSecond_AndAClockStepOfOneFrame_ChangeNothing()
	{
		// A second repeated for 1.7 s, then one frame with the clock 6 s back (both seen on real recordings), on a standstill.
		List<TelemetryFrame> frames = [.. Enumerable.Range(0, 80).Select(i => Frame(i, 53, i < 17 ? 0 : i == 45 ? -2 : i / Fps))];

		Assert.IsEmpty(DjiFrozenFix.Mark(frames));
		Assert.IsTrue(frames.All(f => f.HasGpsFix));
	}

	[TestMethod]
	public void AMovingPositionUnderAStoppedClock_IsLeftAlone()
	{
		List<TelemetryFrame> frames = [.. Enumerable.Range(0, 100).Select(i => Frame(i, 53 + i * 1e-5, 0))];

		Assert.IsEmpty(DjiFrozenFix.Mark(frames));
	}

	[TestMethod]
	public void AFeedStillStoppedAtTheEnd_IsMarkedToTheLastFrame()
	{
		List<TelemetryFrame> frames = [.. Enumerable.Range(0, 100).Select(i => Frame(i, 53, 0))];

		Assert.AreEqual((1.0, 9.9), DjiFrozenFix.Mark(frames).Single());
		Assert.IsEmpty(DjiFrozenFix.Mark([]));
	}
}
