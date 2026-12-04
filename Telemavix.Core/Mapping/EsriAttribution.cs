using System.Text;
using System.Text.Json;
using Telemavix.Core.Localization;
using Telemavix.Core.Logging;
using Telemavix.Core.Updates;

namespace Telemavix.Core.Mapping;

/// <summary>What a map's own tiles add to its provider's credit: who Esri's imagery of that area comes from, and when GUGiK's was retrieved.</summary>
public sealed record MapDataCredit(IReadOnlyList<string>? ImagerySources = null, DateOnly? Retrieved = null)
{
	/// <summary>Both maps' sources and the earlier date, for a picture drawn from two mosaics. Null when neither adds anything.</summary>
	public static MapDataCredit? Merge(MapDataCredit? first, MapDataCredit? second)
	{
		if (first is null || second is null) return first ?? second;

		string[] sources = [.. (first.ImagerySources ?? []).Concat(second.ImagerySources ?? []).Distinct()];
		DateOnly? retrieved = first.Retrieved is { } a && second.Retrieved is { } b ? a < b ? a : b : first.Retrieved ?? second.Retrieved;
		return new MapDataCredit(sources.Length == 0 ? null : sources, retrieved);
	}
}

/// <summary>
///     The data sources of Esri's World Imagery by area and zoom, from the list Esri's own libraries credit it with (Esri Leaflet:
///     contributors, each with coverage areas as [south, west, north, east] and a zoom range). Asked once per run and kept in memory
///     only. Without it a map keeps the credit built into its provider.
/// </summary>
public static class EsriAttribution
{
	private const string ListUrl = "https://static.arcgis.com/attribution/World_Imagery";
	private static readonly TimeSpan RetryAfterFailure = TimeSpan.FromMinutes(1);

	private static readonly HttpClient Http = CreateHttpClient();
	private static readonly SemaphoreSlim Gate = new(1, 1);
	private static IReadOnlyList<Contributor>? _contributors;
	private static DateTime _failedAt;

	internal sealed record Area(GeoBounds Bounds, int ZoomMin, int ZoomMax, int Score);

	internal sealed record Contributor(string Name, IReadOnlyList<Area> Areas);

	private static HttpClient CreateHttpClient()
	{
		var client = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
		client.DefaultRequestHeaders.UserAgent.ParseAdd($"TelemavixStudio/{AppUpdates.CurrentVersion} (+{AppUpdates.RepositoryUrl})");
		return client;
	}

	/// <summary>Whether tiles of this URL template are the keyed World Imagery.</summary>
	internal static bool Covers(string urlTemplate)
	{
		return Uri.TryCreate(urlTemplate, UriKind.Absolute, out Uri? uri) &&
		       uri.Host == "ibasemaps-api.arcgis.com" &&
		       uri.AbsolutePath.Contains("/World_Imagery/MapServer/", StringComparison.Ordinal);
	}

	/// <summary>The sources of the imagery shown in `area` at `zoom`, or null when the list can't be had.</summary>
	internal static async Task<IReadOnlyList<string>?> SourcesAsync(GeoBounds area, int zoom, CancellationToken ct)
	{
		if (_contributors is null)
		{
			await Gate.WaitAsync(ct);
			try
			{
				if (_contributors is null && DateTime.UtcNow - _failedAt >= RetryAfterFailure)
				{
					try
					{
						_contributors = Parse(await Http.GetByteArrayAsync(ListUrl, ct));
					}
					catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException
						                           or InvalidOperationException && !ct.IsCancellationRequested)
					{
						_failedAt = DateTime.UtcNow;
						AppLogger.Warn(ex, CoreStrings.Map_AttributionFailed);
					}
				}
			}
			finally
			{
				Gate.Release();
			}
		}

		return _contributors is { } known ? SourcesIn(known, area, zoom) : null;
	}

	internal static IReadOnlyList<Contributor> Parse(byte[] json)
	{
		using JsonDocument document = JsonDocument.Parse(json);
		return
		[
			.. document.RootElement.GetProperty("contributors").EnumerateArray().Select(contributor => new Contributor(
				contributor.GetProperty("attribution").GetString() ?? "",
				[
					.. contributor.GetProperty("coverageAreas").EnumerateArray().Select(area =>
					{
						double[] box = [.. area.GetProperty("bbox").EnumerateArray().Select(v => v.GetDouble())];
						return new Area(new GeoBounds(box[0], box[2], box[1], box[3]), area.GetProperty("zoomMin").GetInt32(),
							area.GetProperty("zoomMax").GetInt32(), area.GetProperty("score").GetInt32());
					})
				]))
		];
	}

	/// <summary>Every contributor with an area at this zoom that reaches into `area`, the highest score first.</summary>
	internal static IReadOnlyList<string> SourcesIn(IReadOnlyList<Contributor> contributors, GeoBounds area, int zoom)
	{
		bool Reaches(Area a)
		{
			return zoom >= a.ZoomMin && zoom <= a.ZoomMax && a.Bounds.MinLat <= area.MaxLat && a.Bounds.MaxLat >= area.MinLat &&
			       a.Bounds.MinLon <= area.MaxLon && a.Bounds.MaxLon >= area.MinLon;
		}

		return
		[
			.. contributors.Select(c => (c.Name, Score: c.Areas.Where(Reaches).Select(a => (int?)a.Score).Max()))
				.Where(c => c.Score is not null && c.Name.Length > 0)
				.OrderByDescending(c => c.Score)
				.Select(c => c.Name)
				.Distinct()
		];
	}

	/// <summary>The credit of Esri's imagery from its sources, broken into lines the renderer can draw as they are.</summary>
	internal static string Compose(IReadOnlyList<string> sources, bool keyed, bool labels, int lineLength = 85)
	{
		List<string> names = ["Esri", .. sources];
		// The label layers' own sources: their metadata needs a request of its own, so these stay the built-in ones.
		if (labels) names.AddRange(["TomTom", "Garmin", "FAO", "NOAA", "USGS", "© OpenStreetMap contributors"]);
		names.Add("and the GIS User Community");
		string text = (keyed ? "Powered by Esri | " : "Source: ") + string.Join(", ", names.Distinct());

		var lines = new StringBuilder();
		int used = 0;
		foreach (string word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
		{
			if (used > 0 && used + 1 + word.Length > lineLength)
			{
				lines.Append('\n');
				used = 0;
			}
			else if (used > 0)
			{
				lines.Append(' ');
				used++;
			}

			lines.Append(word);
			used += word.Length;
		}

		return lines.ToString();
	}
}
