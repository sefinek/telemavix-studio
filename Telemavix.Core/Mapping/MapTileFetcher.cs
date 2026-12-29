using System.Net;
using SkiaSharp;
using Telemavix.Core.Localization;
using Telemavix.Core.Logging;
using Telemavix.Core.Updates;

namespace Telemavix.Core.Mapping;

/// <summary>
///     Downloads XYZ map tiles and caches them on disk, so re-rendering the same or an overlapping route doesn't re-fetch
///     what's already there - for as long as the provider's terms allow (MapTerms.CacheMaxAge: a few days where they say
///     nothing or only "temporary", unlimited where they allow it, a custom URL for good unless its host is a known one);
///     a provider whose terms forbid storing its data (MapCache.Forbidden, a zero max age: Esri) is never written or read.
///     Where the terms follow the server's headers (MapTerms.CacheByHeaders) a shorter life from them wins.
///     A tile too old to use is deleted here; the ones nobody asks for again are MapTileCache.Sweep's.
///     Identifies itself with a real User-Agent, as tile servers ask; a custom tile URL (OverlaySettings.CustomMapUrlTemplate)
///     is the user's own responsibility to use within its provider's terms.
/// </summary>
public static class MapTileFetcher
{
	private static readonly HttpClient Http = CreateHttpClient();
	private static readonly MapTileHttpClient Downloads = new(Http,
		onCooldown: (host, cooldown) => AppLogger.Warn(string.Format(CoreStrings.Map_RateLimited, host, Math.Ceiling(cooldown.TotalSeconds))),
		onAccessDenied: (host, status) => AppLogger.Warn(string.Format(CoreStrings.Map_AccessDenied, host, (int)status)));

	private static HttpClient CreateHttpClient()
	{
		var client = new HttpClient(new SocketsHttpHandler { AutomaticDecompression = DecompressionMethods.All }) { Timeout = TimeSpan.FromSeconds(10) };
		client.DefaultRequestHeaders.UserAgent.ParseAdd(AppUpdates.UserAgent);
		return client;
	}

	// A public tile server sometimes rate-limits or times out one of a burst of requests - without a retry that tile
	// stays a hole in the mosaic (plain to see on the route overview). Few, so being offline doesn't take long.
	private const int MaxFetchAttempts = 3;

	/// <summary>Null after MaxFetchAttempts failures (offline, 404, timeout, corrupt image) - callers draw a placeholder instead of failing the render.</summary>
	public static Task<SKBitmap?> FetchAsync(string urlTemplate, int zoom, int x, int y, TimeSpan? cacheMaxAge, CancellationToken ct)
	{
		return FetchAsync(MapTileCache.Root, urlTemplate, zoom, x, y, cacheMaxAge, ct);
	}

	/// <param name="retrieved">Told when the returned tile was fetched from its server (UTC): now, or when the cached copy was written.</param>
	internal static async Task<SKBitmap?> FetchAsync(string cacheRoot, string urlTemplate, int zoom, int x, int y, TimeSpan? cacheMaxAge,
		CancellationToken ct, Action<DateTime>? retrieved = null)
	{
		ct.ThrowIfCancellationRequested();
		if (!WebMercator.TryNormalizeTile(zoom, x, y, out int wrappedX)) return null;
		x = wrappedX;
		bool store = cacheMaxAge != TimeSpan.Zero;
		string serverFolder = Path.Combine(cacheRoot, MapTileCache.ServerId(urlTemplate));
		string cachePath = CachePath(serverFolder, zoom, x, y);
		var cacheFile = new FileInfo(cachePath);
		if (cacheFile.Exists)
		{
			if (store && (cacheMaxAge is not { } maxAge || cacheFile.LastWriteTimeUtc > DateTime.UtcNow - maxAge))
			{
				// Not `using`: the caller owns and disposes the bitmap.
				var cached = SKBitmap.Decode(cachePath);
				if (cached is not null)
				{
					retrieved?.Invoke(cacheFile.LastWriteTimeUtc);
					return cached;
				}
			}
			else
			{
				// Deleted before the new download, which may fail: it may not stay any longer.
				MapTileCache.TryDelete(cacheFile);
			}
		}

		return await WithRetriesAsync(async () =>
		{
			(SKBitmap bitmap, byte[]? bytes, TimeSpan? lifetime) = await DownloadTileAsync(urlTemplate, zoom, x, y, store, ct);
			if (!FollowsHeaders(urlTemplate)) lifetime = null;
			if (lifetime == TimeSpan.Zero) bytes = null;

			if (bytes is not null)
			{
				try
				{
					Directory.CreateDirectory(Path.GetDirectoryName(cachePath)!);
					MapTileCache.NoteServer(serverFolder, urlTemplate);
					await AtomicFile.WriteAllBytesAsync(cachePath, bytes, ct);
					ShortenLife(cachePath, cacheMaxAge, lifetime, DateTime.UtcNow);
				}
				catch (Exception ex) when (ex is not OperationCanceledException)
				{
					// The tile itself is fine - a failed cache write only means it's fetched again next time.
					AppLogger.Warn(ex, string.Format(CoreStrings.Map_CacheTileFailed, $"z={zoom} x={x} y={y}"));
				}
				catch
				{
					bitmap.Dispose();
					throw;
				}
			}

			retrieved?.Invoke(DateTime.UtcNow);
			return bitmap;
		}, zoom, x, y, ct);
	}

	/// <summary>One file through the downloads every map shares, with their cooldowns and refusals.</summary>
	internal static Task<byte[]> DownloadAsync(string url, CancellationToken ct)
	{
		return Downloads.GetBytesAsync(url, ct);
	}

