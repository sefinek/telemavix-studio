using SkiaSharp;

namespace Telemavix.Core.Mapping;

/// <summary>Draws one 256 px map tile out of an OpenMapTiles vector tile, without names: the edge of a tile would cut them (see VectorLabels).</summary>
internal static class VectorRasterizer
{
	internal static readonly IReadOnlySet<string> Layers = new HashSet<string>
	{
		"landcover", "landuse", "park", "water", "waterway", "aeroway", "building", "transportation", "boundary", "place", "water_name", "transportation_name", "mountain_peak"
	};

	public static SKBitmap Draw(IReadOnlyDictionary<string, VectorLayer> tile, VectorTileWindow window, VectorPalette palette)
	{
		var picture = new SKBitmap(WebMercator.TileSize, WebMercator.TileSize);
		using var canvas = new SKCanvas(picture);
		canvas.Clear(palette.Land);
		var painter = new Painter(canvas, window, palette);
		painter.Areas(tile);
		painter.Roads(tile);
		painter.Borders(tile);
		return picture;
	}

	private sealed class Painter(SKCanvas canvas, VectorTileWindow window, VectorPalette palette)
	{
		private const float MaxWiden = 3.5f, RunwayWidth = 9;

		/// <summary>Half of the widest line there is, and a pixel for its soft edge.</summary>
		private const float Margin = RunwayWidth * MaxWiden / 2 + 1;

		private readonly float _widen = (float)Math.Clamp(Math.Pow(1.45, window.Level - 14), Math.Clamp(0.03 * window.Level, 0.18, 0.3), MaxWiden);

		/// <summary>The tiles up to level 8 lack the forests of whole counties. Strong greenery would end there along a border.</summary>
		private readonly float _greenery = Math.Clamp(0.3f + (window.Level - 8) * 0.28f, 0.3f, 1);

		public void Areas(IReadOnlyDictionary<string, VectorLayer> tile)
		{
			Fill(tile, "landuse", f => f.Text("class") switch
			{
				"residential" or "suburb" or "neighbourhood" => palette.Residential,
				"industrial" or "commercial" or "retail" or "railway" or "military" => palette.Industrial,
				"cemetery" => palette.Cemetery,
				"school" or "university" or "college" or "kindergarten" or "hospital" => palette.School,
				"pitch" or "playground" or "stadium" => palette.Grass,
				_ => null
			});
			Fill(tile, "landcover", f => f.Text("class") switch
			{
				"wood" => Greenery(palette.Wood),
				"grass" => Greenery(palette.Grass),
				"sand" => Greenery(palette.Sand),
				"wetland" => Greenery(palette.Wetland),
				"ice" => palette.Ice,
				_ => null
			});
			Fill(tile, "park", _ => Greenery(palette.Grass, 0x90));
			Fill(tile, "water", _ => palette.Water);
			Stroke(tile, "waterway", f => f.Text("class") is "river" or "canal" ? (palette.Water, 2.5f * _widen) : (palette.Water, _widen));
			Stroke(tile, "aeroway", f => (palette.Runway, f.Text("class") == "runway" ? RunwayWidth * _widen : 3 * _widen));
			if (window.Level < 13) return;

			Fill(tile, "building", _ => palette.Building);
			if (window.Level >= 15) Stroke(tile, "building", _ => (palette.BuildingEdge, 0.6f));
		}

		private SKColor Greenery(SKColor color, byte alpha = 0xFF)
		{
			return color.WithAlpha((byte)(alpha * _greenery));
		}

		private readonly record struct Road(VectorFeature Feature, int Extent, SKColor Color, float Width, int Order, int Height, bool Cased, float Dash);

		public void Roads(IReadOnlyDictionary<string, VectorLayer> tile)
		{
			if (!tile.TryGetValue("transportation", out VectorLayer? layer)) return;

			var roads = new List<Road>();
			foreach (VectorFeature feature in layer.Features)
			{
				if (feature.Kind != GeometryKind.Line || Style(feature) is not { } style) continue;

				int height = feature.Text("brunnel") switch { "bridge" => 1, "tunnel" => -1, _ => 0 };
				SKColor color = height < 0 ? style.Color.WithAlpha(0x80) : style.Color;
				roads.Add(new Road(feature, layer.Extent, color, style.Width * _widen, style.Order, height, style.Cased && window.Level >= 12 && height >= 0, style.Dash));
			}

			foreach (IGrouping<int, Road> height in roads.GroupBy(r => r.Height).OrderBy(g => g.Key))
			{
				foreach (Road road in height.Where(r => r.Cased)) Line(road.Feature, road.Extent, palette.Casing, road.Width + 1.6f, 0);
				foreach (Road road in height.OrderBy(r => r.Order)) Line(road.Feature, road.Extent, road.Color, road.Width, road.Dash);
			}
		}

