using Telemavix.Tracks;

namespace Telemavix.Core.Telemetry.External;

/// <summary>One fix of a track recorded by another device (a bike computer, a watch): UTC time, position, altitude and speed where it has them.</summary>
public sealed record ExternalTrackPoint(
	DateTime Utc,
	double Latitude,
	double Longitude,
	double? AltitudeMeters = null,
	double? SpeedMs = null,
	bool StartsAfterGap = false,
	double? TemperatureCelsius = null,
	double? DistanceMeters = null,
	// Height above where the flight began (a drone) - not the altitude, which is above sea level.
	double? HeightMeters = null,
	// Climb rate, up is positive (a drone).
	double? VerticalSpeedMs = null,
	int? Satellites = null,
	int? GpsLevel = null,
	string? FlightMode = null,
	DroneAttitude? Attitude = null,
	int? HeartRateBpm = null,
	PhoneReading? Phone = null,
	// Revolutions of the pedals a minute, or steps a minute when the track is a walk or a run (ExternalTrack.CadenceInSteps).
	double? CadencePerMinute = null);

/// <summary>Where a flight began (a drone's take-off point), for the distance from it.</summary>
public readonly record struct ExternalTrackHome(double Latitude, double Longitude);

public sealed record ExternalBatteryReading(DateTime Utc, double Percent);

/// <summary>A drone's battery at a moment (a flight log) - kept apart from ExternalBatteryReading, which feeds the device battery widget.</summary>
public sealed record ExternalDroneBatteryReading(DateTime Utc, DroneBattery Battery);

/// <summary>A drone's radio links at a moment (a flight log).</summary>
public sealed record ExternalDroneSignalReading(DateTime Utc, DroneSignal Signal);

/// <summary>The remote controller's sticks at a moment (a flight log).</summary>
public sealed record ExternalDroneSticksReading(DateTime Utc, DroneSticks Sticks);

/// <summary>Something that happened at a moment on the track's clock (a flight log's mode changes, warnings, battery levels).</summary>
public sealed record ExternalTrackEvent(DateTime Utc, FlightEvent Event);

/// <summary>A stretch of time the device says its camera was recording, on the track's own clock - a log's way of telling where a recording lies on it.</summary>
public readonly record struct ExternalTrackRecording(DateTime StartUtc, DateTime EndUtc);

/// <summary>A stretch of time the other device's timer was stopped, without implying that the device stood still.</summary>
public readonly record struct ExternalTrackPause(DateTime FromUtc, DateTime ToUtc);

/// <summary>A recorded fix, a timer pause or an unexplained gap. Only a fix supplies position and speed.</summary>
public enum ExternalTrackState
{
	Fix,
	Paused,
	Lost
}

/// <summary>Where the track puts the camera at a moment - null Speed when the track has none and its fixes can't tell.</summary>
public readonly record struct ExternalTrackSample(
	ExternalTrackState State,
	double Latitude,
	double Longitude,
	double? AltitudeMeters,
	double? SpeedMs,
	double? TemperatureCelsius = null,
	double? DistanceMeters = null,
	double? HeightMeters = null,
	double? VerticalSpeedMs = null,
	int? Satellites = null,
	int? GpsLevel = null,
	string? FlightMode = null,
	DroneAttitude? Attitude = null,
	int? HeartRateBpm = null,
	double? CadencePerMinute = null);

/// <summary>
///     A track on its own UTC clock. Gaps and timer pauses preserve elapsed time and do not imply a standstill,
///     even when their endpoints are close. Actual fixes on either boundary remain usable.
/// </summary>
public sealed class ExternalTrack
{
	/// <summary>A gap longer than this many times the records' usual interval (and than MinGapSeconds) is a gap. Records without a position count too: a phone that writes a row every second but gets two fixes is losing its signal, not moving in a line.</summary>
	private const double GapIntervals = 3;

	private const double MinGapSeconds = 3;

