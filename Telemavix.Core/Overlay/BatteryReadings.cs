using Telemavix.Core.Telemetry;

namespace Telemavix.Core.Overlay;

/// <summary>Where each battery widget reads its charge, its temperature and its charging state: the one widget serves the phone, the scooter and the outdoor thermometer.</summary>
internal static class BatteryReadings
{
	public static double? PercentOf(ReadingBatteryElement element, TelemetryFrame frame)
	{
		double? percent = element switch
		{
			ScooterBatteryElement => frame.Phone?.Vehicle?.BatteryPercent,
			ThermometerBatteryElement => frame.Phone?.Ambient?.BatteryPercent,
			_ => frame.DeviceBatteryPercent
		};
		return percent is { } value && double.IsFinite(value) ? value : null;
	}

	public static double? TemperatureOf(ReadingBatteryElement element, TelemetryFrame frame)
	{
		return element switch
		{
			ScooterBatteryElement => frame.Phone?.Vehicle?.Temperature,
			ThermometerBatteryElement => frame.Phone?.Ambient?.TemperatureCelsius,
			_ => frame.Phone?.BatteryTemperatureCelsius
		};
	}

	/// <summary>The phone says it charges; a scooter's current is positive while it does, also when braking gives energy back; a thermometer has no such thing.</summary>
	public static bool IsCharging(ReadingBatteryElement element, TelemetryFrame frame)
	{
		return element switch
		{
			ScooterBatteryElement => frame.Phone?.Vehicle?.Current is > 0,
			ThermometerBatteryElement => false,
			_ => frame.Phone?.IsCharging == true
		};
	}

	/// <summary>The caption a battery has without a label of its own, in the interface's language.</summary>
	public static string DefaultLabel(OverlayElementType type)
	{
		return type switch
		{
			OverlayElementType.ScooterBattery => Localization.CoreStrings.Overlay_ScooterBattery,
			OverlayElementType.ThermometerBattery => Localization.CoreStrings.Overlay_ThermometerBattery,
			OverlayElementType.DroneBattery => Localization.CoreStrings.Overlay_DroneBattery,
			_ => Localization.CoreStrings.Overlay_DeviceBattery
		};
	}

	public static bool IsFinite(double? value) => value is { } v && double.IsFinite(v);
}
