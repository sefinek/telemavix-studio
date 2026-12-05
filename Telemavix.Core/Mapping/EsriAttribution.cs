using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using Telemavix.Core.Updates;

namespace Telemavix.Core.Mapping;

/// <summary>
///     What a map's own tiles add to its provider's credit: who Esri's imagery of that area comes from, what Esri's street and label
///     services name as their sources, and when GUGiK's imagery was retrieved.
/// </summary>
public sealed record MapDataCredit(IReadOnlyList<string>? ImagerySources = null, DateOnly? Retrieved = null,
	IReadOnlyList<string>? StreetSources = null, IReadOnlyList<string>? LabelSources = null)
{
	/// <summary>Both maps' sources and the earlier date, for a picture drawn from two mosaics. Null when neither adds anything.</summary>
	public static MapDataCredit? Merge(MapDataCredit? first, MapDataCredit? second)
	{
		if (first is null || second is null) return first ?? second;

		static IReadOnlyList<string>? Both(IReadOnlyList<string>? a, IReadOnlyList<string>? b)
		{
			string[] all = [.. (a ?? []).Concat(b ?? []).Distinct()];
			return all.Length == 0 ? null : all;
		}

		DateOnly? retrieved = first.Retrieved is { } a && second.Retrieved is { } b ? a < b ? a : b : first.Retrieved ?? second.Retrieved;
		return new MapDataCredit(Both(first.ImagerySources, second.ImagerySources), retrieved,
			Both(first.StreetSources, second.StreetSources), Both(first.LabelSources, second.LabelSources));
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

	private static readonly HttpClient Http = CreateHttpClient();
	private static readonly FetchedOnce<IReadOnlyList<Contributor>> Contributors = new();
	private static readonly ConcurrentDictionary<string, FetchedOnce<IReadOnlyList<string>>> ServiceSources = new();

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
		IReadOnlyList<Contributor>? known = await Contributors.GetAsync(async token => Parse(await Http.GetByteArrayAsync(ListUrl, token)), ct);
		return known is null ? null : SourcesIn(known, area, zoom);
	}

	/// <summary>The address describing the style behind a Static Basemap Tiles template, which names the data sources; null for any other template.</summary>
	internal static string? ServiceUrl(string urlTemplate)
	{
		const string tiles = "/static/tile/";
		int at = urlTemplate.IndexOf(tiles, StringComparison.Ordinal);
		if (at < 0 || !urlTemplate.StartsWith("https://static-map-tiles-api.arcgis.com/", StringComparison.Ordinal)) return null;

		int query = urlTemplate.IndexOf('?', at);
		return urlTemplate[..at] + "/static" + (query < 0 ? "" : urlTemplate[query..]);
	}

	/// <summary>The names in a service's "copyrightText", without Powered by Esri and the closing community line, which Compose writes itself.</summary>
	internal static IReadOnlyList<string> ParseServiceSources(byte[] json)
	{
		using JsonDocument document = JsonDocument.Parse(json);
		if (!document.RootElement.TryGetProperty("copyrightText", out JsonElement text) || text.ValueKind != JsonValueKind.String) return [];

		return
		[
			.. text.GetString()!.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
				.Where(name => !name.Contains("GIS User Community", StringComparison.OrdinalIgnoreCase))
		];
	}

	/// <summary>The sources a Static Basemap Tiles template's service names, or null for another template and when they can't be had.</summary>
	internal static async Task<IReadOnlyList<string>?> ServiceSourcesAsync(string urlTemplate, CancellationToken ct)
	{
		if (ServiceUrl(urlTemplate) is not { } url) return null;

		FetchedOnce<IReadOnlyList<string>> service = ServiceSources.GetOrAdd(url, _ => new FetchedOnce<IReadOnlyList<string>>());
		IReadOnlyList<string>? names = await service.GetAsync(async token => ParseServiceSources(await Http.GetByteArrayAsync(url, token)), ct);
		return names is { Count: > 0 } ? names : null;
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
	internal static string Compose(IReadOnlyList<string> sources, bool keyed, bool labels, IReadOnlyList<string>? labelSources = null, int lineLength = 85)
	{
		List<string> names = ["Esri", .. sources];
		// The label layers' own sources, or the built-in ones when their services couldn't be asked.
		if (labels) names.AddRange(labelSources ?? ["TomTom", "Garmin", "FAO", "NOAA", "USGS", "© OpenStreetMap contributors"]);
		return Lines(keyed ? "Powered by Esri | " : "Source: ", names, lineLength);
	}

	/// <summary>The credit of Esri's street tiles from the sources their service names.</summary>
	internal static string ComposeStreets(IReadOnlyList<string> sources, int lineLength = 85)
	{
		return Lines("Powered by Esri | ", sources, lineLength);
	}

	private static string Lines(string lead, IEnumerable<string> names, int lineLength)
	{
		string text = lead + string.Join(", ", names.Append("and the GIS User Community").Distinct());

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
