using SkiaSharp;
using Telemavix.Core.Localization;

namespace Telemavix.Core.Overlay;

/// <summary>Layers: top to bottom, null in a preset no layer was ever changed in - see OverlayLayers.Normalize.</summary>
public sealed record OverlayPreset(string Id, string Name, List<OverlayElement> Elements)
{
	/// <summary>The id of the credit widget of the map-backdrop's (OverlayRenderer.BackdropCredit).</summary>
	public const string BackdropCreditId = "MapAttribution.Backdrop";

	public List<OverlayLayer>? Layers { get; init; }

	/// <summary>Set by OverlayPresetStore.Save when the preset is first saved and each time its content changes; null for the built-in Default.</summary>
	public DateTime? CreatedUtc { get; init; }

	public DateTime? UpdatedUtc { get; init; }

	/// <summary>
	///     The built-in default layout, in OverlayElementBounds' 4K reference space - the same space every widget's
	///     X/Y is in, so it fits any resolution and aspect ratio without being rebuilt for one.
	/// </summary>
	// The default watermark's seconds on screen, and its baseline under the progress bar's center - where the bar is drawn.
	private const double WatermarkSeconds = 6;
	private const float WatermarkBelowBar = 14;
	// The drone layouts keep the credit longer, and what comes in after it (the height profile) waits for it.
	private const double DroneWatermarkSeconds = 12;

	/// <summary>
	///     The layout for a DJI drone's footage: the default one without what a drone has no data for (the camera's roll and G-force, a
	///     gradient, a heading, the sun, the date) or doesn't need (the GPS alert - the flight alerts are the drone's - the climb rate,
	///     the flight mode, the progress bar). The battery is in the top left corner, the radio link and the GPS are a row in the top right, the flight alerts sit at the top center,
	///     the distance and the trip's figures are a column down the left under the battery (the height is the profile's, below), the height profile, the speed
	///     gauge and the map are where the default has them. The height profile is on the bottom guide, where the progress bar would be, and comes in after the watermark.
	/// </summary>
	public static OverlayPreset CreateDrone(string id, string name)
	{
		OverlayPreset basis = CreateDefault(id, name);
		OverlayElement date = basis.Elements.First(e => e is DateTimeTextElement);
		const float width = OverlayElementBounds.ReferenceWidth;
		const float m = OverlayElementBounds.Margin;
		float top = date.Y;
		// On the bottom guide, where the default keeps the progress bar (this layout leaves the bar out); the profile only comes in once the watermark has gone.
		float chartY = OverlayElementBounds.ReferenceHeight - m - (OverlayElementBounds.ChartTop + OverlayElementBounds.ChartHeight + 1);
		float gpsX = width - m - DroneGpsWidth, signalX = gpsX - DroneTopGap - DroneSignalWidth;
		float sticksX = width - m - (OverlayElementBounds.StickPadSize * 2 + OverlayElementBounds.StickPadGap), dialX = width - m - OverlayElementBounds.DroneDialRadius;
		DroneBatteryElement droneBattery = basis.Elements.OfType<DroneBatteryElement>().Single() with
		{
			X = m, Y = top, Visible = true, ShowIcon = true, ColorByCharge = true, ShowVoltage = true,
			ShowTemperature = false, ShowCurrent = true, CurrentBesideVoltage = true, ShowCells = false
		};
		SKRect batteryBox = OverlayElementBounds.GetBounds(droneBattery.Type, 0, 0, 1, element: droneBattery);
		OverlayElement distance = basis.Elements.First(e => e is DistanceElement);
		SKRect distanceBox = OverlayElementBounds.GetBounds(distance.Type, 0, 0, 1, element: distance);
		float rowGap = StatColumnStep - distanceBox.Height;
		float distanceY = top + batteryBox.Bottom + rowGap - distanceBox.Top;

		return basis with
		{
			Elements =
			[
				.. basis.Elements.Select(e => e switch
				{
					DateTimeTextElement or ElevationElement or GradientElement or RollGaugeElement or GMeterElement or SunWidgetElement or GpsAlertElement
						or TripProgressBarElement => e with { Visible = false },
					CompassElement compass => compass with { Visible = false, DotWhenNotFacingTravel = true },
					WatermarkElement => e with { DisappearAtSeconds = DroneWatermarkSeconds },
					SpeedGaugeElement speed => speed with { Theme = SpeedGaugeTheme.Modern },
					ProfileChartElement chart => chart with { Y = chartY, AppearAtSeconds = DroneWatermarkSeconds, Visible = true, Series = ProfileSeries.Height, Axis = ProfileAxis.Time, AutoHeight = true },
					MapWidgetElement map => map with { MapZoom = 17, MapDynamicZoom = true, MapDynamicZoomMaxFactor = 3, ShowEsriLabels = false, RotateWithHeading = true, DotWhenNotFacingTravel = true },
					DroneBatteryElement => droneBattery,
					SignalElement => e with { X = signalX, Y = top, Visible = true },
					SatellitesElement => e with { X = gpsX, Y = top, Visible = true },
					FlightAlertsElement alerts => alerts with { Visible = true, ShowSeconds = 5, MaxLines = 2 },
					RcSticksElement => e with { X = sticksX, Y = top + DroneControlsTop, Visible = true },
					AttitudeIndicatorElement => e with { X = dialX, Y = top + DroneControlsTop + OverlayElementBounds.StickPadSize + DroneControlsGap + OverlayElementBounds.DroneDialRadius, Visible = true },
					Orientation3DElement orientation => orientation with
					{
						X = dialX, Y = top + DroneControlsTop + OverlayElementBounds.StickPadSize + 2 * DroneControlsGap + OverlayElementBounds.DroneDialRadius * 3, Visible = true, SpinRotors = true
					},
					HeightElement or HomeDistanceElement => e with { Visible = false },
					DistanceElement => e with { X = m, Y = distanceY },
					TripStatElement => e with { X = m, Y = distanceY + StatColumnStep, Visible = true },
					_ => e
				})
			]
		};
	}