	// A device that writes a record at a steady pace of a second or so (a phone, a watch recording every second) and misses one has lost the signal for that second: with at
	// least this share of the records within SteadyTolerance of the usual interval, a step of LostStepIntervals of it is a loss, though shorter than MinGapSeconds.
	private const double SteadyShare = 0.98, SteadyTolerance = 0.1, LostStepIntervals = 1.5, MinSteadyIntervalSeconds = 0.5;

	// Two stick readings further apart than this are not one movement (the log wrote nothing between them).
	private const double MaxStickSpanSeconds = 0.35;

	public ExternalTrack(IEnumerable<ExternalTrackPoint> points, IEnumerable<ExternalTrackPause>? pauses = null, IEnumerable<ExternalBatteryReading>? batteries = null,
		IEnumerable<ExternalTrackRecording>? recordings = null,
		ExternalTrackHome? home = null, IEnumerable<ExternalDroneBatteryReading>? droneBatteries = null, IEnumerable<ExternalTrackEvent>? events = null,
		IEnumerable<ExternalDroneSignalReading>? droneSignals = null, string? deviceName = null, IEnumerable<ExternalDroneSticksReading>? droneSticks = null,
		IEnumerable<ExternalPhoneSample>? phoneSamples = null, double? minGapSeconds = null, bool cadenceInSteps = false, int? maxHeartRateBpm = null, string? manufacturer = null,
		TrackCreator? creator = null, TrackTimeSource? timeSource = null)
	{
		TimeSource = timeSource;
		Manufacturer = manufacturer;
		Creator = creator;
		CadenceInSteps = cadenceInSteps;
		MaxHeartRateBpm = maxHeartRateBpm is > 0 ? maxHeartRateBpm : null;
		Home = home;
		DeviceName = string.IsNullOrWhiteSpace(deviceName) ? null : deviceName.Trim();
		DroneBatteries = [.. (droneBatteries ?? []).Where(b => double.IsFinite(b.Battery.Percent)).OrderBy(b => b.Utc)];
		Events = [.. (events ?? []).OrderBy(e => e.Utc)];
		DroneSignals = [.. (droneSignals ?? []).OrderBy(r => r.Utc)];
		DroneSticks = [.. (droneSticks ?? []).OrderBy(r => r.Utc)];
		var sorted = new List<ExternalTrackPoint>();
		foreach (ExternalTrackPoint point in points.OrderBy(p => p.Utc))
		{
			if (!IsPosition(point) || (sorted.Count > 0 && point.Utc <= sorted[^1].Utc)) continue;
			sorted.Add(point);
		}

		// A FIT may hold only what the device measured (a phone's sensors with no GPS signal): it has no route, but it is still a track to take readings from.
		if (sorted.Count < 2 && (phoneSamples ?? []).Where(s => !s.Reading.IsEmpty).Select(s => s.Utc).Distinct().Count() < 2)
			throw new InvalidDataException("The track has fewer than two usable fixes or readings.");

		Points = sorted.Count < 2 ? [] : sorted;
		Pauses = [.. (pauses ?? []).OrderBy(p => p.FromUtc)];
		Recordings = [.. (recordings ?? []).Where(r => r.EndUtc > r.StartUtc).OrderBy(r => r.StartUtc)];
		Batteries = [.. (batteries ?? []).Where(b => double.IsFinite(b.Percent) && b.Percent is >= 0 and <= 100).OrderBy(b => b.Utc)];
		DateTime[] rhythm = [.. sorted.Select(p => p.Utc).Concat((phoneSamples ?? []).Select(s => s.Utc)).Distinct().Order()];
		double[] intervals = [.. rhythm.Zip(rhythm.Skip(1), (a, b) => (b - a).TotalSeconds).Order()];
		MedianIntervalSeconds = intervals[intervals.Length / 2];
		GapSeconds = Math.Max(minGapSeconds ?? MinGapSeconds, GapIntervals * MedianIntervalSeconds);
		bool steady = MedianIntervalSeconds >= MinSteadyIntervalSeconds && intervals.Count(i => Math.Abs(i - MedianIntervalSeconds) <= SteadyTolerance * MedianIntervalSeconds) >= SteadyShare * intervals.Length;
		_lostStepSeconds = steady ? Math.Min(GapSeconds, LostStepIntervals * MedianIntervalSeconds) : GapSeconds;

		// A sample at the moment of a fix says nothing the fix doesn't, and has no accuracy: left beside it, which of the two PhoneAt gave was down to chance.
		// Earlier Telemavix GPS builds wrote thousands of them.
		HashSet<DateTime> fixedAt = [.. sorted.Where(p => p.Phone is not null).Select(p => p.Utc)];
		ExternalPhoneSample[] samples = [.. (phoneSamples ?? []).Where(s => !s.Reading.IsEmpty && !fixedAt.Contains(s.Utc))];
		_withoutPosition = [.. samples.Select(s => s.Utc).Order()];
		_phone = [.. sorted.Where(p => p.Phone is not null).Select(p => (p.Utc, p.Phone!)), .. samples.Select(s => (s.Utc, s.Reading))];
		_phone.Sort(static (a, b) => a.Utc.CompareTo(b.Utc));
		StartUtc = Points.Count > 0 ? Points[0].Utc : _phone[0].Utc;
		EndUtc = Points.Count > 0 ? Points[^1].Utc : _phone[^1].Utc;
		PhoneStaleSeconds = _phone.Count < 2
			? MinGapSeconds
			: Math.Max(MinGapSeconds, GapIntervals * _phone.Zip(_phone.Skip(1), (a, b) => (b.Utc - a.Utc).TotalSeconds).Order().ElementAt((_phone.Count - 1) / 2));
	}

