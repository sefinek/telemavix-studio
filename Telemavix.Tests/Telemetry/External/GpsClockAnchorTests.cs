using Telemavix.Core.Telemetry;
using Telemavix.Core.Telemetry.External;
using Telemavix.Tracks;

namespace Telemavix.Tests.Telemetry.External;

[TestClass]
public sealed class GpsClockAnchorTests
{
	private static readonly DateTime TrackStart = new(2026, 10, 21, 14, 20, 49, DateTimeKind.Utc);
	private const double Fps = 25;
	private const double DegreesPerSecond = 5 * 9e-6;

	private static ExternalTrack Track(double degreesPerSecond = DegreesPerSecond)
	{
		return new ExternalTrack(Enumerable.Range(0, 120).Select(s => new ExternalTrackPoint(TrackStart.AddSeconds(s), 53.1 + s * degreesPerSecond, 18.9, 80, 5)));
	}

	/// <summary>A minute of video starting `startSeconds` into the ride, its GPS clock `clockOffSeconds` ahead of the true one.</summary>
	private static List<TelemetryFrame> Frames(double startSeconds, double clockOffSeconds = 0, bool fix = true, double degreesPerSecond = DegreesPerSecond)
	{
		return
		[
			.. Enumerable.Range(0, (int)(60 * Fps)).Select(f => new TelemetryFrame(f, f / Fps, 53.1 + (startSeconds + f / Fps) * degreesPerSecond, 18.9, 80,
				TrackStart.AddSeconds(startSeconds + clockOffSeconds + f / Fps), 0, 0, 1, HasGpsFix: fix))
		];
	}

	[TestMethod]
	public void TheRecordingsGpsTimePlacesItOnTheTrack_AheadOfTheCamerasClock()
	{
		TrackAlignment? proposed = ExternalTrackSource.Propose(Frames(30), Fps, TrackStart.AddSeconds(37), Track());

		Assert.AreEqual(TrackAlignmentMethod.GpsClock, proposed?.Method);
		Assert.AreEqual(0, (proposed!.VideoStartUtc - TrackStart.AddSeconds(30)).TotalSeconds, 1e-3);
		Assert.IsTrue(proposed.NeedsVerification);
	}

	[TestMethod]
	public void ARecordingWithNoMovementIsPlacedToo()
	{
		Assert.IsNotNull(ExternalTrackSource.GpsClockAnchor(Frames(30, degreesPerSecond: 0), Track(0)));
	}

	[TestMethod]
	public void ARecordingStartedBeforeTheTrackIsPlacedByThePartTheyShare()
	{
		Assert.AreEqual(0, (ExternalTrackSource.GpsClockAnchor(Frames(-20), Track())!.Value - TrackStart.AddSeconds(-20)).TotalSeconds, 1e-3);
	}

	[TestMethod]
	public void AClockThatPutsTheTwoInDifferentPlacesIsNotUsed()
	{
		Assert.IsNull(ExternalTrackSource.GpsClockAnchor(Frames(30, clockOffSeconds: 25), Track()), "125 m apart at every moment");
		Assert.IsNull(ExternalTrackSource.GpsClockAnchor(Frames(30, clockOffSeconds: 3600), Track()), "an hour off, outside the track");
	}

	[TestMethod]
	public void AtWalkingPaceAClockHalfAMinuteOffIsNotUsed_ThoughThePositionsStayClose()
	{
		const double walking = 1.4 * 9e-6;

		Assert.IsNull(ExternalTrackSource.GpsClockAnchor(Frames(30, clockOffSeconds: 30, degreesPerSecond: walking), Track(walking)), "42 m apart, and a shift of 30 s fits exactly");
		Assert.IsNotNull(ExternalTrackSource.GpsClockAnchor(Frames(30, clockOffSeconds: 1, degreesPerSecond: walking), Track(walking)));
	}

	[TestMethod]
	public void ASecondOfDelayAtRoadSpeedIsStillAccepted()
	{
		const double road = 25 * 9e-6;

		Assert.IsNotNull(ExternalTrackSource.GpsClockAnchor(Frames(30, clockOffSeconds: 1, degreesPerSecond: road), Track(road)));
	}

	[TestMethod]
	public void WithoutPositionsOnBothSidesTheTimeAloneIsNotEnough()
	{
		var readings = new ExternalTrack([], phoneSamples: Enumerable.Range(0, 120).Select(s => new ExternalPhoneSample(TrackStart.AddSeconds(s), new PhoneReading(Ambient: new AmbientTelemetry(20)))));

		Assert.IsNull(ExternalTrackSource.GpsClockAnchor(Frames(30, fix: false), Track()));
		Assert.IsNull(ExternalTrackSource.GpsClockAnchor(Frames(30), readings));
		Assert.IsNull(ExternalTrackSource.GpsClockAnchor([.. Frames(30).Select(f => f with { GpsTimestamp = null })], Track()));
	}

	[TestMethod]
	public void TheScooterAndTheThermometerAreAddedToTheRecordingsOwnGps()
	{
		var reading = new PhoneReading(Vehicle: new VehicleTelemetry(BatteryPercent: 80), Ambient: new AmbientTelemetry(20.5, 66));
		var track = new ExternalTrack(Enumerable.Range(0, 120).Select(s => new ExternalTrackPoint(TrackStart.AddSeconds(s), 53.1 + s * DegreesPerSecond + 5e-5, 18.9, 95, 5, Phone: reading)));
		List<TelemetryFrame> camera = Frames(30);

		IReadOnlyList<TelemetryFrame> merged = new ExternalTrackSource("ride.fit", FromTrack: TrackOverlap.None).Resolve(camera, Fps, null, track) is { } sync
			? ExternalTrackMerge.Apply(camera, track, sync, TrackOverlap.None)
			: [];

		Assert.HasCount(camera.Count, merged);
		for (int i = 0; i < merged.Count; i++)
		{
			Assert.AreEqual(camera[i].Latitude, merged[i].Latitude);
			Assert.AreEqual(80, merged[i].AltitudeMeters);
			Assert.AreEqual(80, merged[i].Phone!.Vehicle!.BatteryPercent);
			Assert.AreEqual(20.5, merged[i].AmbientTemperatureCelsius);
		}
	}
}
