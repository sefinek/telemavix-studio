namespace Telemavix.Core.Mapping;

internal enum GeometryKind
{
	Unknown,
	Point,
	Line,
	Polygon
}

internal readonly record struct TilePoint(float X, float Y);

/// <param name="Parts">Points, lines or rings in tile units, 0 to the layer's extent (a little beyond it in the tile's buffer).</param>
internal sealed record VectorFeature(GeometryKind Kind, IReadOnlyList<TilePoint[]> Parts, IReadOnlyDictionary<string, object> Tags)
{
	public string Text(string key)
	{
		return Tags.TryGetValue(key, out object? value) ? value as string ?? "" : "";
	}

	public double? Number(string key)
	{
		return Tags.TryGetValue(key, out object? value) && value is double number ? number : null;
	}
}

internal sealed record VectorLayer(string Name, int Extent, IReadOnlyList<VectorFeature> Features);