	/// <summary>The usual time between two points of the track, in seconds.</summary>
	public double MedianIntervalSeconds { get; }

	/// <summary>The maker the file's device says it is (a FIT's file_id), null when the file doesn't say or it isn't a known one.</summary>
	public string? Manufacturer { get; }

	/// <summary>The program the file says it was written by; null when it doesn't say (see TrackCreator).</summary>
	public TrackCreator? Creator { get; }

	/// <summary>Where the dates of the track's times came from (Telemavix GPS says); null when the file doesn't.</summary>
	public TrackTimeSource? TimeSource { get; }

	/// <summary>Every phone reading of the track, from a fix or from a moment with none, in time order.</summary>
	public IEnumerable<PhoneReading> PhoneReadings => _phone.Select(p => p.Reading);

	/// <summary>The cadence is steps a minute (a walk, a run) and not pedal revolutions: what the activity's sport says.</summary>
	public bool CadenceInSteps { get; }

	/// <summary>The maximum heart rate the device's zones are counted from (a watch's zones_target), null when the file has none.</summary>
	public int? MaxHeartRateBpm { get; }

	private readonly DateTime[] _withoutPosition;
	private readonly double _lostStepSeconds;
	private readonly List<(DateTime Utc, PhoneReading Reading)> _phone;

	/// <summary>How long a phone reading is held without a newer one before it is taken to be gone (the same reasoning as GapSeconds, on the sensors' own rhythm).</summary>
	public double PhoneStaleSeconds { get; }

	/// <summary>
	///     What the phone measured at `utc`: the latest reading at or before it, on a fix or on a moment without one (GPS lost), held for PhoneStaleSeconds. Null when the track has none
	///     (a drone's flight log, a GPX from another device) or none is that recent. Never interpolated: a pressure or a light is a reading, not a position.
	///     Only the scooter's speed is carried to the next reading like the GPS speed, or a needle would jump once a second.
	/// </summary>
	public PhoneReading? PhoneAt(DateTime utc)
	{
		int low = 0, high = _phone.Count;
		while (low < high)
		{
			int middle = low + (high - low) / 2;
			if (_phone[middle].Utc <= utc) low = middle + 1;
			else high = middle;
		}

		if (low == 0) return null;

		(DateTime since, PhoneReading reading) = _phone[low - 1];
		double held = (utc - since).TotalSeconds;
		if (held > PhoneStaleSeconds) return null;
		if (held <= 0 || low == _phone.Count || reading.Vehicle is not { SpeedRaw: { } from } vehicle || _phone[low].Reading.Vehicle?.SpeedRaw is not { } to) return reading;

		double span = (_phone[low].Utc - since).TotalSeconds;
		return span > PhoneStaleSeconds ? reading : reading with { Vehicle = vehicle with { SpeedRaw = from + (to - from) * held / span } };
	}

