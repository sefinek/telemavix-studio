using System.Text.Json;
using Telemavix.Core.Overlay;
using Telemavix.Core.Telemetry;
using Telemavix.Core.Telemetry.External;
using Telemavix.Tracks;

namespace Telemavix.Tests.Overlay;

[TestClass]
public sealed class ScooterWidgetTests
{
	private static readonly OverlayElementType[] ScooterTypes =
	[
		OverlayElementType.ScooterBattery, OverlayElementType.ScooterRange, OverlayElementType.ScooterTrip, OverlayElementType.ScooterOdometer,
		OverlayElementType.Humidity, OverlayElementType.ThermometerBattery
	];

	private static TelemetryFrame Frame(PhoneReading? phone, double? deviceBattery = null) => new(0, 0, 0, 0, 0, null, 0, 0, 1, HasGpsFix: false, DeviceBatteryPercent: deviceBattery, Phone: phone);

	[TestMethod]
	public void EachWidgetNeedsItsOwnReadingAndNoGps()
	{
		var none = OverlayAvailability.Of([Frame(new PhoneReading(PressureHectopascals: 1000))], false, null);
		foreach (OverlayElementType type in ScooterTypes) Assert.IsFalse(OverlayDataRequirements.IsSupported(type, none), type.ToString());

		var scooter = OverlayAvailability.Of([Frame(new PhoneReading(Vehicle: new VehicleTelemetry(BatteryPercent: 0, RangeKilometers: 0)))], false, null);
		Assert.IsTrue(OverlayDataRequirements.IsSupported(OverlayElementType.ScooterBattery, scooter), "zero is a real charge");
		Assert.IsTrue(OverlayDataRequirements.IsSupported(OverlayElementType.ScooterRange, scooter));
		Assert.IsFalse(OverlayDataRequirements.IsSupported(OverlayElementType.ScooterTrip, scooter));
		Assert.IsFalse(OverlayDataRequirements.IsSupported(OverlayElementType.ScooterOdometer, scooter));
		Assert.IsFalse(OverlayDataRequirements.IsSupported(OverlayElementType.Humidity, scooter));

		var thermometer = OverlayAvailability.Of([Frame(new PhoneReading(Ambient: new AmbientTelemetry(HumidityPercent: 55, BatteryPercent: 90)))], false, null);
		Assert.IsTrue(OverlayDataRequirements.IsSupported(OverlayElementType.Humidity, thermometer));
		Assert.IsTrue(OverlayDataRequirements.IsSupported(OverlayElementType.ThermometerBattery, thermometer));
		Assert.IsFalse(OverlayDataRequirements.IsSupported(OverlayElementType.ScooterBattery, thermometer));
		Assert.IsFalse(OverlayDataRequirements.IsSupported(OverlayElementType.DeviceBattery, thermometer), "the phone's own battery is its own reading");
	}

	[TestMethod]
	public void TheSameBatteryWidgetReadsThePhoneTheScooterAndTheThermometerEachFromItsOwnDevice()
	{
		var phone = new PhoneReading(BatteryTemperatureCelsius: 31, IsCharging: true,
			Vehicle: new VehicleTelemetry(BatteryPercent: 70, Temperature: 22, Current: -2.5),
			Ambient: new AmbientTelemetry(TemperatureCelsius: 8, BatteryPercent: 95));
		TelemetryFrame frame = Frame(phone, 40);
		var device = new DeviceBatteryElement { X = 0, Y = 0 };
		var scooter = new ScooterBatteryElement { X = 0, Y = 0 };
		var thermometer = new ThermometerBatteryElement { X = 0, Y = 0 };

		Assert.AreEqual(40, BatteryReadings.PercentOf(device, frame));
		Assert.AreEqual(70, BatteryReadings.PercentOf(scooter, frame));
		Assert.AreEqual(95, BatteryReadings.PercentOf(thermometer, frame));
		Assert.AreEqual(31, BatteryReadings.TemperatureOf(device, frame));
		Assert.AreEqual(22, BatteryReadings.TemperatureOf(scooter, frame));
		Assert.AreEqual(8, BatteryReadings.TemperatureOf(thermometer, frame));
		Assert.IsTrue(BatteryReadings.IsCharging(device, frame));
		Assert.IsTrue(BatteryReadings.IsCharging(scooter, frame), "the scooter's current runs backward while it charges");
		Assert.IsFalse(BatteryReadings.IsCharging(thermometer, frame));
		Assert.IsFalse(BatteryReadings.IsCharging(scooter, Frame(new PhoneReading(Vehicle: new VehicleTelemetry(Current: 4)))));
		Assert.IsNull(BatteryReadings.PercentOf(scooter, Frame(null)));
		Assert.IsNull(BatteryReadings.PercentOf(thermometer, Frame(new PhoneReading(Ambient: new AmbientTelemetry(BatteryPercent: double.NaN)))));
	}

