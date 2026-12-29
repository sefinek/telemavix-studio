namespace Telemavix.Core.Mapping;

internal readonly record struct VectorTileId(int Zoom, int X, int Y);

/// <summary>The part of a downloaded vector tile that one 256 px map tile shows.</summary>
/// <param name="Data">The tile to download.</param>
/// <param name="Level">The zoom the style is drawn for.</param>
/// <param name="Scale">How many map tiles wide the downloaded tile is.</param>
internal readonly record struct VectorTileWindow(VectorTileId Data, int Level, int Scale, int Column, int Row)
{
	public const int MaxDataZoom = 14;

	/// <summary>Vector styles are made for 512 px tiles, so a 256 px map tile is one level below its own zoom. Past the last level of data the tile is cut into pieces.</summary>
	public static VectorTileWindow For(int zoom, int x, int y)
	{
		int level = Math.Max(0, zoom - 1);
		int dataZoom = Math.Min(level, MaxDataZoom);
		int shift = zoom - dataZoom;
		int scale = 1 << shift;
		return new VectorTileWindow(new VectorTileId(dataZoom, x >> shift, y >> shift), level, scale, x & (scale - 1), y & (scale - 1));
	}

	/// <summary>
	///     Whether the bounds of a line or a ring reach the map tile, so what lies in the other pieces of the downloaded tile isn't drawn for nothing. Asked of
	///     every part and not of a whole feature: the tiles join all roads or buildings of a kind into one feature that spans the tile.
	/// </summary>
	/// <param name="part">The line or the ring, in tile units.</param>
	/// <param name="extent">The extent of the layer it comes from.</param>
	/// <param name="margin">Pixels around the map tile that still count: at least half of the widest line.</param>
	public bool Shows(TilePoint[] part, int extent, float margin)
	{
		float span = (float)extent / Scale, reach = span * margin / WebMercator.TileSize;
		float left = Column * span - reach, top = Row * span - reach, right = (Column + 1) * span + reach, bottom = (Row + 1) * span + reach;
		float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
		foreach ((float x, float y) in part)
		{
			minX = Math.Min(minX, x);
			minY = Math.Min(minY, y);
			maxX = Math.Max(maxX, x);
			maxY = Math.Max(maxY, y);
		}

		return minX <= right && maxX >= left && minY <= bottom && maxY >= top;
	}

	/// <summary>A point of the downloaded tile in the map tile's pixels.</summary>
	public (float X, float Y) Place(TilePoint point, int extent)
	{
		float scale = (float)WebMercator.TileSize * Scale / extent;
		return (point.X * scale - Column * WebMercator.TileSize, point.Y * scale - Row * WebMercator.TileSize);
	}
}