	public IReadOnlyList<ExternalTrackPoint> Points { get; }
	public IReadOnlyList<ExternalTrackPause> Pauses { get; }
	public IReadOnlyList<ExternalBatteryReading> Batteries { get; }

	/// <summary>Where the flight began - null for a track that has no such point (FIT, GPX).</summary>
	public ExternalTrackHome? Home { get; }

	/// <summary>What the device calls itself - a drone's name as its owner gave it (a flight log); null for a track that doesn't say.</summary>
	public string? DeviceName { get; }

	/// <summary>When the device's camera recorded - empty for a track that doesn't say (FIT, GPX).</summary>
	public IReadOnlyList<ExternalTrackRecording> Recordings { get; }

	/// <summary>The drone's battery readings and the events of its flight - empty for a track that has none (FIT, GPX).</summary>
	public IReadOnlyList<ExternalDroneBatteryReading> DroneBatteries { get; }

	public IReadOnlyList<ExternalTrackEvent> Events { get; }

	public IReadOnlyList<ExternalDroneSignalReading> DroneSignals { get; }

	public IReadOnlyList<ExternalDroneSticksReading> DroneSticks { get; }

	/// <summary>The latest stick reading at or before `utc`, held until the track's end.</summary>
	public DroneSticks? DroneSticksAt(DateTime utc) => LatestAt(DroneSticks, r => r.Utc, utc)?.Sticks;

	/// <summary>
	///     The sticks at `utc` carried between the two readings around it, for a picture that moves more often than the log writes
	///     (a reading is held instead where the next is more than MaxStickSpanSeconds away - the log dropped some).
	/// </summary>
	public DroneSticks? DroneSticksBetween(DateTime utc)
	{
		if (utc < StartUtc || utc > EndUtc) return null;

		int low = 0, high = DroneSticks.Count;
		while (low < high)
		{
			int middle = low + (high - low) / 2;
			if (DroneSticks[middle].Utc <= utc) low = middle + 1;
			else high = middle;
		}

		if (low == 0) return null;

		ExternalDroneSticksReading before = DroneSticks[low - 1];
		if (low >= DroneSticks.Count) return before.Sticks;

		ExternalDroneSticksReading after = DroneSticks[low];
		double span = (after.Utc - before.Utc).TotalSeconds;
		if (span <= 0 || span > MaxStickSpanSeconds) return before.Sticks;

		double fraction = (utc - before.Utc).TotalSeconds / span;
		DroneSticks a = before.Sticks, b = after.Sticks;
		return new DroneSticks(a.Aileron + (b.Aileron - a.Aileron) * fraction, a.Elevator + (b.Elevator - a.Elevator) * fraction,
			a.Throttle + (b.Throttle - a.Throttle) * fraction, a.Rudder + (b.Rudder - a.Rudder) * fraction);
	}

	/// <summary>The latest radio link reading at or before `utc`, held until the track's end.</summary>
	public DroneSignal? DroneSignalAt(DateTime utc) => LatestAt(DroneSignals, r => r.Utc, utc)?.Signal;

	/// <summary>The latest drone battery reading at or before `utc`, held until the track's end.</summary>
	public DroneBattery? DroneBatteryAt(DateTime utc) => LatestAt(DroneBatteries, r => r.Utc, utc)?.Battery;

	public double? BatteryAt(DateTime utc) => LatestAt(Batteries, r => r.Utc, utc)?.Percent;

	private T? LatestAt<T>(IReadOnlyList<T> readings, Func<T, DateTime> utcOf, DateTime utc) where T : class
	{
		if (utc < StartUtc || utc > EndUtc) return null;

		int low = 0, high = readings.Count;
		while (low < high)
		{
			int middle = low + (high - low) / 2;
			if (utcOf(readings[middle]) <= utc) low = middle + 1;
			else high = middle;
		}

		return low > 0 ? readings[low - 1] : null;
	}