	/// <summary>
	///     An FPV goggles' OSD, not the DJI layout: everything that is shown is white, text on a see-through ground. The aircraft's own state
	///     is along the edges - battery, radio link and GPS in a row top left, the flight timer and the height, the distance to home, the distance flown and the
	///     average speed in a column top right, the records (top speed, highest point, farthest from home) and the climb rate below them in a column down the left under the battery, the flight mode top center over the alerts (three, 3 s, fading in 0.12 s and sliding in) - and the instruments
	///     are along the bottom: the attitude indicator and the 3D orientation in the middle, the remote's sticks and the speed gauge right.
	///     The map is bottom left (with its credit). The date and time sit under the flight timer. No profile, sun or camera gauges.
	/// </summary>
	public static OverlayPreset CreateFpv(string id, string name)
	{
		OverlayPreset basis = CreateDefault(id, name);
		const float width = OverlayElementBounds.ReferenceWidth, height = OverlayElementBounds.ReferenceHeight, m = OverlayElementBounds.Margin;
		float top = basis.Elements.First(e => e is DateTimeTextElement).Y;
		float signalX = m + FpvBatteryWidth + DroneTopGap, gpsX = signalX + FpvSignalWidth + DroneTopGap, leftY = top + FpvLeftColumnTop;
		float bottom = height - m;

		// A widget whose text ends on the right margin, lined up to the right: the box is the widget's own, so its left edge follows its width.
		OverlayElement OnRightEdge(StyledOverlayElement e, float y)
		{
			StyledOverlayElement aligned = e with { Y = y, Visible = true, TextAlign = TextAlign.Right };
			return aligned with { X = width - m - OverlayElementBounds.TextBoxRight(aligned) };
		}

		OverlayElement AtTopCenter(StyledOverlayElement e)
		{
			StyledOverlayElement centered = e with { Y = top, Visible = true, TextAlign = TextAlign.Center };
			return centered with { X = width / 2f - OverlayElementBounds.TextBoxRight(centered) / 2 };
		}

		const float dial = OverlayElementBounds.DroneDialRadius;
		// Centered in the gap between the 3D orientation's right edge and the speed gauge's left edge.
		float orientationRight = width / 2f + dial + FpvDialGap / 2 + dial;
		float speedLeft = basis.Elements.First(e => e is SpeedGaugeElement).X - OverlayElementBounds.SpeedRadius;
		float sticksX = (orientationRight + speedLeft) / 2 - (OverlayElementBounds.StickPadSize * 2 + OverlayElementBounds.StickPadGap) / 2;
		const string white = "#FFFFFF";

		return basis with
		{
			Elements =
			[
				.. basis.Elements.Select(e =>
				{
					OverlayElement placed = e switch
					{
						DroneBatteryElement battery => battery with { X = m, Y = top, Visible = true, ShowTemperature = true, ShowCurrent = true, CurrentBesideVoltage = true, ShowCells = true },
						SignalElement => e with { X = signalX, Y = top, Visible = true },
						SatellitesElement => e with { X = gpsX, Y = top, Visible = true },
						FlightModeElement f => AtTopCenter(f),
						FlightAlertsElement alerts => alerts with { X = width / 2f, Y = top + FpvAlertsBelowTop, Visible = true, ShowSeconds = 3, MaxLines = 3, FadeSeconds = 0.12, SlideIn = true },
						ElapsedTimeTextElement t => OnRightEdge(t, top),
						DateTimeTextElement d => OnRightEdge(d, top + FpvDateBelowTime),
						HeightElement h => OnRightEdge(h, top + FpvRightColumnTop),
						HomeDistanceElement d => OnRightEdge(d, top + FpvRightColumnTop + FpvRowStep),
						DistanceElement d => OnRightEdge(d, top + FpvRightColumnTop + 2 * FpvRowStep),
						VerticalSpeedElement => e with { X = m, Y = leftY + 3 * FpvRowStep, Visible = true },
						TripStatElement => e with { X = m, Y = leftY, Visible = true },
						RcSticksElement => e with { X = sticksX, Y = bottom - OverlayElementBounds.StickPadSize, Visible = true },
						AttitudeIndicatorElement => e with { X = width / 2f - dial - FpvDialGap / 2, Y = bottom - dial, Visible = true },
						Orientation3DElement orientation => orientation with { X = width / 2f + dial + FpvDialGap / 2, Y = bottom - dial, Visible = true, SpinRotors = true },
						MapWidgetElement map => map with { MapZoom = 17, MapDynamicZoom = true, MapDynamicZoomMaxFactor = 3, ShowEsriLabels = false, RotateWithHeading = true, DotWhenNotFacingTravel = true },
						CompassElement compass => compass with { Visible = false, DotWhenNotFacingTravel = true },
						WatermarkElement => e with { DisappearAtSeconds = DroneWatermarkSeconds, Y = bottom - dial * 2 - OverlayElementBounds.WatermarkNoticeGap - FpvWatermarkAboveDials },
						SpeedGaugeElement speed => speed with { Theme = SpeedGaugeTheme.Modern },
						MapAttributionElement => e,
						_ => e with { Visible = false }
					};
					return placed switch
					{
						LabeledStatElement stat => stat with { AccentColor = white },
						_ => placed
					};
				}),
				OnRightEdge(new TripStatElement { X = m, Y = 0, Stat = TripStatKind.AverageSpeed, AccentColor = white, Id = "TripStat.AverageSpeed" }, top + FpvRightColumnTop + 3 * FpvRowStep),
				new TripStatElement { X = m, Y = leftY + FpvRowStep, Stat = TripStatKind.MaxHeight, AccentColor = white, Id = "TripStat.MaxHeight" },
				new TripStatElement { X = m, Y = leftY + 2 * FpvRowStep, Stat = TripStatKind.MaxHomeDistance, AccentColor = white, Id = "TripStat.MaxHomeDistance" }
			]
		};
	}

