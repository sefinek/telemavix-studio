using System.Text.Json.Serialization;

namespace Telemavix.Tracks;

/// <summary>A 3-axis reading in the sensor's own axes (the phone's), not rotated to the world.</summary>
public readonly record struct Vector3(double X, double Y, double Z);

/// <summary>What the phone's battery reports about its own condition. Only the problems are named; a battery that says nothing has no condition at all.</summary>
public enum BatteryCondition
{
	Good,
	Overheated,
	Cold,
	Overvoltage,
	Dead,
	Failed
}

/// <summary>What the phone itself measured next to a fix (CellSignalLevel is 0 to 4 bars, CellSignalDbm the strength of the mobile signal). Everything is optional: a phone without a barometer simply has no pressure. The battery health is for the app's own warnings and is not written to FIT or GPX.</summary>
public sealed record PhoneTelemetry(
	int? Satellites = null,
	double? AccuracyMeters = null,
	double? BearingDegrees = null,
	double? PressureHectopascals = null,
	int? BatteryPercent = null,
	double? BatteryTemperatureCelsius = null,
	bool? IsCharging = null,
	Vector3? AccelerationMetersPerSecondSquared = null,
	Vector3? AngularVelocityRadiansPerSecond = null,
	double? LightLux = null,
	int? CellSignalLevel = null,
	int? CellSignalDbm = null,
	BatteryCondition? BatteryHealth = null,
	VehicleTelemetry? Vehicle = null,
	AmbientTelemetry? Ambient = null);

/// <summary>
///     What the vehicle the phone rides on reports about itself (a Segway scooter): charge in percent, pack voltage and current (the battery's view: negative while it is drained, positive while it is charged or takes energy back),
///     <see cref="SpeedRaw" /> as the vehicle gives it (tenths of km/h, see <see cref="SpeedKmh" />), the vehicle's temperature in °C, its ride mode by number, and the voltages
///     of the battery's cell groups, and the distances the vehicle keeps: what it says it can still go, the trip and the odometer, in kilometers.
/// </summary>
public sealed record VehicleTelemetry(
	double? BatteryPercent = null,
	double? Voltage = null,
	double? Current = null,
	double? SpeedRaw = null,
	double? Temperature = null,
	double? RideMode = null,
	double[]? GroupVoltages = null,
	double? RangeKilometers = null,
	double? TripKilometers = null,
	double? OdometerKilometers = null)
{
	/// <summary>The speed on the vehicle's own display, which reads above the GPS one (about 11% on a ZT3 Pro E).</summary>
	[JsonIgnore]
	public double? SpeedKmh => SpeedRaw / 10;
}

/// <summary>What an outdoor thermometer beside the phone reports (Xiaomi LYWSD03MMC): the air temperature in °C, the relative humidity and the sensor's own battery charge, both in percent.</summary>
public sealed record AmbientTelemetry(
	double? TemperatureCelsius = null,
	double? HumidityPercent = null,
	double? BatteryPercent = null);

/// <summary>One fix: UTC time, position and whatever the device measured at that moment.</summary>
public sealed record TrackPoint(
	DateTime Utc,
	double Latitude,
	double Longitude,
	double? AltitudeMeters = null,
	double? SpeedMetersPerSecond = null,
	double? TemperatureCelsius = null,
	int? HeartRateBpm = null,
	double? DistanceMeters = null,
	bool StartsAfterGap = false,
	PhoneTelemetry? Phone = null);

/// <summary>The phone's telemetry at a moment when there was no GPS fix to hang it on (no position, only what the phone itself measured).</summary>
public sealed record PhoneSample(DateTime Utc, PhoneTelemetry Phone);

/// <summary>A stretch of time the timer was stopped (manual pause or auto-pause).</summary>
public readonly record struct TrackPause(DateTime FromUtc, DateTime ToUtc);

/// <summary>Where the dates of a track's times came from, from the least to the most trustworthy.</summary>
public enum TrackTimeSource
{
	/// <summary>The phone's own clock, as set by its user or system.</summary>
	Phone,

	/// <summary>Network time the system keeps.</summary>
	Network,

	/// <summary>Satellite time the system kept from an earlier fix.</summary>
	SystemGnss,

	/// <summary>The satellite fixes of the receiver.</summary>
	Satellites
}

public sealed class Track(IReadOnlyList<TrackPoint> points, IReadOnlyList<TrackPause>? pauses = null, string? name = null, IReadOnlyList<PhoneSample>? samples = null, TrackTimeSource? timeSource = null)
{
	/// <summary>Null when the producer does not say.</summary>
	public TrackTimeSource? TimeSource { get; } = timeSource;

	public IReadOnlyList<PhoneSample> Samples { get; } = samples ?? [];
	public IReadOnlyList<TrackPoint> Points { get; } = points;
	public IReadOnlyList<TrackPause> Pauses { get; } = pauses ?? [];
	public string? Name { get; } = name;
}