	/// <summary>The time between two fixes from which the device is taken to have written nothing.</summary>
	public double GapSeconds { get; }

	/// <summary>The track's first and last moment: those of its fixes, or of its readings when it has no route.</summary>
	public DateTime StartUtc { get; }

	public DateTime EndUtc { get; }

	/// <summary>The track has a route. Without one (a phone's readings recorded with no GPS signal) it can only add readings to a recording, never a position.</summary>
	public bool HasPositions => Points.Count > 0;

	private static bool IsPosition(ExternalTrackPoint point)
	{
		return double.IsFinite(point.Latitude) && double.IsFinite(point.Longitude) && Math.Abs(point.Latitude) <= 90 && Math.Abs(point.Longitude) <= 180 &&
		       !(point.Latitude == 0 && point.Longitude == 0);
	}

	/// <summary>
	///     The sample at `utc`, or null outside the track (before its first fix or after its last). `cursor` is the index of the
	///     last fix at or before the previous call's time - pass the same variable for times that only go forward, 0 to start (an earlier time starts over).
	/// </summary>
	public ExternalTrackSample? At(DateTime utc, ref int cursor)
	{
		if (!HasPositions || utc < StartUtc || utc > EndUtc) return null;

		cursor = Math.Clamp(cursor, 0, Points.Count - 2);
		if (Points[cursor].Utc > utc) cursor = 0;
		while (cursor < Points.Count - 2 && Points[cursor + 1].Utc <= utc) cursor++;

		ExternalTrackPoint from = Points[cursor];
		ExternalTrackPoint to = Points[cursor + 1];
		if (utc == from.Utc) return FixAt(cursor);
		if (utc == to.Utc) return FixAt(cursor + 1);
		double span = (to.Utc - from.Utc).TotalSeconds;
		bool paused = Pauses.Any(p => PausedFrom(p) < utc && utc < PausedTo(p));
		if (!Connected(from, to))
			return new ExternalTrackSample(paused ? ExternalTrackState.Paused : ExternalTrackState.Lost, from.Latitude, from.Longitude, from.AltitudeMeters, null);
		double fraction = Math.Clamp((utc - from.Utc).TotalSeconds / span, 0, 1);
		double latitude = from.Latitude + (to.Latitude - from.Latitude) * fraction;
		double longitude = from.Longitude + (to.Longitude - from.Longitude) * fraction;
		double? altitude = from.AltitudeMeters is { } a0 && to.AltitudeMeters is { } a1 ? a0 + (a1 - a0) * fraction : from.AltitudeMeters ?? to.AltitudeMeters;

		double? speed = from.SpeedMs is { } s0 && to.SpeedMs is { } s1 ? s0 + (s1 - s0) * fraction : Displacement(from, to) / span;
		double? temperature = Interpolate(from.TemperatureCelsius, to.TemperatureCelsius, fraction);
		double? distance = to.DistanceMeters >= from.DistanceMeters ? Interpolate(from.DistanceMeters, to.DistanceMeters, fraction) : null;
		double? height = Interpolate(from.HeightMeters, to.HeightMeters, fraction);
		return new ExternalTrackSample(ExternalTrackState.Fix, latitude, longitude, altitude, speed, temperature, distance, height,
			Interpolate(from.VerticalSpeedMs, to.VerticalSpeedMs, fraction), from.Satellites, from.GpsLevel, from.FlightMode, Interpolate(from.Attitude, to.Attitude, fraction), from.HeartRateBpm, from.CadencePerMinute);
	}