	/// <summary>
	///     The layout for a ride recorded with Telemavix GPS (a phone on a bike or a motorcycle): the default one without the camera's roll gauge and G-meter, which a track
	///     has no data for. The trip's figures (moving time, average and top speed) and the elevation profile are off, as in the default layout; the stats column is the default one.
	///     The phone's own readings are a column down the right edge, where the G-meter was, lined up to the right and in the order of what they say: the connections (the GPS with its
	///     signal bars and the fix's accuracy, the GSM signal), the phone itself (its battery with the temperature under the percent), then the air (pressure, light). The GPS alert is the top center.
	///     Where a widget has no data behind it, it is turned off at render time as everywhere (OverlayDataRequirements).
	/// </summary>
	public static OverlayPreset CreateTelemavixGps(string id, string name)
	{
		OverlayPreset basis = CreateDefault(id, name);
		float top = basis.Elements.First(e => e is DateTimeTextElement).Y;

		Dictionary<OverlayElementType, OverlayElement> column = RightEdgeColumn(top,
		[
			basis.Elements.OfType<SatellitesElement>().Single() with { ShowAccuracy = true }, basis.Elements.OfType<CellSignalElement>().Single(),
			basis.Elements.OfType<DeviceBatteryElement>().Single() with { ShowIcon = true, ColorByCharge = true, ShowTemperature = true, Label = CoreStrings.Overlay_PhoneBattery },
			basis.Elements.OfType<PressureElement>().Single(), basis.Elements.OfType<LightElement>().Single()
		]);

		return basis with
		{
			Elements =
			[
				.. basis.Elements.Select(e => e switch
				{
					RollGaugeElement or GMeterElement => e with { Visible = false },
					GpsAlertElement alert => GpsAlertAtTopCenter(alert, top),
					SatellitesElement or CellSignalElement or DeviceBatteryElement or PressureElement or LightElement => column[e.Type] with { Id = e.Id },
					_ => e
				})
			]
		};
	}