	[TestMethod]
	public void TheBatteriesAreTheSameWidgetWithTheirOwnNames()
	{
		Assert.AreEqual(OverlayRenderer.DefaultLabel(new DeviceBatteryElement { X = 0, Y = 0 }) , Telemavix.Core.Localization.CoreStrings.Overlay_DeviceBattery);
		Assert.AreEqual(Telemavix.Core.Localization.CoreStrings.Overlay_ScooterBattery, OverlayRenderer.DefaultLabel(new ScooterBatteryElement { X = 0, Y = 0 }));
		Assert.AreEqual(Telemavix.Core.Localization.CoreStrings.Overlay_ThermometerBattery, OverlayRenderer.DefaultLabel(new ThermometerBatteryElement { X = 0, Y = 0 }));

		foreach (ReadingBatteryElement battery in new ReadingBatteryElement[] { new DeviceBatteryElement { X = 0, Y = 0, Label = "B" }, new ScooterBatteryElement { X = 0, Y = 0, Label = "B" }, new ThermometerBatteryElement { X = 0, Y = 0, Label = "B" } })
		{
			ReadingBatteryElement icon = battery switch
			{
				DeviceBatteryElement d => d with { ShowIcon = true, ColorByCharge = true },
				ScooterBatteryElement s => s with { ShowIcon = true, ColorByCharge = true },
				_ => ((ThermometerBatteryElement)battery) with { ShowIcon = true, ColorByCharge = true }
			};
			var plainBox = OverlayElementBounds.GetBounds(battery.Type, 0, 0, 1, label: battery.Label, element: battery);
			var iconBox = OverlayElementBounds.GetBounds(battery.Type, 0, 0, 1, label: icon.Label, element: icon);
			Assert.IsTrue(iconBox.Width > plainBox.Width, battery.Type.ToString());
			Assert.IsTrue(OverlayElementBounds.SupportsTextAlign(battery) && OverlayElementBounds.SupportsStatParts(battery), battery.Type.ToString());
		}
	}

	[TestMethod]
	public void TheNewWidgetsRoundTripThroughJsonAndHaveLabelsBoxesAndOptions()
	{
		OverlayElement[] widgets =
		[
			new ScooterBatteryElement { X = 1, Y = 2, ShowIcon = true, ShowTemperature = true, Units = UnitSystem.Imperial }, new ScooterRangeElement { X = 1, Y = 2, Units = UnitSystem.Imperial },
			new ScooterTripElement { X = 1, Y = 2 }, new ScooterOdometerElement { X = 1, Y = 2, Label = "Total" }, new HumidityElement { X = 1, Y = 2 }, new ThermometerBatteryElement { X = 1, Y = 2, ShowTemperature = true }
		];
		foreach (OverlayElement widget in widgets)
		{
			Assert.AreEqual(widget, JsonSerializer.Deserialize<OverlayElement>(JsonSerializer.Serialize(widget)), widget.Type.ToString());
			Assert.IsFalse(string.IsNullOrEmpty(OverlayRenderer.DefaultLabel((LabeledStatElement)widget)), widget.Type.ToString());
			Assert.IsFalse(OverlayElementBounds.GetBounds(widget.Type, 0, 0, 1, element: widget).IsEmpty, widget.Type.ToString());
			Assert.IsTrue(OverlayElementBounds.SupportsTextAlign(widget), widget.Type.ToString());
		}

		Assert.IsTrue(OverlayElementBounds.SupportsDecimals(new ScooterRangeElement { X = 0, Y = 0 }));
		Assert.IsFalse(OverlayElementBounds.SupportsDecimals(new HumidityElement { X = 0, Y = 0 }), "a percent is whole");
	}

	[TestMethod]
	public void TheScooterAndThermometerWidgetsDrawFromTheirReadingsAndStayIdempotent()
	{
		var phone = new PhoneReading(Vehicle: new VehicleTelemetry(BatteryPercent: 64, Temperature: 21.5, Current: -1, RangeKilometers: 18.4, TripKilometers: 3.2, OdometerKilometers: 1234.5),
			Ambient: new AmbientTelemetry(TemperatureCelsius: 9.5, HumidityPercent: 71, BatteryPercent: 88));
		TelemetryFrame raw = Frame(phone);
		List<DerivedFrame> frames = TelemetryProcessor.Process([raw, raw with { FrameNumber = 1, SampleTimeSeconds = 1 }], null);
		OverlayElement[] layout =
		[
			new ScooterBatteryElement { X = 100, Y = 100, ShowIcon = true, ColorByCharge = true, ShowTemperature = true }, new ScooterRangeElement { X = 100, Y = 400 },
			new ScooterTripElement { X = 100, Y = 700 }, new ScooterOdometerElement { X = 100, Y = 1000, Units = UnitSystem.Imperial }, new HumidityElement { X = 700, Y = 100 },
			new ThermometerBatteryElement { X = 700, Y = 400, ShowTemperature = true }
		];
		using var renderer = new OverlayRenderer(1280, 720, 0, layout, frames, showWatermark: false);
		byte[] first = new byte[renderer.FrameBufferSize()], second = new byte[first.Length];
		renderer.RenderInto(frames[0], first, premultiplied: true);
		renderer.RenderInto(frames[1], second, premultiplied: true);

		Assert.IsTrue(first.Any(b => b != 0));
		CollectionAssert.AreEqual(first, second);

		using var withoutReadings = new OverlayRenderer(1280, 720, 0, layout, TelemetryProcessor.Process([Frame(null), Frame(null) with { FrameNumber = 1, SampleTimeSeconds = 1 }], null), showWatermark: false);
		Assert.IsNotNull(withoutReadings);
	}
}
