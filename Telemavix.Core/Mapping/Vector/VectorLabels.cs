namespace Telemavix.Core.Mapping;

internal enum LabelKind
{
	City,
	Town,
	Village,
	Suburb,
	Water,
	Peak,
	Road
}

/// <param name="X">The anchor in pixels.</param>
/// <param name="Y">The same, downward.</param>
/// <param name="Text">The name.</param>
/// <param name="Kind">What it names.</param>
/// <param name="Angle">Degrees; only a name along a line is turned.</param>
/// <param name="Room">The length in pixels of the straight stretch a name along a line has; zero for a name at a point.</param>
/// <param name="Priority">Lower is placed first.</param>
internal sealed record MapLabel(float X, float Y, string Text, LabelKind Kind, float Angle, float Room, int Priority);

/// <summary>The names whose anchor lies on one map tile.</summary>
internal static class VectorLabels
{
	private const float Size = WebMercator.TileSize;
	private const double MinimumRoom = 36;

	public static IReadOnlyList<MapLabel> From(IReadOnlyDictionary<string, VectorLayer> tile, VectorTileWindow window)
	{
		var labels = new List<MapLabel>();
		int level = window.Level;

		Points("place", f => f.Text("class") switch
		{
			"city" => (LabelKind.City, 0),
			"town" when level >= 7 => (LabelKind.Town, 100),
			"village" when level >= 10 => (LabelKind.Village, 200),
			"suburb" or "quarter" when level >= 11 => (LabelKind.Suburb, 300),
			"neighbourhood" or "hamlet" when level >= 13 => (LabelKind.Suburb, 400),
			_ => null
		});
		Points("water_name", _ => level >= 8 ? (LabelKind.Water, 350) : null);
		Points("mountain_peak", f => level >= (f.Number("ele") >= 500 ? 11 : 13) ? (LabelKind.Peak, 380) : null);
		if (level >= 9) Lines("waterway", _ => (LabelKind.Water, 700));
		if (level >= 12)
		{
			Lines("water_name", _ => (LabelKind.Water, 360));
			Lines("transportation_name", f => f.Text("class") switch
			{
				"motorway" or "trunk" or "primary" => (LabelKind.Road, 500),
				"secondary" or "tertiary" => (LabelKind.Road, 550),
				"minor" or "service" when level >= 14 => (LabelKind.Road, 600),
				"path" or "track" when level >= 14 => (LabelKind.Road, 650),
				_ => null
			});
		}

		return labels;

		void Add(MapLabel label)
		{
			if (label is { X: >= 0 and < Size, Y: >= 0 and < Size }) labels.Add(label);
		}

		void Points(string name, Func<VectorFeature, (LabelKind Kind, int Priority)?> choose)
		{
			if (!tile.TryGetValue(name, out VectorLayer? layer)) return;

			foreach (VectorFeature feature in layer.Features)
			{
				if (feature.Kind != GeometryKind.Point || feature.Parts.Count == 0 || NameOf(feature) is not { Length: > 0 } text || choose(feature) is not { } chosen) continue;

				(float x, float y) = window.Place(feature.Parts[0][0], layer.Extent);
				if (chosen.Kind == LabelKind.Peak && feature.Number("ele") is { } height) text = $"{text} {Math.Round(height)} m";
				Add(new MapLabel(x, y, text, chosen.Kind, 0, 0, chosen.Priority + (int)Math.Min(feature.Number("rank") ?? 50, 90)));
			}
		}

		void Lines(string name, Func<VectorFeature, (LabelKind Kind, int Priority)?> choose)
		{
			if (!tile.TryGetValue(name, out VectorLayer? layer)) return;

			foreach (VectorFeature feature in layer.Features)
			{
				if (feature.Kind != GeometryKind.Line || NameOf(feature) is not { Length: > 0 } text || choose(feature) is not { } chosen) continue;

				foreach (TilePoint[] part in feature.Parts)
				{
					if (part.Length < 2) continue;

					(double x, double y, double angle, double room) = LongestStretch(part, layer.Extent);
					if (room >= MinimumRoom) Add(new MapLabel((float)x, (float)y, text, chosen.Kind, (float)(angle * 180 / Math.PI), (float)room, chosen.Priority));
				}
			}
		}

		(double X, double Y, double Angle, double Room) LongestStretch(TilePoint[] line, int extent)
		{
			(double X, double Y, double Angle, double Room) best = default;
			(double X, double Y) start = window.Place(line[0], extent), previous = start;
			double heading = double.NaN;
			for (int i = 1; i < line.Length; i++)
			{
				(double X, double Y) point = window.Place(line[i], extent);
				double turn = Math.Atan2(point.Y - previous.Y, point.X - previous.X);
				if (double.IsNaN(heading)) heading = turn;
				else if (Math.Abs(Math.IEEERemainder(turn - heading, 2 * Math.PI)) > 0.3)
				{
					start = previous;
					heading = turn;
				}

				double dx = point.X - start.X, dy = point.Y - start.Y, length = Math.Sqrt(dx * dx + dy * dy);
				double x = (start.X + point.X) / 2, y = (start.Y + point.Y) / 2;
				if (length > best.Room && x >= 0 && x < Size && y >= 0 && y < Size)
				{
					double angle = Math.Atan2(dy, dx);
					if (angle > Math.PI / 2) angle -= Math.PI;
					else if (angle < -Math.PI / 2) angle += Math.PI;
					best = (x, y, angle, length);
				}

				previous = point;
			}

			return best;
		}
	}

	/// <summary>The local name, or its Latin form for a script SkiaSharp can't write by itself: it draws letter by letter, without joining or reordering them.</summary>
	internal static string NameOf(VectorFeature feature)
	{
		string name = feature.Text("name");
		return name.Any(c => c is >= '\u0590' and <= '\u109F' or >= '\u1780' and <= '\u18AF') ? feature.Text("name:latin") : name;
	}
}