	/// <summary>
	///     Telemavix GPS with the scooter and the outdoor thermometer the phone is paired with, laid out by what the readings are about instead of who measured them. The left side keeps
	///     the track's stats and the map; the right edge is one column from the top down to the speed gauge: the phone's status (GPS, mobile signal, battery) as a row, the weather (the air's
	///     temperature and humidity, the pressure) under it, and the scooter's battery, with its temperature, just above the gauge it goes with. The phone battery's temperature is left out - the
	///     air's is shown instead - and so are the light, the thermometer's battery, the scooter's speed, range, trip and odometer (the gauge and the track's own distance say the speed and the trip, the others are
	///     no live reading of the ride), which are off like in the default layout. A widget the ride has no reading for is turned off at render time (OverlayDataRequirements).
	/// </summary>
	public static OverlayPreset CreateTelemavixGpsExtended(string id, string name)
	{
		OverlayPreset basis = CreateTelemavixGps(id, name);
		OverlayPreset original = CreateDefault(id, name);
		float top = basis.Elements.First(e => e is DateTimeTextElement).Y;

		Dictionary<OverlayElementType, OverlayElement> phone = RightEdgeRow(top,
		[
			basis.Elements.OfType<SatellitesElement>().Single(), basis.Elements.OfType<CellSignalElement>().Single(),
			basis.Elements.OfType<DeviceBatteryElement>().Single() with { ShowTemperature = false }
		], out float rowBottom);

		Dictionary<OverlayElementType, OverlayElement> weather = RightEdgeColumn(rowBottom + ExtendedGroupGap,
		[
			basis.Elements.OfType<AmbientTemperatureElement>().Single() with { Label = CoreStrings.Overlay_AirTemperature }, basis.Elements.OfType<HumidityElement>().Single(),
			basis.Elements.OfType<PressureElement>().Single()
		]);

		// Its ink bottom is just above the gauge's top: placed at the top first to learn how tall it is.
		SpeedGaugeElement gauge = basis.Elements.OfType<SpeedGaugeElement>().Single();
		ScooterBatteryElement battery = basis.Elements.OfType<ScooterBatteryElement>().Single() with { ShowIcon = true, ColorByCharge = true, ShowTemperature = true };
		float batteryHeight = BoxOf(battery).Height;
		Dictionary<OverlayElementType, OverlayElement> scooter = RightEdgeColumn(gauge.Y - OverlayElementBounds.SpeedRadius - ExtendedGroupGap - batteryHeight, [battery]);

		return basis with
		{
			Elements =
			[
				.. basis.Elements.Select(e => e switch
				{
					SatellitesElement or CellSignalElement or DeviceBatteryElement => phone[e.Type] with { Id = e.Id },
					AmbientTemperatureElement or HumidityElement or PressureElement => weather[e.Type] with { Id = e.Id },
					ScooterBatteryElement => scooter[e.Type] with { Id = e.Id },
					LightElement or ThermometerBatteryElement or ScooterSpeedElement or ScooterRangeElement or ScooterTripElement or ScooterOdometerElement => original.Elements.Single(o => o.Id == e.Id),
					_ => e
				})
			]
		};
	}

