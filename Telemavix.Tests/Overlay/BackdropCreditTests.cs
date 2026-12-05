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

	[TestMethod]
	public void WithOneCreditWidgetTheBackdropIsCreditedAtTheBottomRight()
	{
		byte[] bgra = Draw(new MapAttributionElement { X = 12, Y = 2100, Scale = 0.8f, Id = "first" });

		Assert.IsTrue(HasInk(bgra, 700, 650, Width, Height));
	}
}
