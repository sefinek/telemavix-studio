using System.Collections.Concurrent;
using System.Text.Json;
using SkiaSharp;
using Telemavix.Core.Localization;
using Telemavix.Core.Logging;

namespace Telemavix.Core.Mapping;

/// <summary>
///     The tiles of one map of OpenFreeMap, which serves vector data that is drawn here (VectorRasterizer). Its two styles share the data, so they are told
///     apart by the fragment of their URL template and share one cache folder. A downloaded tile covers four map tiles or more: ask for them in the order
///     Ordered gives, which keeps only the few being drawn in memory. The terms allow 3000 tiles and 50 MB in one download, with 4 requests at once.
/// </summary>
internal sealed class OpenFreeMap(string cacheRoot, VectorPalette palette, TimeSpan? cacheMaxAge)
{
	internal const string TileTemplate = "https://tiles.openfreemap.org/planet/{z}/{x}/{y}.pbf";
	internal const string LightTemplate = TileTemplate + "#light";
	internal const string DarkTemplate = TileTemplate + "#dark";

	private const string TileJsonUrl = "https://tiles.openfreemap.org/planet";
	private const int MaxRequests = 4;
	private const int KeptTiles = 2 * MaxRequests;

	/// <summary>How many map tiles to ask for at once: four wait for the same download, so fewer would leave requests unused.</summary>
	internal const int ParallelTiles = 4 * MaxRequests;

	private static readonly TimeSpan AddressLifetime = TimeSpan.FromHours(12);
	private static readonly SemaphoreSlim Requests = new(MaxRequests, MaxRequests);
	private static readonly SemaphoreSlim AddressGate = new(1, 1);
	private static (string Template, DateTime ReadAt)? _address;

	private readonly Lock _gate = new();
	private readonly Dictionary<VectorTileId, Task<IReadOnlyDictionary<string, VectorLayer>?>> _tiles = [];
	private readonly Queue<VectorTileId> _order = new();
	private readonly ConcurrentQueue<(int TileX, int TileY, MapLabel Label)> _labels = new();

	/// <summary>Null for any other map.</summary>
	public static OpenFreeMap? For(string urlTemplate, string cacheRoot, TimeSpan? cacheMaxAge)
	{
		return urlTemplate switch
		{
			LightTemplate => new OpenFreeMap(cacheRoot, VectorPalette.Light, cacheMaxAge),
			DarkTemplate => new OpenFreeMap(cacheRoot, VectorPalette.Dark, cacheMaxAge),
			_ => null
		};
	}

	public static List<(int X, int Y)> Ordered(IEnumerable<(int X, int Y)> tiles, int zoom)
	{
		return [.. tiles.GroupBy(t => VectorTileWindow.For(zoom, t.X, t.Y).Data).SelectMany(g => g)];
	}

	/// <summary>The map tile without its names, which wait for DrawLabels. Null when its data can't be had.</summary>
	public async Task<SKBitmap?> DrawAsync(int zoom, int x, int y, CancellationToken ct)
	{
		if (!WebMercator.TryNormalizeTile(zoom, x, y, out int wrappedX)) return null;

		var window = VectorTileWindow.For(zoom, wrappedX, y);
		if (await TileAsync(window.Data, ct) is not { } tile) return null;

		foreach (MapLabel label in VectorLabels.From(tile, window)) _labels.Enqueue((x, y, label));
		return VectorRasterizer.Draw(tile, window, palette);
	}

	/// <summary>Writes the names of every tile drawn so far on their picture, whose top left corner is the corner of the given tile.</summary>
	public void DrawLabels(SKCanvas canvas, int minTileX, int minTileY)
	{
		LabelPainter.Draw(canvas, _labels.Select(l => l.Label with
		{
			X = l.Label.X + (l.TileX - minTileX) * WebMercator.TileSize, Y = l.Label.Y + (l.TileY - minTileY) * WebMercator.TileSize
		}), palette);
	}