	/// <summary>The gap between a group of widgets and the one beside or under it in the extended Telemavix GPS layout (on top of the gap a stat has under itself).</summary>
	private const float ExtendedGroupGap = 70;

	/// <summary>A widget's box around its anchor, measured with its own caption.</summary>
	private static SKRect BoxOf(StyledOverlayElement e)
	{
		return OverlayElementBounds.GetBounds(e.Type, 0, 0, 1, label: (e as LabeledStatElement)?.Label, element: e);
	}

	/// <summary>
	///     The widgets side by side ending on the right margin, in the order given from the left, each lined up to the right and their tops on `edge`; `bottom` is where the lowest one ends.
	/// </summary>
	private static Dictionary<OverlayElementType, OverlayElement> RightEdgeRow(float edge, IReadOnlyList<StyledOverlayElement> elements, out float bottom, float gap = 90)
	{
		float right = OverlayElementBounds.ReferenceWidth - OverlayElementBounds.Margin;
		Dictionary<OverlayElementType, OverlayElement> row = [];
		bottom = edge;
		foreach (StyledOverlayElement e in elements.Reverse())
		{
			StyledOverlayElement aligned = e with { Visible = true, TextAlign = TextAlign.Right };
			SKRect box = BoxOf(aligned);
			aligned = aligned with { Y = edge - box.Top, X = right - OverlayElementBounds.TextBoxRight(aligned) };
			row[e.Type] = aligned;
			bottom = Math.Max(bottom, aligned.Y + box.Bottom);
			right = aligned.X + box.Left - gap;
		}

		return row;
	}

	/// <summary>The GPS alert at the top center, on the row of the date and a right-edge column; its panel is as high as a stat, so nothing sits under it.</summary>
	private static OverlayElement GpsAlertAtTopCenter(GpsAlertElement alert, float top)
	{
		SKRect box = OverlayElementBounds.GetBounds(OverlayElementType.GpsAlert, 0, 0, 1);
		return alert with { X = OverlayElementBounds.ReferenceWidth / 2f - (box.Left + box.Right) / 2, Y = top - box.Top };
	}

	/// <summary>
	///     The widgets lined up to the right in a column down the right edge, from `top`: each under the one before it by the gap a plain stat has between two
	///     (the column's step less a stat's height). Keyed by type, the id is left for the caller. The text ends on `rightEdge` - the right margin without one.
	/// </summary>
	private static Dictionary<OverlayElementType, OverlayElement> RightEdgeColumn(float top, IReadOnlyList<StyledOverlayElement> elements, float? rightEdge = null)
	{
		float edge = rightEdge ?? OverlayElementBounds.ReferenceWidth - OverlayElementBounds.Margin;
		float statHeight = OverlayElementBounds.GetBounds(OverlayElementType.Pressure, 0, 0, 1).Height;
		float rowGap = StatColumnStep - statHeight;
		float nextRowTop = top;
		Dictionary<OverlayElementType, OverlayElement> column = [];
		foreach (StyledOverlayElement e in elements)
		{
			StyledOverlayElement aligned = e with { Visible = true, TextAlign = TextAlign.Right };
			SKRect box = OverlayElementBounds.GetBounds(e.Type, 0, 0, 1, element: aligned);
			aligned = aligned with { Y = nextRowTop - box.Top };
			nextRowTop += box.Height + rowGap;
			column[e.Type] = aligned with { X = edge - OverlayElementBounds.TextBoxRight(aligned) };
		}

		return column;
	}

