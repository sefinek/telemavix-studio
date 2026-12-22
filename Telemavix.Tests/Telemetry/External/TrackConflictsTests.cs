using Telemavix.Core.Overlay;
using Telemavix.Core.Telemetry;
using Telemavix.Core.Telemetry.External;
using Telemavix.Tracks;

namespace Telemavix.Tests.Telemetry.External;

[TestClass]
public sealed class TrackConflictsTests
{
	private static readonly DateTime T0 = new(2026, 10, 21, 14, 20, 49, DateTimeKind.Utc);
	private static readonly TrackSynchronization Sync = new(new TrackSyncAnchor(0, T0));

	private static List<TelemetryFrame> Frames(bool fix, double? speed = null, double altitude = 20, double? ambient = null, int? satellites = null)
	{
		return [.. Enumerable.Range(0, 250).Select(i => new TelemetryFrame(i, i / 25.0, fix ? 10 : 0, fix ? 20 : 0, altitude, null, 0.1, 0.2, 0.9, GpsSpeedMs: speed, AmbientTemperatureCelsius: ambient, GpsSatellites: satellites, HasGpsFix: fix))];
	}

	private static ExternalTrack Route(double? altitude = 80, double? temperature = null, int? satellites = null)
	{
		return new ExternalTrack(Enumerable.Range(0, 10).Select(s => new ExternalTrackPoint(T0.AddSeconds(s), 53.1 + s * 1e-4, 18.9, altitude, 4, TemperatureCelsius: temperature, Satellites: satellites)));
	}

	private static ExternalTrack ReadingsOnly(PhoneReading? reading = null)
	{
		return new ExternalTrack([], phoneSamples: Enumerable.Range(0, 10).Select(s => new ExternalPhoneSample(T0.AddSeconds(s), reading ?? new PhoneReading(PressureHectopascals: 990))));
	}

	[TestMethod]
	public void WhatBothHaveIsWhatHasToBeChosen()
	{
		Assert.AreEqual(TrackOverlap.Position | TrackOverlap.Altitude, TrackConflicts.Between(Frames(true), Route()));
		Assert.AreEqual(TrackOverlap.Position | TrackOverlap.Altitude | TrackOverlap.Temperature | TrackOverlap.Satellites,
			TrackConflicts.Between(Frames(true, ambient: 15, satellites: 9), Route(temperature: 20, satellites: 12)));
		Assert.AreEqual(TrackOverlap.Position, TrackConflicts.Between(Frames(true), Route(null)), "the track has no altitude");
	}

	[TestMethod]
	public void WhatOnlyOneSideHasNeedsNoChoice()
	{
		Assert.AreEqual(TrackOverlap.None, TrackConflicts.Between(Frames(false), Route()), "the camera has no fix");
		Assert.AreEqual(TrackOverlap.None, TrackConflicts.Between(Frames(true), ReadingsOnly()), "the track has no route");
		Assert.AreEqual(TrackOverlap.None, TrackConflicts.Between(null, Route()));
		Assert.AreEqual(TrackOverlap.Position | TrackOverlap.Altitude | TrackOverlap.Satellites, TrackConflicts.Track(Route(satellites: 5)), "the kinds a track holds are told on their own");
	}

	[TestMethod]
	public void TheThermometerOfATrackWithNoRoute_CountsAsItsTemperature()
	{
		ExternalTrack track = ReadingsOnly(new PhoneReading(Ambient: new AmbientTelemetry(20.5, 66, 100)));

		Assert.AreEqual(TrackOverlap.Temperature, TrackConflicts.Track(track));
		Assert.AreEqual(TrackOverlap.Temperature, TrackConflicts.Between(Frames(true, ambient: 15), track));
	}

	[TestMethod]
	public void EverythingFromTheTrack_ReplacesThePositionSpeedAndAltitude()
	{
		TelemetryFrame frame = ExternalTrackMerge.Apply(Frames(true, 3), Route(), Sync, TrackOverlap.All)[50];

		Assert.AreEqual(53.1 + 2 * 1e-4, frame.Latitude, 1e-9);
		Assert.AreEqual(80, frame.AltitudeMeters);
		Assert.AreEqual(4, frame.GpsSpeedMs);
	}

	[TestMethod]
	public void EverythingFromTheRecording_KeepsItsGpsAndTakesNothingFromTheTrackWhereTheCameraHasIt()
	{
		TelemetryFrame frame = ExternalTrackMerge.Apply(Frames(true, 3), Route(), Sync, TrackOverlap.None)[50];

		Assert.AreEqual(10, frame.Latitude);
		Assert.AreEqual(20, frame.AltitudeMeters);
		Assert.AreEqual(3, frame.GpsSpeedMs);
	}