	/// <summary>Null after MaxFetchAttempts failures, or at once for one a second try can't change. The coordinates are for the log.</summary>
	internal static async Task<T?> WithRetriesAsync<T>(Func<Task<T>> fetch, int zoom, int x, int y, CancellationToken ct) where T : class
	{
		for (int attempt = 1; attempt <= MaxFetchAttempts; attempt++)
		{
			try
			{
				return await fetch();
			}
			catch (Exception ex) when (!ct.IsCancellationRequested)
			{
				if (attempt == MaxFetchAttempts || !IsTransient(ex))
				{
					// A refusal is said once for the server (MapTileHttpClient), not for each of its tiles.
					if (!IsAccessDenied(ex)) AppLogger.Warn(ex, string.Format(CoreStrings.Map_FetchTileFailed, $"z={zoom} x={x} y={y}", attempt));
					return null;
				}

				await Task.Delay(TimeSpan.FromMilliseconds(300 * attempt), ct);
			}
		}

		return null;
	}

	private static bool FollowsHeaders(string urlTemplate)
	{
		return Uri.TryCreate(urlTemplate, UriKind.Absolute, out Uri? uri) && MapProviders.TermsForHost(uri.Host) is { CacheByHeaders: true };
	}

	/// <summary>
	///     A tile's age is its file's write time, for reuse here and for MapTileCache.Sweep alike, so a tile the server gives less than
	///     `maxAge` is dated back by the difference.
	/// </summary>
	internal static void ShortenLife(string path, TimeSpan? maxAge, TimeSpan? lifetime, DateTime utcNow)
	{
		if (maxAge is { } limit && lifetime is { } given && given < limit) File.SetLastWriteTimeUtc(path, utcNow - (limit - given));
	}

	// A timeout is a TaskCanceledException too, hence the token check in FetchAsync rather than the exception type. Only what a second try can
	// change: a network error, a server's own trouble, an answer that wasn't an image. A bad URL or a refusal (401/403/404) stays what it is.
	private static bool IsTransient(Exception ex)
	{
		return ex switch
		{
			HttpRequestException { StatusCode: { } status } => status is HttpStatusCode.RequestTimeout or HttpStatusCode.TooManyRequests || (int)status >= 500,
			HttpRequestException or TaskCanceledException or IOException or InvalidDataException => true,
			_ => false
		};
	}

	private static bool IsAccessDenied(Exception ex)
	{
		return ex is HttpRequestException { StatusCode: HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden };
	}

	/// <summary>
	///     The tile and the bytes to cache for it. Decoded before caching - a provider answering 200 with an error page/JSON
	///     instead of an image must count as a failed attempt, not get written to disk as a "tile" forever. A template with
	///     {hz}/{hx}/{hy} serves 512 px tiles a zoom level lower (ArcGIS Static Basemap Tiles): one covers this tile and its
	///     three neighbors, so this one is its quarter, at the same resolution - and the four share one download. The
	///     quarter is encoded for the cache only when it's stored.
	/// </summary>
	private static async Task<(SKBitmap Bitmap, byte[]? Bytes, TimeSpan? Lifetime)> DownloadTileAsync(string urlTemplate, int zoom, int x, int y, bool store,
		CancellationToken ct)
	{
		if (!urlTemplate.Contains("{hz}"))
		{
			string url = urlTemplate.Replace("{z}", zoom.ToString()).Replace("{x}", x.ToString()).Replace("{y}", y.ToString());
			(byte[] bytes, TimeSpan? lifetime) = store ? await Downloads.GetAsync(url, ct) : (await DownloadSharedAsync(url, ct), null);
			SKBitmap bitmap = SKBitmap.Decode(bytes) ?? throw NotAnImage(bytes);
			return (bitmap, store ? bytes : null, lifetime);
		}

		string halfUrl = urlTemplate.Replace("{hz}", (zoom - 1).ToString()).Replace("{hx}", (x >> 1).ToString()).Replace("{hy}", (y >> 1).ToString());
		byte[] whole = await DownloadSharedAsync(halfUrl, ct);
		using SKBitmap big = SKBitmap.Decode(whole) ?? throw NotAnImage(whole);
		int size = big.Width / 2;
		using var subset = new SKBitmap();
		if (!big.ExtractSubset(subset, SKRectI.Create((x & 1) * size, (y & 1) * size, size, size))) throw NotAnImage(whole);
		SKBitmap quarter = subset.Copy() ?? throw NotAnImage(whole);
		if (!store) return (quarter, null, null);

		using var image = SKImage.FromBitmap(quarter);
		using SKData png = image.Encode(SKEncodedImageFormat.Png, 100);
		return (quarter, png.ToArray(), null);
	}

	private static InvalidDataException NotAnImage(byte[] bytes)
	{
		return new InvalidDataException($"Tile response ({bytes.Length} bytes) is not a decodable image.");
	}

	private static readonly SharedTileDownloads SharedDownloads = new(Downloads.GetBytesAsync);

	private static Task<byte[]> DownloadSharedAsync(string url, CancellationToken ct)
	{
		return SharedDownloads.GetAsync(url, ct);
	}

	/// <summary>A server's tiles (MapTileCache.ServerId) mirror the usual {z}/{x}/{y} layout, so the cache stays inspectable on disk.</summary>
	internal static string CachePath(string serverFolder, int zoom, int x, int y)
	{
		return Path.Combine(serverFolder, zoom.ToString(), x.ToString(), $"{y}.png");
	}
}