	private Task<IReadOnlyDictionary<string, VectorLayer>?> TileAsync(VectorTileId id, CancellationToken ct)
	{
		lock (_gate)
		{
			if (_tiles.TryGetValue(id, out Task<IReadOnlyDictionary<string, VectorLayer>?>? known)) return known;

			if (_order.Count >= KeptTiles) _tiles.Remove(_order.Dequeue());
			_order.Enqueue(id);
			return _tiles[id] = Task.Run(() => ReadAsync(id, ct), ct);
		}
	}

	private async Task<IReadOnlyDictionary<string, VectorLayer>?> ReadAsync(VectorTileId id, CancellationToken ct)
	{
		string folder = Path.Combine(cacheRoot, MapTileCache.ServerId(TileTemplate));
		var file = new FileInfo(Path.ChangeExtension(MapTileFetcher.CachePath(folder, id.Zoom, id.X, id.Y), ".pbf"));
		if (file.Exists)
		{
			if (cacheMaxAge is not { } maxAge || file.LastWriteTimeUtc > DateTime.UtcNow - maxAge)
			{
				try
				{
					return MvtReader.Read(await File.ReadAllBytesAsync(file.FullName, ct), VectorRasterizer.Layers);
				}
				catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
				{
					AppLogger.Info($"Map tile {file.FullName} can't be read from the cache, downloading it again: {ex.Message}");
				}
			}
			else MapTileCache.TryDelete(file);
		}

		return await MapTileFetcher.WithRetriesAsync(async () =>
		{
			await Requests.WaitAsync(ct);
			byte[] bytes;
			try
			{
				string url = (await AddressAsync(ct)).Replace("{z}", id.Zoom.ToString()).Replace("{x}", id.X.ToString()).Replace("{y}", id.Y.ToString());
				bytes = await MapTileFetcher.DownloadAsync(url, ct);
			}
			finally
			{
				Requests.Release();
			}

			IReadOnlyDictionary<string, VectorLayer> tile = MvtReader.Read(bytes, VectorRasterizer.Layers);
			if (cacheMaxAge != TimeSpan.Zero) await StoreAsync(folder, file.FullName, bytes, id, ct);
			return tile;
		}, id.Zoom, id.X, id.Y, ct);
	}

	private static async Task StoreAsync(string folder, string path, byte[] bytes, VectorTileId id, CancellationToken ct)
	{
		try
		{
			Directory.CreateDirectory(Path.GetDirectoryName(path)!);
			MapTileCache.NoteServer(folder, TileTemplate);
			await AtomicFile.WriteAllBytesAsync(path, bytes, ct);
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
		{
			AppLogger.Warn(ex, string.Format(CoreStrings.Map_CacheTileFailed, $"z={id.Zoom} x={id.X} y={id.Y}"));
		}
	}

	/// <summary>The template of the current tiles: the address changes with every release of the data, and an old one stops working after a while.</summary>
	private static async Task<string> AddressAsync(CancellationToken ct)
	{
		await AddressGate.WaitAsync(ct);
		try
		{
			if (_address is { } known && DateTime.UtcNow - known.ReadAt < AddressLifetime) return known.Template;

			string template = AddressFrom(await MapTileFetcher.DownloadAsync(TileJsonUrl, ct));
			_address = (template, DateTime.UtcNow);
			return template;
		}
		finally
		{
			AddressGate.Release();
		}
	}

	/// <exception cref="InvalidDataException">The answer names no tiles on OpenFreeMap's own server.</exception>
	internal static string AddressFrom(byte[] tileJson)
	{
		try
		{
			using var document = JsonDocument.Parse(tileJson);
			if (document.RootElement.TryGetProperty("tiles", out JsonElement tiles) && tiles.EnumerateArray().FirstOrDefault() is { ValueKind: JsonValueKind.String } first &&
			    first.GetString() is { } template && template.StartsWith("https://tiles.openfreemap.org/", StringComparison.Ordinal) &&
			    template.Contains("{z}") && template.Contains("{x}") && template.Contains("{y}"))
				return template;
		}
		catch (Exception ex) when (ex is JsonException or InvalidOperationException)
		{
			throw new InvalidDataException("OpenFreeMap's tile description can't be read.", ex);
		}

		throw new InvalidDataException("OpenFreeMap's tile description names no tiles.");
	}
}