	[TestMethod]
	public void ThePositionFromTheTrackWithTheAltitudeFromTheRecording()
	{
		TelemetryFrame frame = ExternalTrackMerge.Apply(Frames(true, 3), Route(), Sync, TrackOverlap.Position)[50];

		Assert.AreEqual(53.1 + 2 * 1e-4, frame.Latitude, 1e-9);
		Assert.AreEqual(20, frame.AltitudeMeters, "the camera's altitude");
	}

	[TestMethod]
	public void TheAltitudeFromTheTrackWithThePositionFromTheRecording()
	{
		TelemetryFrame frame = ExternalTrackMerge.Apply(Frames(true, 3), Route(), Sync, TrackOverlap.Altitude)[50];

		Assert.AreEqual(10, frame.Latitude, "the camera's position");
		Assert.AreEqual(80, frame.AltitudeMeters, "the track's altitude");
	}

	[TestMethod]
	public void ATrackFillsWhatTheRecordingLacks_WhateverIsChosen()
	{
		TelemetryFrame frame = ExternalTrackMerge.Apply(Frames(false), Route(), Sync, TrackOverlap.None)[50];

		Assert.IsTrue(frame.HasGpsFix, "the camera has no fix, so the track's position is used");
		Assert.AreEqual(53.1 + 2 * 1e-4, frame.Latitude, 1e-9);
	}

	[TestMethod]
	public void TheTemperatureAndTheSatellitesFollowTheirOwnChoice()
	{
		ExternalTrack track = Route(temperature: 20, satellites: 12);
		List<TelemetryFrame> camera = Frames(true, ambient: 15, satellites: 9);

		TelemetryFrame fromRecording = ExternalTrackMerge.Apply(camera, track, Sync, TrackOverlap.None)[50];
		TelemetryFrame fromTrack = ExternalTrackMerge.Apply(camera, track, Sync, TrackOverlap.Temperature | TrackOverlap.Satellites)[50];

		Assert.AreEqual(15, fromRecording.AmbientTemperatureCelsius);
		Assert.AreEqual(9, fromRecording.GpsSatellites);
		Assert.AreEqual(20, fromTrack.AmbientTemperatureCelsius);
		Assert.AreEqual(12, fromTrack.GpsSatellites);
		Assert.AreEqual(10, fromTrack.Latitude, "only what was chosen is taken");
	}

	[TestMethod]
	public void ATrackWithNoRoute_CannotBeViewedOnItsOwn()
	{
		Assert.ThrowsExactly<InvalidDataException>(() => TrackOnlyRecording.Create(ReadingsOnly(), new OverlaySettings(), TrackOnlyFormat.Default));
	}

	[TestMethod]
	public void ATrackWithNoRoute_OffersNoFullTelemetry_ThoughItOutlastsTheRecording()
	{
		Assert.IsTrue(ExternalTrackPreview.ExtendsRecording(Route(), Sync, 5));
		Assert.IsFalse(ExternalTrackPreview.ExtendsRecording(ReadingsOnly(), Sync, 5));
	}

	[TestMethod]
	public void ATrackWithNoRoute_NeverReplacesTheCamerasGps_WhateverIsAsked()
	{
		List<TelemetryFrame> merged = ExternalTrackMerge.Apply(Frames(true, 3), ReadingsOnly(), Sync, TrackOverlap.All);

		Assert.IsTrue(merged.All(f => f.HasGpsFix && f.Latitude == 10 && f.Longitude == 20 && f.GpsSpeedMs == 3));
		Assert.AreEqual(990, merged[50].Phone!.PressureHectopascals, "its readings are added");
	}

	[TestMethod]
	public void TheThermometersTemperatureOfATrackWithNoRoute_BecomesTheFramesAmbientTemperature()
	{
		ExternalTrack track = ReadingsOnly(new PhoneReading(Ambient: new AmbientTelemetry(20.5, 66, 100)));

		TelemetryFrame frame = ExternalTrackMerge.Apply(Frames(true, 3), track, Sync, TrackOverlap.None)[50];

		Assert.AreEqual(20.5, frame.AmbientTemperatureCelsius, "the recording has none, so the thermometer's is used");
		Assert.AreEqual(66, frame.Phone!.Ambient!.HumidityPercent);
	}

	[TestMethod]
	public void AProjectMadeBeforeTheChoice_MeansAllOrNone()
	{
		Assert.AreEqual(TrackOverlap.All, new ExternalTrackSource("a.fit").Selection);
		Assert.AreEqual(TrackOverlap.None, new ExternalTrackSource("a.fit", Supplement: true).Selection);
		Assert.AreEqual(TrackOverlap.Altitude, new ExternalTrackSource("a.fit", FromTrack: TrackOverlap.Altitude).Selection);
	}
}