	/// <summary>
	///     The layout for an activity recorded by a Garmin watch (a FIT file): the default one: a widget a watch's activity has no data for is switched off by OverlayDataRequirements like for any file.
	///     The watch's own readings are a column down the right edge, where the G-meter was (so the G-meter is off): the heart rate (colored by its zone), the cadence and the battery, with the GPS alert at the top center;
	///     the trip's figures and the elevation profile stay off, as in the default layout. A widget with no data behind it is turned off at render time (OverlayDataRequirements).
	/// </summary>
	public static OverlayPreset CreateGarmin(string id, string name)
	{
		OverlayPreset basis = CreateDefault(id, name);
		float top = basis.Elements.First(e => e is DateTimeTextElement).Y;
		Dictionary<OverlayElementType, OverlayElement> column = RightEdgeColumn(top,
		[
			basis.Elements.OfType<HeartRateElement>().Single() with { ColorByZone = true }, basis.Elements.OfType<CadenceElement>().Single(),
			basis.Elements.OfType<DeviceBatteryElement>().Single() with { ShowIcon = true, ColorByCharge = true }
		]);

		return basis with
		{
			Elements =
			[
				.. basis.Elements.Select(e => e switch
				{
					HeartRateElement or CadenceElement or DeviceBatteryElement => column[e.Type] with { Id = e.Id },
					GMeterElement => e with { Visible = false },
					GpsAlertElement alert => GpsAlertAtTopCenter(alert, top),
					_ => e
				})
			]
		};
	}

	// The widest the GPS and the signal widgets get at 4K (measured), and the gap between them.
	private const float DroneGpsWidth = 240;
	private const float DroneSignalWidth = 280;
	private const float DroneTopGap = 60;
	private const float FpvDateBelowTime = 64, FpvBatteryWidth = 450, FpvSignalWidth = 242, FpvLeftColumnTop = 296, FpvRightColumnTop = 150, FpvRowStep = 160, FpvAlertsBelowTop = 170, FpvDialGap = 60, FpvWatermarkAboveDials = 48;
	private const float StatColumnStep = 190;

	// The sticks and the two dials stacked down the right edge under the top row: where the first starts, and the gap between them.
	private const float DroneControlsTop = 200;
	private const float DroneControlsGap = 40;

