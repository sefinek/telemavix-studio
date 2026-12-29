using SkiaSharp;
using Telemavix.Core.Mapping;
using Telemavix.Core.Overlay;
using Telemavix.Core.Telemetry;

namespace Telemavix.Tests.Overlay;

[TestClass]
public sealed class BackdropCreditTests
{
	private const int Width = 1280, Height = 720;

	private static bool HasInk(byte[] bgra, int left, int top, int right, int bottom)
	{
		for (int y = top; y < bottom; y++)
		{
			for (int x = left; x < right; x++)
			{
				if (bgra[(y * Width + x) * 4 + 3] != 0) return true;
			}
		}

		return false;
	}

	private static byte[] Draw(params OverlayElement[] layout)
	{
		List<DerivedFrame> frames = TelemetryProcessor.Process([new TelemetryFrame(0, 0, 50, 20, 100, null, 0, 0, 1)], null);
		using var renderer = new OverlayRenderer(Width, Height, 0, layout, frames, showWatermark: false)
		{
			Backdrop = new BackdropMap(MapProviders.EsriImageryId, true)
		};
		byte[] bgra = new byte[Width * Height * 4];
		renderer.RenderInto(frames[0], bgra);
		return bgra;
	}

	[TestMethod]
	public void TheBackdropCreditWidgetCreditsTheBackdropWhereItIsPlaced()
	{
		byte[] bgra = Draw(new MapAttributionElement { X = 12, Y = 2100, Scale = 0.8f, Id = "first" },
			new MapAttributionElement { X = 1500, Y = 1000, Scale = 0.8f, Id = OverlayPreset.BackdropCreditId });

		Assert.IsTrue(HasInk(bgra, 450, 300, 750, 360), "the backdrop's credit is where the second widget is");
		Assert.IsFalse(HasInk(bgra, 700, 650, Width, Height), "and not at the corner");
	}

	[TestMethod]
	public void TheBackdropCreditWidgetIsMeasuredWithTheBackdropsOwnCredit()
	{
		List<DerivedFrame> frames = TelemetryProcessor.Process([new TelemetryFrame(0, 0, 50, 20, 100, null, 0, 0, 1)], null);
		MapAttributionElement widget = new() { X = 12, Y = 2100, Id = OverlayPreset.BackdropCreditId };

		SKRect Measure(BackdropMap? backdrop)
		{
			using var renderer = new OverlayRenderer(Width, Height, 0, [widget], frames, showWatermark: false) { Backdrop = backdrop };
			return renderer.MeasureElement(widget, frames[0])!.Value;
		}

		SKRect withBackdrop = Measure(new BackdropMap(MapProviders.EsriImageryId, true)), without = Measure(null);

		Assert.IsGreaterThan(without.Width, withBackdrop.Width, "the backdrop's credit is not the sample's");
	}

	/// <summary>The preset's credit of the backdrop ends on the right corner whatever it says, as the first credit starts on the left one.</summary>
	[TestMethod]
	[DataRow(true)]
	[DataRow(false)]
	public void TheBackdropCreditOfThePresetEndsOnTheRightCornerWhateverItSays(bool labels)
	{
		List<DerivedFrame> frames = TelemetryProcessor.Process([new TelemetryFrame(0, 0, 50, 20, 100, null, 0, 0, 1)], null);
		OverlayElement credit = OverlayPreset.CreateDefault("x", "x").Elements.Single(e => e.Id == OverlayPreset.BackdropCreditId);
		using var renderer = new OverlayRenderer(Width, Height, 0, [credit with { ShadowEnabled = false }], frames, showWatermark: false)
		{
			Backdrop = new BackdropMap(MapProviders.EsriImageryId, labels)
		};
		byte[] bgra = new byte[Width * Height * 4];
		renderer.RenderInto(frames[0], bgra);

		int right = -1;
		for (int x = Width - 1; x >= 0 && right < 0; x--)
		for (int y = 0; y < Height; y++)
		{
			if (bgra[(y * Width + x) * 4 + 3] != 0)
			{
				right = x;
				break;
			}
		}

		float inset = 12f * Width / OverlayElementBounds.ReferenceWidth;
		Assert.AreEqual(Width - inset, right, 3, "the credit's last letter is at the margin of the corner");
	}

	/// <summary>GUGiK's credit may be brief, so a hidden credit widget draws nothing - and must not count as having credited the backdrop.</summary>
	[TestMethod]
	public void AHiddenCreditWidgetDoesNotStandInForTheBackdropsCredit()
	{
		List<DerivedFrame> frames = TelemetryProcessor.Process([new TelemetryFrame(0, 0, 50, 20, 100, null, 0, 0, 1)], null);
		OverlayElement[] layout =
		[
			new MapWidgetElement { X = 100, Y = 100, MapProviderId = MapProviders.GugikId },
			new MapAttributionElement { X = 12, Y = 2100, Id = "first", Visible = false }
		];
		using var renderer = new OverlayRenderer(Width, Height, 0, layout, frames, showWatermark: false)
		{
			Backdrop = new BackdropMap(MapProviders.GugikId, false)
		};
		byte[] bgra = new byte[Width * Height * 4];
		renderer.RenderInto(frames[0], bgra);

		Assert.IsTrue(HasInk(bgra, 900, 660, Width, Height));
	}

