namespace Telemavix.Core.Telemetry.External;

/// <summary>
///     The kinds of reading a recording and a track file can both give, so that one has to be chosen over the other: position (with the speed and the time that go with it),
///     altitude, the air temperature, and the satellite count. Used both for what overlaps and for the choice: the kinds in a choice are the ones taken from the track file.
/// </summary>
[Flags]
public enum TrackOverlap
{
	None = 0,
	Position = 1,
	Altitude = 2,
	Temperature = 4,
	Satellites = 8,
	All = Position | Altitude | Temperature | Satellites
}

public static class TrackConflicts
{
	/// <summary>What the camera and the track both have, which is what the user has to choose between. What only one of them has needs no choice: it is used.</summary>
	public static TrackOverlap Between(IReadOnlyList<TelemetryFrame>? frames, ExternalTrack track)
	{
		if (frames is null) return TrackOverlap.None;

		return Camera(frames) & Track(track);
	}

	/// <summary>What the recording's own telemetry holds.</summary>
	public static TrackOverlap Camera(IReadOnlyList<TelemetryFrame> frames)
	{
		TrackOverlap has = TrackOverlap.None;
		if (frames.Any(f => f.HasGpsFix && (f.Latitude != 0 || f.Longitude != 0))) has |= TrackOverlap.Position | TrackOverlap.Altitude;
		if (frames.Any(f => f.AmbientTemperatureCelsius is not null)) has |= TrackOverlap.Temperature;
		if (frames.Any(f => f.GpsSatellites is not null)) has |= TrackOverlap.Satellites;
		return has;
	}

	/// <summary>What the track file holds. A track with no route (a phone's readings without a GPS signal) has no position or altitude.</summary>
	public static TrackOverlap Track(ExternalTrack track)
	{
		TrackOverlap has = TrackOverlap.None;
		if (track.HasPositions)
		{
			has |= TrackOverlap.Position;
			if (track.Points.Any(p => p.AltitudeMeters is not null)) has |= TrackOverlap.Altitude;
		}

		if (track.Points.Any(p => p.TemperatureCelsius is not null) || track.PhoneReadings.Any(r => r.Ambient?.TemperatureCelsius is not null)) has |= TrackOverlap.Temperature;
		if (track.Points.Any(p => p.Satellites is not null) || track.PhoneReadings.Any(r => r.Satellites is not null)) has |= TrackOverlap.Satellites;
		return has;
	}
}