	public static OverlayPreset CreateDefault(string id, string name)
	{
		const float width = OverlayElementBounds.ReferenceWidth;
		const float height = OverlayElementBounds.ReferenceHeight;
		const float m = OverlayElementBounds.Margin;

		// Widgets sit with their visible edge (OverlayRenderer.MeasureElement at 4K) on a guide - the margin or the first
		// third line - not their nominal radius: a gauge's band, a panel's ring and a text's cap height or side bearing
		// reach a little past (or stop short of) the anchor-based box. The small offsets below are those differences.
		float firstThirdY = m + (height - m * 2) / 3;

		float speedCx = width - m - (OverlayElementBounds.SpeedRadius - 2);
		float speedCy = height - m - (OverlayElementBounds.SpeedRadius - 2);
		float rollCy = speedCy - (OverlayElementBounds.SpeedRadius + OverlayElementBounds.TiltRadius + 56);
		// Beside the roll gauge, toward the middle.
		float pitchCx = speedCx - (OverlayElementBounds.TiltRadius * 2 + 40);

		float dateY = m + 34;
		// The stats column keeps its top (Elevation, where it has always been) and closes up below it: the old 220 px step left
		// a gap nearly as tall as the stat itself (about 120 px at 4K), 160 was too tight.
		float elevationY = firstThirdY - 99 - 440;
		float gradientY = elevationY + StatColumnStep;
		float distanceY = gradientY + StatColumnStep;
		// Appended after the always-visible stats column instead of spliced between DateTimeText and
		// Elevation - it's off by default, so it must not shift anything else's default position just
		// to make room for it.
		float utcY = distanceY + 240;
		// Same reasoning as UtcTimeText above - off by default, appended after it instead of shifting it.
		float cameraInfoY = utcY + 240;
		float elapsedY = cameraInfoY + 240;
		float cameraModelY = elapsedY + 110;
		// In the gap between UtcTimeText and CameraInfo - below CameraModelText it covered the map.
		float tripStatY = utcY + 110;

		const float ring = OverlayElementBounds.RingHalfStroke;
		float mapCx = m + (OverlayElementBounds.MapRadius + ring);
		float mapCy = height - m - (OverlayElementBounds.MapRadius + ring);
		float compassCx = mapCx + (OverlayElementBounds.MapRadius + 40 + OverlayElementBounds.CompassRadius);
		float compassCy = height - m - (OverlayElementBounds.CompassRadius + ring);
		// The frame's own bottom-left corner, closer to the edge than the margin, under the map (its text's baseline).
		const float mapCreditInset = 12;
		float mapCreditY = height - mapCreditInset - 6;
		// The credit widget with BackdropCreditId is the one under a track's map-backdrop (OverlayRenderer.BackdropCredit): anchored on the frame's right corner with its lines ending on the
		// anchor (TextAlign Right), so whatever the backdrop's credit says it ends at the corner, as the first one starts at the left one.
		const float mapCreditScale = 0.8f;
		float backdropCreditX = width - mapCreditInset;
		float gMeterCx = width - m - (OverlayElementBounds.GMeterRadius + 3);
		float gMeterCy = m + (OverlayElementBounds.GMeterRadius + 3);
		float sunCx = width - m - (OverlayElementBounds.SunRadius + 2);
		// Below the G-meter's readout, which hangs 62 px under its ring at 4K - level with the ring, it covered the readout.
		float sunCy = m + OverlayElementBounds.GMeterRadius * 2 + OverlayElementBounds.SunRadius + 40 + 62;
		// Centered along the bottom edge, clear of Compass (bottom-left) and SpeedGauge (bottom-right)
		// at their default positions.
		float progressBarCx = width / 2f;
		float progressBarCy = height - m - 16;
		// In the progress bar's place, before it: the bar takes over the bottom center once the watermark has gone. Its anchor is the
		// credit line's baseline; the license note under it takes the place that line had, so the lowest edge stays on the same guide.
		float watermarkY = progressBarCy + WatermarkBelowBar - OverlayElementBounds.WatermarkNoticeGap;
		// Centered above the progress bar, which is as wide.
		float chartX = progressBarCx - OverlayElementBounds.ChartWidth / 2;
		float chartY = progressBarCy - (OverlayElementBounds.ProgressBarHeight / 2 + 60 + OverlayElementBounds.ChartTop + OverlayElementBounds.ChartHeight);

		List<OverlayElement> elements =
		[
			new DateTimeTextElement { X = m, Y = dateY },
			// A stat's label starts a pixel in ("ELEVATION") or out ("DISTANCE") of its anchor.
			new ElevationElement { X = m - 1, Y = elevationY },
			new GradientElement { X = m, Y = gradientY },
			new DistanceElement { X = m + 1, Y = distanceY },
			// The ones below are off by default; each sits in its own slot so enabling it moves nothing.
			new UtcTimeTextElement { X = m, Y = utcY, Visible = false },
			new CameraInfoElement { X = m, Y = cameraInfoY, Visible = false },
			new ElapsedTimeTextElement { X = m, Y = elapsedY, Visible = false },
			new CameraModelTextElement { X = m, Y = cameraModelY, Visible = false },
			// MapWidget takes the bottom-left spot, so this sits one slot over.
			new CompassElement { X = compassCx, Y = compassCy, Visible = false },
			// GMeter takes the top-right spot, so this sits one slot down.
			new SunWidgetElement { X = sunCx, Y = sunCy, Visible = false },
			new SpeedGaugeElement { X = speedCx, Y = speedCy },
			new RollGaugeElement { X = speedCx, Y = rollCy },
			new MapWidgetElement { X = mapCx, Y = mapCy },
			new MapAttributionElement { X = mapCreditInset, Y = mapCreditY, Scale = mapCreditScale },
			new MapAttributionElement { X = backdropCreditX, Y = mapCreditY, Scale = mapCreditScale, TextAlign = TextAlign.Right, Id = BackdropCreditId },
			new GMeterElement { X = gMeterCx, Y = gMeterCy },
			// The opening of the bottom center, one layer: the watermark for the first seconds, fading out, and the progress bar
			// fading in where it was as soon as it's gone (both counted from the route overview card's end when it's on).
			new WatermarkElement
			{
				X = width / 2f, Y = watermarkY, Opacity = 0.85f, DisappearAtSeconds = WatermarkSeconds, OutAnimationType = OverlayAnimationType.Fade
			},
			new TripProgressBarElement
			{
				X = progressBarCx, Y = progressBarCy, AnimationType = OverlayAnimationType.Fade, AppearAtSeconds = WatermarkSeconds,
				ShowFromSpeedKmh = null, LayerId = nameof(OverlayElementType.Watermark)
			},
			// Top right, under the G-meter, its right edge at the margin: the anchor is the panel's center and its width follows the texts' language.
			new GpsAlertElement { X = width - m - OverlayElementBounds.GpsAlertBox(null, null).Right, Y = 426.52588f },
			// The rest are off by default - added after the layout above, so they mustn't move or cover any of it.
			new PitchGaugeElement { X = pitchCx, Y = rollCy, Visible = false },
			// Off by default; turned on it comes in where the watermark's credit has gone, as the progress bar does.
			new ProfileChartElement
			{
				X = chartX, Y = chartY, Visible = false, AnimationType = OverlayAnimationType.Fade, AppearAtSeconds = WatermarkSeconds, LayerId = nameof(OverlayElementType.Watermark)
			},
			new TripStatElement { X = m - 1, Y = tripStatY, Visible = false },
			new TextElement { X = width / 2f, Y = dateY, Visible = false },
			new ImageElement { X = width / 2f, Y = m, Visible = false },
			new AmbientTemperatureElement { X = 1200, Y = 500, Visible = false },
			new ImuTemperatureElement { X = 2200, Y = 500, Visible = false },
			new DeviceDistanceElement { X = 1200, Y = 800, Visible = false },
			new DeviceBatteryElement { X = 2200, Y = 800, Visible = false },
			new AudioLevelElement { X = 1200, Y = 1100, Visible = false },
			new WindProcessingElement { X = 2200, Y = 1100, Visible = false },
			new ImageLumaElement { X = 1200, Y = 1400, Visible = false },
			new HeightElement { X = 1200, Y = 1700, Visible = false },
			new HomeDistanceElement { X = 2900, Y = 800, Visible = false },
			new VerticalSpeedElement { X = 2200, Y = 1400, Visible = false },
			new SatellitesElement { X = 2900, Y = 1100, Visible = false },
			new DroneBatteryElement { X = 2740, Y = 1400, Visible = false },
			new FlightAlertsElement { X = width / 2f, Y = m, Visible = false },
			new SignalElement { X = 2450, Y = 2000, Visible = false },
			new FlightModeElement { X = 2900, Y = 1700, Visible = false },
			new RcSticksElement { X = 2900, Y = 1960, Visible = false },
			new AttitudeIndicatorElement { X = 2448, Y = 1810, Visible = false },
			new Orientation3DElement { X = 2740, Y = 1810, Visible = false },
			new HeartRateElement { X = 1700, Y = 1400, Visible = false },
			new PressureElement { X = 1200, Y = 2000, Visible = false },
			new LightElement { X = 3400, Y = 1100, Visible = false },
			new CellSignalElement { X = 3400, Y = 800, Visible = false },
			new CadenceElement { X = 2900, Y = 500, Visible = false },
			new HumidityElement { X = 1700, Y = 500, Visible = false },
			new ThermometerBatteryElement { X = 1650, Y = 800, Visible = false },
			new ScooterBatteryElement { X = 700, Y = 1400, Visible = false },
			new ScooterSpeedElement { X = 700, Y = 1250, Visible = false },
			new ScooterRangeElement { X = 700, Y = 1100, Visible = false },
			new ScooterTripElement { X = 700, Y = 500, Visible = false },
			new ScooterOdometerElement { X = 700, Y = 950, Visible = false }
		];

		// Each type's built-in instance gets a stable id (its own type name) rather than a random Guid, so a
		// freshly created preset's JSON is deterministic - and a second built-in one its own. Any additional instance of a
		// type the GUI lets someone drag on later gets a real Guid.
		return new OverlayPreset(id, name, [.. elements.Select(e => e with { Id = e.Id.Length > 0 ? e.Id : e.Type.ToString() })]);
	}
}