	/// <summary>The logo's orange (#FFAA01) is drawn nowhere else here: the credit's own text is white.</summary>
	[TestMethod]
	[DataRow(MapProviders.MapTilerSatelliteId, true)]
	[DataRow(MapProviders.GugikId, false)]
	public void MapTilersCreditCarriesItsLogo(string providerId, bool logo)
	{
		List<DerivedFrame> frames = TelemetryProcessor.Process([new TelemetryFrame(0, 0, 50, 20, 100, null, 0, 0, 1)], null);
		OverlayElement[] layout = [new MapAttributionElement { X = 12, Y = 2100, Scale = 2, Id = OverlayPreset.BackdropCreditId }];
		using var renderer = new OverlayRenderer(Width, Height, 0, layout, frames, showWatermark: false)
		{
			Backdrop = new BackdropMap(providerId, false)
		};
		byte[] bgra = new byte[Width * Height * 4];
		renderer.RenderInto(frames[0], bgra);

		bool orange = false;
		for (int i = 0; i < bgra.Length && !orange; i += 4)
			orange = bgra[i + 3] == 255 && bgra[i + 2] > 240 && bgra[i + 1] is > 155 and < 185 && bgra[i] < 30;

		Assert.AreEqual(logo, orange);
	}

	/// <summary>The logo is the map's, not the text's: in the bottom right corner of the widget's square, outside its disc, and in the frame with a map at its edge.</summary>
	[TestMethod]
	[DataRow(1000f, 1000f, 1f)]
	[DataRow(3800f, 2100f, 1f)]
	[DataRow(1000f, 1000f, 2f)]
	public void AMapWidgetCarriesMapTilersLogoInItsOwnCorner(float x, float y, float scale)
	{
		List<DerivedFrame> frames = TelemetryProcessor.Process([new TelemetryFrame(0, 0, 50, 20, 100, null, 0, 0, 1)], null);
		OverlayElement[] layout =
		[
			new MapAttributionElement { X = 12, Y = 2100 },
			new MapWidgetElement { X = x, Y = y, Scale = scale, Opacity = 0.2f, MapProviderId = MapProviders.MapTilerSatelliteId }
		];
		using var renderer = new OverlayRenderer(Width, Height, 0, layout, frames, showWatermark: false);
		byte[] bgra = new byte[Width * Height * 4];
		renderer.RenderInto(frames[0], bgra);

		List<(int X, int Y)> orange = [];
		for (int i = 0; i < bgra.Length; i += 4)
			if (bgra[i + 3] == 255 && bgra[i + 2] > 240 && bgra[i + 1] is > 155 and < 185 && bgra[i] < 30) orange.Add((i / 4 % Width, i / 4 / Width));

		float pixels = OverlayElementBounds.GetScale(Width, Height), radius = OverlayElementBounds.MapRadius * scale * pixels;
		float right = Math.Min(Width, x * pixels + radius), bottom = Math.Min(Height, y * pixels + radius);
		Assert.IsNotEmpty(orange);
		Assert.IsTrue(orange.All(p => p.X < right && p.X > right - radius / 2 && p.Y < bottom && p.Y > bottom - radius / 4));
		if (right < Width) Assert.IsTrue(orange.All(p => Math.Sqrt(Math.Pow(p.X - x * pixels, 2) + Math.Pow(p.Y - y * pixels, 2)) > radius), "outside the disc");
	}

	[TestMethod]
	[DataRow(MapProviders.OpenTopoMapId, 0.05f, 255)]
	[DataRow(MapProviders.EsriImageryId, null, 216)]
	[DataRow(MapProviders.EsriImageryId, 0.55f, 140)]
	[DataRow(MapProviders.EsriImageryId, 0.05f, 76)]
	[DataRow(MapProviders.EsriImageryId, 0f, 76)]
	public void ARequiredCreditUsesTheProvidersMinimumOpacity(string providerId, float? opacity, int expectedAlpha)
	{
		List<DerivedFrame> frames = TelemetryProcessor.Process([new TelemetryFrame(0, 0, 50, 20, 100, null, 0, 0, 1)], null);
		var credit = new MapAttributionElement
		{
			X = 12, Y = 2100, Scale = 2, Visible = false, ShadowEnabled = false,
			TextColor = "#FFFFFF", OutlineColor = "#00000000"
		};
		credit = credit with { Opacity = opacity ?? credit.Opacity };

		foreach (bool backdrop in new[] { false, true })
		{
			OverlayElement[] layout = backdrop
				? [credit with { Id = OverlayPreset.BackdropCreditId }]
				: [new MapWidgetElement { X = 1920, Y = 620, MapProviderId = providerId }, credit];
			using var renderer = new OverlayRenderer(Width, Height, 0, layout, frames, showWatermark: false)
			{
				Backdrop = backdrop ? new BackdropMap(providerId, false) : null
			};
			byte[] bgra = new byte[Width * Height * 4];
			renderer.RenderInto(frames[0], bgra);

			int maxAlpha = bgra.Skip(Width * 600 * 4).Where((_, i) => i % 4 == 3).Max();
			Assert.AreEqual(expectedAlpha, maxAlpha, backdrop ? "backdrop credit" : "map widget credit");
		}
	}

