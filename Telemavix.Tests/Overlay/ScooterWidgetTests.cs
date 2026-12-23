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
		OverlayElementType.ScooterSpeed, OverlayElementType.Humidity, OverlayElementType.ThermometerBattery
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
		Assert.IsFalse(OverlayDataRequirements.IsSupported(OverlayElementType.ScooterSpeed, scooter));
		Assert.IsTrue(OverlayDataRequirements.IsSupported(OverlayElementType.ScooterSpeed, OverlayAvailability.Of([Frame(new PhoneReading(Vehicle: new VehicleTelemetry(SpeedRaw: 0)))], false, null)), "standing still is a real speed");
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
			Vehicle: new VehicleTelemetry(BatteryPercent: 70, Temperature: 22, Current: 2.5),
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
		Assert.IsTrue(BatteryReadings.IsCharging(scooter, frame), "the scooter's current is positive while it charges");
		Assert.IsFalse(BatteryReadings.IsCharging(thermometer, frame));
		Assert.IsFalse(BatteryReadings.IsCharging(scooter, Frame(new PhoneReading(Vehicle: new VehicleTelemetry(Current: -4)))));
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
			new ScooterSpeedElement { X = 1, Y = 2, Units = UnitSystem.Imperial, Decimals = 1 }, new ScooterTripElement { X = 1, Y = 2 }, new ScooterOdometerElement { X = 1, Y = 2, Label = "Total" }, new HumidityElement { X = 1, Y = 2 }, new ThermometerBatteryElement { X = 1, Y = 2, ShowTemperature = true }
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
	public void TheScooterSpeedIsReadInTenthsAndDrawnApartFromTheGpsSpeed()
	{
		Assert.AreEqual(25, new VehicleTelemetry(SpeedRaw: 250).SpeedKmh);
		Assert.IsNull(new VehicleTelemetry(BatteryPercent: 50).SpeedKmh);
		Assert.IsFalse(JsonSerializer.Serialize(new VehicleTelemetry(SpeedRaw: 250)).Contains("SpeedKmh"));

		byte[] Render(double raw, UnitSystem units)
		{
			TelemetryFrame frame = Frame(new PhoneReading(Vehicle: new VehicleTelemetry(SpeedRaw: raw)));
			List<DerivedFrame> frames = TelemetryProcessor.Process([frame, frame with { FrameNumber = 1, SampleTimeSeconds = 1 }], null);
			using var renderer = new OverlayRenderer(1280, 720, 0, [new ScooterSpeedElement { X = 100, Y = 200, Units = units }], frames, showWatermark: false);
			byte[] pixels = new byte[renderer.FrameBufferSize()];
			renderer.RenderInto(frames[0], pixels, premultiplied: true);
			return pixels;
		}

		CollectionAssert.AreNotEqual(Render(120, UnitSystem.Metric), Render(250, UnitSystem.Metric));
		CollectionAssert.AreNotEqual(Render(250, UnitSystem.Metric), Render(250, UnitSystem.Imperial));
	}

	private static DerivedFrame Moving(int second, double gpsKmh, double? scooterKmh, bool fix = true)
	{
		TelemetryFrame raw = Frame(scooterKmh is null ? null : new PhoneReading(Vehicle: new VehicleTelemetry(SpeedRaw: scooterKmh * 10))) with { FrameNumber = second, SampleTimeSeconds = second, HasGpsFix = fix };
		return new DerivedFrame(raw, gpsKmh, 0, 0, 0, 0, 0, default, 0, 0, 1, 0, 0);
	}

	private static byte[] Gauge(SpeedSource source, DerivedFrame[] frames, int shown = 0, SpeedGaugeTheme theme = SpeedGaugeTheme.Default, bool scooterWhenGpsLost = false)
	{
		using var renderer = new OverlayRenderer(1280, 720, 0, [new SpeedGaugeElement { X = 1000, Y = 1000, MaxSpeed = 60, Source = source, Theme = theme, ScooterWhenGpsLost = scooterWhenGpsLost }], frames, frames.Max(f => f.SpeedKmh), false);
		byte[] pixels = new byte[renderer.FrameBufferSize()];
		renderer.RenderInto(frames[shown], pixels, premultiplied: true);
		return pixels;
	}

	[TestMethod]
	public void TheSpeedGaugeShowsTheChosenSource()
	{
		byte[] twenty = Gauge(SpeedSource.Gps, [Moving(0, 20, null)]), thirty = Gauge(SpeedSource.Gps, [Moving(0, 30, null)]);
		DerivedFrame[] both = [Moving(0, 20, 30), Moving(1, 20, null)];

		CollectionAssert.AreNotEqual(twenty, thirty);
		CollectionAssert.AreEqual(twenty, Gauge(SpeedSource.Gps, both));
		CollectionAssert.AreEqual(thirty, Gauge(SpeedSource.Scooter, both));
		CollectionAssert.AreEqual(twenty, Gauge(SpeedSource.Scooter, [Moving(0, 20, null)]), "no scooter in the recording");
		CollectionAssert.AreEqual(thirty, Gauge(SpeedSource.Gps, [Moving(0, 0, 30, false)]), "no GPS in the recording");
	}

	[TestMethod]
	[DataRow(SpeedGaugeTheme.Default)]
	[DataRow(SpeedGaugeTheme.Ring)]
	[DataRow(SpeedGaugeTheme.Legacy)]
	[DataRow(SpeedGaugeTheme.Modern)]
	public void WhileItsSourceIsLostTheGaugeShowsNoSpeed(SpeedGaugeTheme theme)
	{
		byte[] scooterLost = Gauge(SpeedSource.Scooter, [Moving(0, 20, 30), Moving(1, 20, null)], 1, theme);
		byte[] gpsLost = Gauge(SpeedSource.Gps, [Moving(0, 20, 30), Moving(1, 0, 30, false)], 1, theme);

		CollectionAssert.AreEqual(scooterLost, gpsLost, "neither shows the other source's speed");
		CollectionAssert.AreNotEqual(Gauge(SpeedSource.Gps, [Moving(0, 0, null)], theme: theme), gpsLost, "a loss is not a stop");
		CollectionAssert.AreNotEqual(Gauge(SpeedSource.Gps, [Moving(0, 20, null)], theme: theme), scooterLost);
	}

	[TestMethod]
	[DataRow(false)]
	[DataRow(true)]
	public void APausedTrackIsAStopAndNotALoss(bool scooterWhenGpsLost)
	{
		DerivedFrame paused = Moving(1, 0, 30, false);
		paused = paused with { Raw = paused.Raw with { TimerPaused = true } };

		CollectionAssert.AreEqual(Gauge(SpeedSource.Gps, [Moving(0, 0, null)]), Gauge(SpeedSource.Gps, [Moving(0, 20, 30), paused], 1, scooterWhenGpsLost: scooterWhenGpsLost));
	}

	[TestMethod]
	public void TheScootersSpeedStandsInForALostGpsWhenAskedTo()
	{
		DerivedFrame[] frames = [Moving(0, 20, 30), Moving(1, 0, 30, false), Moving(2, 0, null, false)];

		CollectionAssert.AreEqual(Gauge(SpeedSource.Gps, [Moving(0, 20, null)]), Gauge(SpeedSource.Gps, frames, scooterWhenGpsLost: true), "the GPS comes first");
		CollectionAssert.AreEqual(Gauge(SpeedSource.Gps, [Moving(0, 30, null)]), Gauge(SpeedSource.Gps, frames, 1, scooterWhenGpsLost: true));
		CollectionAssert.AreEqual(Gauge(SpeedSource.Gps, frames, 2), Gauge(SpeedSource.Gps, frames, 2, scooterWhenGpsLost: true), "both lost");
	}

	[TestMethod]
	[DataRow(20)]
	[DataRow(2)]
	public void TheSpeedRunsOnThroughAHandoverAndSettlesQuickly(int lostFrames)
	{
		DerivedFrame[] frames =
		[
			.. Enumerable.Range(0, 60).Select(i =>
			{
				bool fix = i < 20 || i >= 20 + lostFrames;
				DerivedFrame frame = Moving(i, fix ? 20 : 0, 25, fix);
				bool back = i == 20 + lostFrames;
				return frame with { Raw = frame.Raw with { SampleTimeSeconds = i / 10.0, StartsAfterGap = back, GapWithinRecording = back }, StartsAfterCut = back };
			})
		];
		SpeedHandovers handovers = SpeedHandovers.Find(frames, f => f.Raw.HasGpsFix ? f.SpeedKmh : null, f => f.Raw.Phone!.Vehicle!.SpeedKmh);
		double At(double seconds)
		{
			DerivedFrame frame = FrameInterpolation.At(frames, seconds);
			return (frame.Raw.HasGpsFix ? frame.SpeedKmh : 25) + handovers.OffsetAt(frame.Raw.SampleTimeSeconds);
		}

		// The first frame after a gap is drawn for the whole step before it, so there the fade moves by a step of the frames, not of the picture.
		for (int i = 1; i <= 295; i++) Assert.IsLessThan(1.5, Math.Abs(At(i / 50.0) - At((i - 1) / 50.0)), $"a jump at {i / 50.0} s");
		Assert.AreEqual(20, At(1.9), 1e-9);
		if (lostFrames == 20) Assert.AreEqual(25, At(2.5), 1e-9);
		Assert.AreEqual(20, At(2 + lostFrames / 10.0 + SpeedHandovers.FadeSeconds), 1e-9);
	}

	[TestMethod]
	public void NoSpeedIsCarriedOverACutOrFromNothing()
	{
		DerivedFrame With(double seconds, bool fix, double? scooter, bool cut = false)
		{
			DerivedFrame frame = Moving(0, fix ? 20 : 0, scooter, fix);
			return frame with { Raw = frame.Raw with { SampleTimeSeconds = seconds }, StartsAfterCut = cut };
		}

		double Offset(params DerivedFrame[] frames) => SpeedHandovers.Find(frames, f => f.Raw.HasGpsFix ? f.SpeedKmh : null, f => f.Raw.Phone?.Vehicle?.SpeedKmh).OffsetAt(frames[^1].Raw.SampleTimeSeconds);

		Assert.AreNotEqual(0, Offset(With(0, true, 25), With(0.1, false, 25)));
		Assert.AreEqual(0, Offset(With(0, true, 25), With(0.1, false, 25, true)));
		Assert.AreEqual(0, Offset(With(0, false, null), With(0.1, true, null)));
		Assert.AreEqual(0, Offset(With(0, true, 25), With(3, false, 25)));
	}

	[TestMethod]
	public void TheAutomaticScaleFitsTheScootersSpeedOnlyWhereItStandsIn()
	{
		using var renderer = new OverlayRenderer(1280, 720, 0, [], [Moving(0, 18, 58), Moving(1, 0, 38, false)], 18, false);

		Assert.AreEqual(20, renderer.AutoGaugeMaxSpeed(UnitSystem.Metric));
		Assert.AreEqual(40, renderer.AutoGaugeMaxSpeed(UnitSystem.Metric, SpeedSource.Gps, true));
	}

	[TestMethod]
	public void TheAutomaticScaleOfTheGaugeFollowsItsSource()
	{
		DerivedFrame[] frames = [Moving(0, 18, 38), Moving(1, 18, null)];
		using var renderer = new OverlayRenderer(1280, 720, 0, [], frames, 18, false);

		Assert.AreEqual(20, renderer.AutoGaugeMaxSpeed(UnitSystem.Metric));
		Assert.AreEqual(40, renderer.AutoGaugeMaxSpeed(UnitSystem.Metric, SpeedSource.Scooter));

		renderer.SetFrames([Moving(0, 18, null)], 0, 18);
		Assert.AreEqual(20, renderer.AutoGaugeMaxSpeed(UnitSystem.Metric, SpeedSource.Scooter));
	}

	[TestMethod]
	public void TheGaugeKeepsItsSourceInAPresetAndAnOldPresetStaysOnGps()
	{
		OverlayElement gauge = new SpeedGaugeElement { X = 1, Y = 2, Source = SpeedSource.Scooter, ScooterWhenGpsLost = true };
		string json = JsonSerializer.Serialize(gauge);

		Assert.AreEqual(gauge, JsonSerializer.Deserialize<OverlayElement>(json));
		string old = json.Replace("\"Source\":1,", "");
		Assert.AreNotEqual(json, old);
		Assert.AreEqual(SpeedSource.Gps, ((SpeedGaugeElement)JsonSerializer.Deserialize<OverlayElement>(old)!).Source);
	}

	[TestMethod]
	public void TheGaugeNeedsGpsOrTheScootersSpeed()
	{
		Assert.IsTrue(OverlayDataRequirements.IsSupported(OverlayElementType.SpeedGauge, new OverlayAvailability(false, false, false, ScooterSpeed: true)));
		Assert.IsFalse(OverlayDataRequirements.IsSupported(OverlayElementType.SpeedGauge, new OverlayAvailability(false, false, false, ScooterBattery: true)));
	}

	[TestMethod]
	public void TheScooterSpeedRunsOnBetweenItsReadingsAndTheOthersAreHeld()
	{
		var start = new DateTime(2026, 12, 23, 12, 0, 0, DateTimeKind.Utc);
		ExternalPhoneSample At(double seconds, VehicleTelemetry vehicle) => new(start.AddSeconds(seconds), new PhoneReading(Vehicle: vehicle));
		var track = new ExternalTrack([], phoneSamples: [At(0, new(SpeedRaw: 100, BatteryPercent: 80)), At(1, new(SpeedRaw: 200, BatteryPercent: 79)), At(2, new(BatteryPercent: 79)), At(300, new(SpeedRaw: 0)), At(301, new(SpeedRaw: 0))]);

		VehicleTelemetry between = track.PhoneAt(start.AddSeconds(0.25))!.Vehicle!;
		Assert.AreEqual(12.5, between.SpeedKmh!.Value, 1e-9);
		Assert.AreEqual(80, between.BatteryPercent);
		Assert.AreEqual(20, track.PhoneAt(start.AddSeconds(1.5))!.Vehicle!.SpeedKmh, "the next reading has no speed to run to");
		Assert.IsNull(track.PhoneAt(start.AddSeconds(2.5))!.Vehicle!.SpeedKmh);

		DerivedFrame first = Moving(0, 0, 10), second = Moving(1, 0, 20);
		second = second with { Raw = second.Raw with { SampleTimeSeconds = 0.1 } };
		Assert.AreEqual(12.5, FrameInterpolation.At([first, second], 0.025).Raw.Phone!.Vehicle!.SpeedKmh!.Value, 1e-9);
	}

	[TestMethod]
	public void TheScooterAndThermometerWidgetsDrawFromTheirReadingsAndStayIdempotent()
	{
		var phone = new PhoneReading(Vehicle: new VehicleTelemetry(BatteryPercent: 64, Temperature: 21.5, Current: -1, SpeedRaw: 214, RangeKilometers: 18.4, TripKilometers: 3.2, OdometerKilometers: 1234.5),
			Ambient: new AmbientTelemetry(TemperatureCelsius: 9.5, HumidityPercent: 71, BatteryPercent: 88));
		TelemetryFrame raw = Frame(phone);
		List<DerivedFrame> frames = TelemetryProcessor.Process([raw, raw with { FrameNumber = 1, SampleTimeSeconds = 1 }], null);
		OverlayElement[] layout =
		[
			new ScooterBatteryElement { X = 100, Y = 100, ShowIcon = true, ColorByCharge = true, ShowTemperature = true }, new ScooterRangeElement { X = 100, Y = 400 }, new ScooterSpeedElement { X = 700, Y = 700 },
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
