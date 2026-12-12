namespace Telemavix.Tracks;

/// <summary>
///     The names Telemavix GPS writes its readings under, in FIT and in GPX. Writers (here) and readers (Telemavix.Core) share these constants, so a field is renamed in
///     one place. Studio finds a FIT developer field by the name its field_description gave it, never by number, and a GPX reading by the element's local name.
/// </summary>
public static class TrackFields
{
	/// <summary>Names of the FIT developer fields (field_description's field_name).</summary>
	public static class Fit
	{
		/// <summary>Identifies the application that defined the developer fields (developer_data_id's application_id). Never change it: every file already written carries it, and readers know the app by it.</summary>
		public static ReadOnlySpan<byte> ApplicationId => [0x54, 0x45, 0x4C, 0x45, 0x4D, 0x41, 0x56, 0x49, 0x58, 0x2D, 0x47, 0x50, 0x53, 0x00, 0x00, 0x01];

		public const string Satellites = "satellites";
		public const string Pressure = "pressure";
		public const string BatteryPercent = "battery_percent";
		public const string BatteryTemperature = "battery_temperature";
		public const string Charging = "charging";
		public const string AccelX = "accel_x";
		public const string AccelY = "accel_y";
		public const string AccelZ = "accel_z";
		public const string GyroX = "gyro_x";
		public const string GyroY = "gyro_y";
		public const string GyroZ = "gyro_z";
		public const string Light = "light";
		public const string Bearing = "bearing";
		public const string CellLevel = "cell_level";
		public const string CellDbm = "cell_dbm";
		public const string VehicleBattery = "vehicle_battery";
		public const string VehicleVoltage = "vehicle_voltage";
		public const string VehicleCurrent = "vehicle_current";
		public const string VehicleSpeedRaw = "vehicle_speed_raw";
		public const string VehicleTemperature = "vehicle_temp";
		public const string VehicleMode = "vehicle_mode";
		public const string GroupVoltages = "vehicle_group_volts";
		public const string VehicleRange = "vehicle_range";
		public const string VehicleTrip = "vehicle_trip";
		public const string VehicleOdometer = "vehicle_odometer";
		public const string AmbientTemperature = "ambient_temp";
		public const string AmbientHumidity = "ambient_humidity";
		public const string AmbientBattery = "ambient_battery";

		/// <summary>Milliseconds to add to a record's or a timer event's whole-second timestamp (-500 to 500).</summary>
		public const string TimeOffsetMilliseconds = "time_offset_ms";

		/// <summary>The session's TrackTimeSource, as its number.</summary>
		public const string TimeSource = "time_source";
	}

	/// <summary>The GPX extension namespace and the local names of its elements.</summary>
	public static class Gpx
	{
		public const string Namespace = "urn:telemavix:gps:telemetry:v1";
		public const string Prefix = "tmx";
		public const string Telemetry = "Telemetry";
		public const string Accuracy = "accuracy";
		public const string Bearing = "bearing";
		public const string Pressure = "pressure";
		public const string Battery = "battery";
		public const string BatteryTemperature = "batteryTemp";
		public const string Charging = "charging";
		public const string Acceleration = "accel";
		public const string AngularVelocity = "gyro";
		public const string Light = "light";
		public const string CellLevel = "cellLevel";
		public const string CellDbm = "cellDbm";
		public const string VehicleBattery = "vehicleBattery";
		public const string VehicleVoltage = "vehicleVoltage";
		public const string VehicleCurrent = "vehicleCurrent";
		public const string VehicleSpeedRaw = "vehicleSpeedRaw";
		public const string VehicleTemperature = "vehicleTemp";
		public const string VehicleMode = "vehicleMode";
		public const string GroupVoltages = "vehicleGroupVolts";
		public const string VehicleRange = "vehicleRange";
		public const string VehicleTrip = "vehicleTrip";
		public const string VehicleOdometer = "vehicleOdometer";
		public const string AmbientTemperature = "ambientTemp";
		public const string AmbientHumidity = "ambientHumidity";
		public const string AmbientBattery = "ambientBattery";

		/// <summary>In metadata's extensions: the TrackTimeSource by name.</summary>
		public const string TimeSource = "timeSource";
	}
}