	private ExternalTrackSample FixAt(int index)
	{
		ExternalTrackPoint point = Points[index];
		double? speed = point.SpeedMs;
		if (speed is null)
		{
			int other = index + 1 < Points.Count && Connected(point, Points[index + 1]) ? index + 1 : index - 1;
			if (other >= 0)
			{
				ExternalTrackPoint adjacent = Points[other];
				double seconds = Math.Abs((point.Utc - adjacent.Utc).TotalSeconds);
				if (other > index ? Connected(point, adjacent) : Connected(adjacent, point)) speed = Displacement(point, adjacent) / seconds;
			}
		}

		return new ExternalTrackSample(ExternalTrackState.Fix, point.Latitude, point.Longitude, point.AltitudeMeters, speed, point.TemperatureCelsius, point.DistanceMeters, point.HeightMeters,
			point.VerticalSpeedMs, point.Satellites, point.GpsLevel, point.FlightMode, point.Attitude, point.HeartRateBpm, point.CadencePerMinute);
	}

	private static double? Interpolate(double? from, double? to, double fraction) => from is { } a && to is { } b ? a + (b - a) * fraction : null;

	/// <summary>Carried between the two records like the position (not held at the earlier one: a 10 Hz grid over a 10 Hz log would repeat a record now and then, a stall in a turn); the yaw the short way round.</summary>
	private static DroneAttitude? Interpolate(DroneAttitude? from, DroneAttitude? to, double fraction)
	{
		if (from is not { } a || to is not { } b) return from;

		return new DroneAttitude(a.PitchDegrees + (b.PitchDegrees - a.PitchDegrees) * fraction, a.RollDegrees + (b.RollDegrees - a.RollDegrees) * fraction,
			AngleMath.LerpDegrees(a.YawDegrees, b.YawDegrees, fraction));
	}

	/// <summary>
	///     Whether the position can be carried from one fix to the next: no new stretch, no pause, no longer than the track's lost step (GapSeconds, or a step and a half of a steady pace) - and no record of the device that had no position
	///     between them (Telemavix GPS writes one for every second its GPS has no signal, so even a drop of a second is known, not guessed from the interval).
	/// </summary>
	private bool Connected(ExternalTrackPoint from, ExternalTrackPoint to) => !to.StartsAfterGap && (to.Utc - from.Utc).TotalSeconds <= _lostStepSeconds &&
	                                                                          !Pauses.Any(p => p.FromUtc < to.Utc && p.ToUtc > from.Utc) && !HasRecordWithoutPosition(from.Utc, to.Utc);

	private bool HasRecordWithoutPosition(DateTime from, DateTime to)
	{
		int index = Array.BinarySearch(_withoutPosition, from);
		index = index < 0 ? ~index : index + 1;
		return index < _withoutPosition.Length && _withoutPosition[index] < to;
	}

	// A pause rarely starts and ends exactly on a fix: the device's timer runs on its own clock and stops a moment after the last fix. Within a stretch without a fix,
	// what lies this close to a pause belongs to it, so its edges aren't shown as short losses of the signal.
	private DateTime PausedFrom(ExternalTrackPause pause) => pause.FromUtc.AddSeconds(-GapSeconds);
	private DateTime PausedTo(ExternalTrackPause pause) => pause.ToUtc.AddSeconds(GapSeconds);

	/// <summary>The time the track has no fix for that isn't a pause: what the timelines mark as a loss of the GPS signal.</summary>
	public TimeSpan TimeWithoutFix()
	{
		TimeSpan lost = TimeSpan.Zero;
		for (int i = 1; i < Points.Count; i++)
		{
			ExternalTrackPoint from = Points[i - 1], to = Points[i];
			if (Connected(from, to)) continue;

			TimeSpan paused = TimeSpan.Zero;
			foreach (ExternalTrackPause pause in Pauses)
			{
				DateTime start = PausedFrom(pause) > from.Utc ? PausedFrom(pause) : from.Utc;
				DateTime end = PausedTo(pause) < to.Utc ? PausedTo(pause) : to.Utc;
				if (end > start) paused += end - start;
			}

			if (paused < to.Utc - from.Utc) lost += to.Utc - from.Utc - paused;
		}

		return lost;
	}

	private static double Displacement(ExternalTrackPoint a, ExternalTrackPoint b)
	{
		return TelemetryMath.HaversineMeters(a.Latitude, a.Longitude, b.Latitude, b.Longitude);
	}
}