	/// <summary>However far out of the frame, however big and however see-through a layout makes the credit, all of it is drawn - as if it had been placed at the edge.</summary>
	[TestMethod]
	[DataRow(false, MapProviders.EsriImageryId, -5000f, 9000f, 1f)]
	[DataRow(false, MapProviders.MapTilerSatelliteId, 3830f, 5f, 1f)]
	[DataRow(true, MapProviders.EsriImageryId, 3840f, 2160f, 1f)]
	[DataRow(true, MapProviders.MapTilerSatelliteId, 10f, -300f, 2f)]
	[DataRow(true, MapProviders.EsriImageryId, 1900f, 1000f, 40f)]
	public void ACreditPlacedOutOfTheFrameIsDrawnInsideIt(bool right, string providerId, float x, float y, float scale)
	{
		var credit = new MapAttributionElement
		{
			X = x, Y = y, Scale = scale, ShadowEnabled = false, TextColor = "#00FFFFFF", OutlineColor = "#00000000",
			TextAlign = right ? TextAlign.Right : TextAlign.Left, Id = OverlayPreset.BackdropCreditId
		};

		(int Width, int Height) placed = InkSize(credit), centered = InkSize(credit with { X = right ? 3000 : 900, Y = 1000, Scale = Math.Min(scale, 2f) });

		Assert.IsGreaterThan(0, centered.Width);
		if (scale <= 2f)
		{
			Assert.AreEqual(centered.Width, placed.Width, 2);
			Assert.AreEqual(centered.Height, placed.Height, 2);
		}
		else
		{
			Assert.AreEqual((double)centered.Width / centered.Height, (double)placed.Width / placed.Height, 1.5, "only smaller, none of it cut off");
		}

		(int Width, int Height) InkSize(OverlayElement element)
		{
			List<DerivedFrame> frames = TelemetryProcessor.Process([new TelemetryFrame(0, 0, 50, 20, 100, null, 0, 0, 1)], null);
			using var renderer = new OverlayRenderer(Width, Height, 0, [element], frames, showWatermark: false) { Backdrop = new BackdropMap(providerId, false) };
			byte[] bgra = new byte[Width * Height * 4];
			renderer.RenderInto(frames[0], bgra);

			int left = Width, top = Height, end = -1, bottom = -1;
			for (int row = 0; row < Height; row++)
			for (int column = 0; column < Width; column++)
			{
				if (bgra[(row * Width + column) * 4 + 3] == 0) continue;
				left = Math.Min(left, column);
				end = Math.Max(end, column);
				top = Math.Min(top, row);
				bottom = row;
			}

			return (end - left + 1, bottom - top + 1);
		}
	}

	/// <summary>A widget over the credit in the layout's order would hide it, so the credit is drawn after all of them.</summary>
	[TestMethod]
	[DataRow(true)]
	[DataRow(false)]
	public void NoWidgetCoversACredit(bool shadow)
	{
		var map = new MapWidgetElement { X = 1920, Y = 1080, Scale = 2, MapProviderId = MapProviders.MapTilerSatelliteId, ShadowEnabled = shadow };
		var credit = new MapAttributionElement { X = 1700, Y = 1080, Scale = 2, ShadowEnabled = shadow };

		CollectionAssert.AreEqual(Render(map, credit), Render(credit, map));

		static byte[] Render(params OverlayElement[] layout)
		{
			List<DerivedFrame> frames = TelemetryProcessor.Process([new TelemetryFrame(0, 0, 50, 20, 100, null, 0, 0, 1)], null);
			using var renderer = new OverlayRenderer(Width, Height, 0, layout, frames, showWatermark: false);
			byte[] bgra = new byte[Width * Height * 4];
			renderer.RenderInto(frames[0], bgra);
			return bgra;
		}
	}

	[TestMethod]
	public void WithOneCreditWidgetTheBackdropIsCreditedAtTheBottomRight()
	{
		byte[] bgra = Draw(new MapAttributionElement { X = 12, Y = 2100, Scale = 0.8f, Id = "first" });

		Assert.IsTrue(HasInk(bgra, 700, 650, Width, Height));
	}
}