		private (SKColor Color, float Width, int Order, bool Cased, float Dash)? Style(VectorFeature feature)
		{
			int level = window.Level;
			return feature.Text("class") switch
			{
				"motorway" => (palette.Motorway, 5.6f, 29, true, 0),
				"trunk" => (palette.Trunk, 5.3f, 28, true, 0),
				"primary" => (palette.Primary, 5f, 27, true, 0),
				"secondary" => (palette.Secondary, 4.6f, 26, true, 0),
				"tertiary" => (palette.Tertiary, 4.2f, 25, true, 0),
				"minor" when level >= 11 => (palette.Minor, 3.4f, 24, true, 0),
				"service" when level >= 13 => (palette.Service, 2f, 23, true, 0),
				"track" when level >= 12 => (palette.Track, 1.8f, 22, false, 5),
				"path" when level >= 13 => (palette.Path, 1.3f, 21, false, 3),
				"rail" or "transit" when level >= 10 => (palette.Rail, 1.6f, 31, false, 0),
				"ferry" => (palette.Rail, 1f, 1, false, 6),
				_ => null
			};
		}

		public void Borders(IReadOnlyDictionary<string, VectorLayer> tile)
		{
			Stroke(tile, "boundary", f => f.Number("maritime") is 1 ? null : f.Number("admin_level") switch
			{
				<= 2 => (palette.Boundary, window.Level < 4 ? 1f : 1.8f),
				<= 4 when window.Level >= 4 => (palette.Boundary.WithAlpha((byte)(window.Level < 7 ? 0x70 : 0xB0)), 1f),
				_ => null
			});
		}

		private void Fill(IReadOnlyDictionary<string, VectorLayer> tile, string name, Func<VectorFeature, SKColor?> color)
		{
			if (!tile.TryGetValue(name, out VectorLayer? layer)) return;

			using var paint = new SKPaint();
			paint.IsAntialias = true;
			paint.Style = SKPaintStyle.Fill;
			foreach (VectorFeature feature in layer.Features)
			{
				if (feature.Kind != GeometryKind.Polygon || color(feature) is not { } chosen) continue;

				paint.Color = chosen;
				using SKPath path = PathOf(feature, layer.Extent);
				canvas.DrawPath(path, paint);
			}
		}

		private void Stroke(IReadOnlyDictionary<string, VectorLayer> tile, string name, Func<VectorFeature, (SKColor Color, float Width)?> style)
		{
			if (!tile.TryGetValue(name, out VectorLayer? layer)) return;

			foreach (VectorFeature feature in layer.Features)
			{
				if (feature.Kind != GeometryKind.Point && style(feature) is { } chosen) Line(feature, layer.Extent, chosen.Color, chosen.Width, 0);
			}
		}

		private void Line(VectorFeature feature, int extent, SKColor color, float width, float dash)
		{
			using SKPathEffect? effect = dash > 0 ? SKPathEffect.CreateDash([dash, dash * 0.6f], 0) : null;
			using var paint = new SKPaint();
			paint.IsAntialias = true;
			paint.Style = SKPaintStyle.Stroke;
			paint.Color = color;
			paint.StrokeWidth = width;
			paint.PathEffect = effect;
			paint.StrokeCap = dash > 0 ? SKStrokeCap.Butt : SKStrokeCap.Round;
			paint.StrokeJoin = SKStrokeJoin.Round;
			using SKPath path = PathOf(feature, extent);
			canvas.DrawPath(path, paint);
		}

		private SKPath PathOf(VectorFeature feature, int extent)
		{
			using var path = new SKPathBuilder();
			path.FillType = SKPathFillType.EvenOdd;
			foreach (TilePoint[] part in feature.Parts)
			{
				if (!window.Shows(part, extent, Margin)) continue;

				(float x, float y) = window.Place(part[0], extent);
				path.MoveTo(x, y);
				for (int i = 1; i < part.Length; i++)
				{
					(x, y) = window.Place(part[i], extent);
					path.LineTo(x, y);
				}
			}

			return path.Detach();
		}
	}
}
