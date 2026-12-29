using System.Globalization;
using Telemavix.Core.Localization;
using Telemavix.Core.Overlay;
using Telemavix.Core.Telemetry;

namespace Telemavix.Core.Mapping;

/// <summary>What a provider's own terms say about a use: allowed, allowed only on a paid plan, or not said at all.</summary>
public enum MapUse
{
	Allowed,
	PaidPlanOnly,
	NotStated,
	NotAllowed,
	// Allowed only within limits the provider's note spells out (MapTiler: channels of up to 100,000 subscribers).
	Conditional
}

/// <summary>What a provider's terms say about keeping its tiles on disk. Silence is not permission (see MapTerms.CacheMaxAge).</summary>
public enum MapCache
{
	/// <summary>The terms say nothing - the app keeps tiles only for MapTerms.UnstatedCacheDays.</summary>
	NotStated,

	/// <summary>Tiles are never written to disk.</summary>
	Forbidden,

	/// <summary>Only a temporary cache - the app's own limit is MapTerms.CacheDays.</summary>
	Temporary,

	/// <summary>The terms allow keeping tiles on the device without a time limit.</summary>
	Allowed
}

/// <summary>How long a map's credit has to be on screen.</summary>
public enum MapCreditRule
{
	/// <summary>The whole time the map is - what most terms ask for ("visible wherever the map is displayed").</summary>
	WhileMapVisible,

	/// <summary>Long enough to be read; the credit widget's own timing decides (OverlayRenderer.MapCreditAt).</summary>
	Briefly
}

/// <summary>
///     A tile server's terms as the app follows them - shown in the map picker (MapSourcePicker) and acted on: the credit's
///     rule by the renderer, Cache by MapTileFetcher (through CacheMaxAge) and MapTileCache. Checked against each provider's own terms on 2026-10-04 (MapTiler, Thunderforest and Esri's attribution rule again on 2026-11-06,
///     the cache rules again in the audit of 2026-11-17; CARTO, MapTiler, Thunderforest and the ArcGIS Location Platform agreement on 2026-12-04) (the quotes are next to each provider's terms in MapProviders). Region null = the whole world.
/// </summary>
public sealed record MapTerms(
	MapUse Commercial,
	MapUse Video,
	MapCreditRule Credit,
	string TermsUrl,
	MapCache Cache = MapCache.NotStated,
	// The app's own limit for Temporary (and for NotStated, where it is UnstatedCacheDays) - the terms give no number of days.
	int? CacheDays = null,
	MapRegion? Region = null,
	string? Note = null,
	// The map images are CC BY-SA: the share-alike duty covers the map as used, which the export notice says without extending it to the whole film.
	bool ShareAlike = false,
	// Cached tiles go as soon as the server isn't used any more, not only when they get old (MapTileCache.Sweep).
	bool DeleteWhenUnused = false,
	// MapTiler's logo goes next to the credit (MapTilerLogo).
	bool MapTilerLogo = false,
	// The server forbids fetching tiles the user isn't viewing, which a map of a whole route is: nothing is fetched from it.
	bool NoPrefetch = false,
	// The same fetching ahead is allowed only on a paid plan: nothing is fetched until the user confirms having one (MapSources.BulkPlanConfirmed).
	bool PrefetchNeedsPlan = false,
	// A shorter life the server's Cache-Control gives a tile wins over the app's own days (MapTileFetcher).
	bool CacheByHeaders = false,
	// An app-defined floor for an always-visible credit, where its opacity can be adjusted.
	float MinimumCreditOpacity = 1f)
{
	public const int UnstatedCacheDays = 7;

	/// <summary>How long a fetched tile may stay on disk: zero never, null for as long as wanted, else the days.</summary>
	public TimeSpan? CacheMaxAge => Cache switch
	{
		MapCache.Forbidden => TimeSpan.Zero,
		MapCache.Allowed => null,
		_ => TimeSpan.FromDays(CacheDays ?? UnstatedCacheDays)
	};

	public MapUse CommercialVideo => (Commercial, Video) switch
	{
		(MapUse.NotAllowed, _) or (_, MapUse.NotAllowed) => MapUse.NotAllowed,
		(MapUse.NotStated, _) or (_, MapUse.NotStated) => MapUse.NotStated,
		(MapUse.PaidPlanOnly, _) or (_, MapUse.PaidPlanOnly) => MapUse.PaidPlanOnly,
		(MapUse.Conditional, _) or (_, MapUse.Conditional) => MapUse.Conditional,
		_ => MapUse.Allowed
	};
}

/// <summary>A provider covering one area only - a latitude/longitude box around it.</summary>
public sealed record MapRegion(string Name, double South, double West, double North, double East)
{
	public bool Contains(MapBounds bounds)
	{
		return bounds.South >= South && bounds.North <= North && bounds.West >= West && bounds.East <= East;
	}
}

/// <summary>Where a route runs, in degrees.</summary>
public readonly record struct MapBounds(double South, double West, double North, double East)
{
	/// <summary>Around the frames with a position (no fix yet is (0,0)) - null without any.</summary>
	public static MapBounds? Of(IEnumerable<TelemetryFrame> frames)
	{
		List<TelemetryFrame> fixes = [.. frames.Where(f => f.Latitude != 0 || f.Longitude != 0)];
		if (fixes.Count == 0) return null;

		return new MapBounds(fixes.Min(f => f.Latitude), fixes.Min(f => f.Longitude), fixes.Max(f => f.Latitude), fixes.Max(f => f.Longitude));
	}
}

/// <summary>
///     One tile server. Providers that share an account share its API key (KeyGroup: every CARTO style takes the same
///     key); null means the URL has no "{api_key}" placeholder.
/// </summary>
public sealed record MapProvider(string Id, string Name, string UrlTemplate, string Attribution, MapTerms Terms, string? KeyGroup = null)
{
	public bool NeedsApiKey => KeyGroup is not null;

	public bool ShowsOsmData => Attribution.Contains("OpenStreetMap", StringComparison.Ordinal) || Attribution.Contains("osm.org", StringComparison.Ordinal);
}

/// <summary>
///     The one list of tile servers every map-based widget (the Map widget, the route overview start card) picks from.
///     The default is OpenFreeMap's dark map, which needs no key. "satellite" isn't a server of its own: it's Esri's keyed imagery (MapSources.Resolve). "custom" is a hand-entered URL kept once in OverlaySettings (CustomMapUrlTemplate) - see
///     MapSources. Sharpest imagery first, then maps, and last what its terms rule out for a film. Left out on purpose: tile.openstreetmap.org (its policy forbids
///     fetching tiles the user isn't viewing - a render's mosaic is that) and Stadia Maps (its tiles in "film, television
///     or other medium" need a commercial license).
/// </summary>
public static class MapProviders
{
	public const string AutoSatelliteId = "satellite";
	public const string CustomId = "custom";
	public const string GugikId = "gugik";
	public const string OpenTopoMapId = "opentopomap";
	public const string OpenFreeMapId = "openfreemap";
	public const string OpenFreeMapDarkId = "openfreemap-dark";
	public const string DefaultId = OpenFreeMapDarkId;
	public const string EsriImageryId = "esri-imagery";
	public const string StreetsAutoId = "streets";
	public const string EsriStreetsId = "esri-streets";
	public const string MapTilerStreetsId = "maptiler-streets";
	public const string MapTilerSatelliteId = "maptiler-satellite";
	public const string CartoKeyGroup = "carto";
	public const string MapTilerKeyGroup = "maptiler";
	public const string ThunderforestKeyGroup = "thunderforest";
	public const string EsriKeyGroup = "esri";

	/// <summary>Where a key of each group is made - the picker links it next to the key field.</summary>
	public static readonly IReadOnlyDictionary<string, string> KeyPages = new Dictionary<string, string>
	{
		[EsriKeyGroup] = "https://location.arcgis.com",
		[MapTilerKeyGroup] = "https://cloud.maptiler.com/account/keys",
		[ThunderforestKeyGroup] = "https://manage.thunderforest.com",
		[CartoKeyGroup] = "https://carto.com/basemaps/apikey"
	};

	public static readonly MapRegion Poland = new(CoreStrings.Map_RegionPoland, 49.0, 14.07, 54.91, 24.16);

	// "Ortofotomapa jest dostępna bezpłatnie do pobrania i możliwa do dowolnego wykorzystania" - no rule for the credit's
	// duration; the service metadata names the source. Geoportal's own app caches WMTS for offline, but nothing says how long
	// another client may keep tiles, hence the default days; the bulk way to a copy is the download service (WCS).
	private static readonly MapTerms GugikTerms = new(MapUse.Allowed, MapUse.Allowed, MapCreditRule.Briefly,
		"https://www.geoportal.gov.pl/pl/dane/ortofotomapa-orto", Region: Poland);

	// "Die Lizenz CC-BY-SA der Online-Karte erlaubt deren kommerzielle Nutzung"; the license text is to be shown "stets",
	// "deutlich sichtbar"; the server is for apps as long as mass downloads don't overload it. Nothing on caching or prefetching.
	private static readonly MapTerms OpenTopoMapTerms = new(MapUse.Allowed, MapUse.Conditional, MapCreditRule.WhileMapVisible,
		"https://opentopomap.org/about", Note: CoreStrings.Map_NoteSharedServer, ShareAlike: true);

	// Free for any app, commercial too, without a key. A user may save an area in downloads of up to 3000 tiles and 50 MB, 4 requests at once
	// (OpenFreeMap); a script may not collect tiles. Nothing on video or on how long tiles may be kept. OpenMapTiles and OpenStreetMap must be credited.
	private static readonly MapTerms OpenFreeMapTerms = new(MapUse.Allowed, MapUse.NotStated, MapCreditRule.WhileMapVisible,
		"https://openfreemap.org/tos/", Note: CoreStrings.Map_NoteOpenFreeMap);

	// Videos "for usage in internet channels (YouTube, Vimeo, etc.) with a maximum 100,000 subscribers"; the free plan "is
	// limited to non-commercial use"; the credit "is required to be shown on screen while the map is displayed"; only a
	// "temporary personal cache" (the 7 days are the app's own, the terms give no number). Also: "it is prohibited to batch or
	// excessive bulk download of map tiles" and exporting map content outside the Service needs a written agreement (§6) -
	// whether a route's mosaic is that, the terms leave open. A free account's maps carry the MapTiler logo too (General Terms,
	// "Map Data Attribution"); the app can't tell the plan, so it always draws it.
	private static readonly MapTerms MapTilerTerms = new(MapUse.PaidPlanOnly, MapUse.Conditional, MapCreditRule.WhileMapVisible,
		"https://www.maptiler.com/terms/cloud", MapCache.Temporary, 7, Note: CoreStrings.Map_NoteMapTilerVideo, MapTilerLogo: true,
		DeleteWhenUnused: true, CacheByHeaders: true);

	// "Commercial use is permitted and encouraged"; map images are CC-BY-SA 4.0; tiles "may be cached in-browser and
	// on-device for offline use", kept "beyond the HTTP Expiry date, until fresh tiles are downloaded"; but "no bulk-downloading
	// scraping, pre-downloading, pre-caching or anything similar without an appropriate plan", and no caching proxies or
	// redistribution. CC-BY-SA permits use in any medium subject to its attribution and share-alike requirements.
	private static readonly MapTerms ThunderforestTerms = new(MapUse.Allowed, MapUse.Conditional, MapCreditRule.WhileMapVisible,
		"https://www.thunderforest.com/terms", MapCache.Allowed, Note: CoreStrings.Map_NoteThunderforest, ShareAlike: true, PrefetchNeedsPlan: true);

	// Basemaps terms of 2026-09-29. Commercial use within the free tier's limit, each customer with their own key; the credit
	// "prominent and conspicuous" (§13). §9.c forbids "downloading or extracting map content in bulk", server-side caching, and
	// "caching map content on an end user's device or in an end user's browser for longer than thirty (30) days, or retaining any
	// cached map content after Customer ceases to use the Basemap Services" - the app's own 7 days stay under that, and a changed
	// or removed key counts as ceasing. §9.d allows "screenshots or other static images" for illustrative, editorial or
	// documentary purposes with a legible credit; video isn't mentioned.
	private static readonly MapTerms CartoTerms = new(MapUse.Allowed, MapUse.NotStated, MapCreditRule.WhileMapVisible,
		"https://carto.com/legal/basemap-terms", MapCache.Temporary, 7, Note: CoreStrings.Map_NoteCarto, DeleteWhenUnused: true);

	// ArcGIS Location Platform agreement (E204, 2025-11-21): revenue-generating applications are allowed (§3.1.c.1), on the free
	// tier too (2M basemap tiles a month). Resultant Output is used "only within Customer Applications" with an attribution
	// (§3.1.d.3-4); it may not be scraped, downloaded or stored except for pre-caching as the HTTP headers permit (d.6.A) - the app
	// stores nothing - and may be used "in a static format (i.e. PDF, GIF, JPEG, HTML), in an unalterable final form" (d.6.B).
	// Video isn't named; Esri's own guidance (arcgis.esri.de, "Dos and Don'ts") accepts a film by its customer with the credit.
	private static readonly MapTerms EsriTerms = new(MapUse.Allowed, MapUse.Conditional, MapCreditRule.WhileMapVisible,
		"https://www.esri.com/content/dam/esrisites/en-us/media/legal/platform/platform-legal.pdf", MapCache.Forbidden, Note: CoreStrings.Map_NoteEsri,
		MinimumCreditOpacity: 0.30f);

	// Esri's keyless public servers aren't built in: they are for Esri's own products and ArcGIS accounts. Typed in as a custom
	// source they preview, but a render with them is refused (ExportMaps.Blocked) and nothing of theirs is stored.
	private static readonly MapTerms EsriPublicTerms = new(MapUse.NotAllowed, MapUse.NotAllowed, MapCreditRule.WhileMapVisible,
		"https://www.esri.com/en-us/legal/terms/full-master-agreement", MapCache.Forbidden);

	// Servers that aren't built in but may be typed in as a custom URL: their own rules on caching ask for no more than a few days.
	// OpenStreetMap's own server (tile usage policy §4, read 2026-12-04): "Bulk downloading is any pre-emptive fetching of tiles
	// other than those a user is actively viewing", and it is prohibited.
	private static readonly MapTerms OsmServerTerms = new(MapUse.NotStated, MapUse.NotStated, MapCreditRule.WhileMapVisible,
		"https://operations.osmfoundation.org/policies/tiles", MapCache.Temporary, 7, NoPrefetch: true);

	private static readonly MapTerms OsmFranceTerms = OsmServerTerms with { TermsUrl = "https://www.openstreetmap.fr/usage/" };

	// Stadia Maps (terms effective 2026-11-09, §8): a local cache may not keep data longer than the HTTP caching headers say,
	// or 7 days without them. The app follows those headers for MapTiler only (CacheByHeaders), so it stores nothing of Stadia's. A film is fine only when strictly
	// non-commercial or under a commercial license.
	private static readonly MapTerms StadiaTerms = new(MapUse.NotStated, MapUse.Conditional, MapCreditRule.WhileMapVisible,
		"https://stadiamaps.com/terms-of-service/", MapCache.Forbidden);

	internal const string EsriImageryLabelsUrl =
		"https://static-map-tiles-api.arcgis.com/arcgis/rest/services/static-basemap-tiles-service/v1/arcgis/imagery/labels/static/tile/{hz}/{hy}/{hx}?token={api_key}";

	/// <summary>The terms of a server the app knows, by its host - so a built-in provider's address typed in as a custom one keeps its cache and credit rules. Null for any other.</summary>
	internal static MapTerms? TermsForHost(string host)
	{
		bool Is(string domain)
		{
			return host.Equals(domain, StringComparison.OrdinalIgnoreCase) || host.EndsWith("." + domain, StringComparison.OrdinalIgnoreCase);
		}

		if (Is("basemaps.cartocdn.com")) return CartoTerms;
		// Esri's basemap servers only: other hosts under arcgis.com also serve users' own layers.
		if (Is("server.arcgisonline.com") || Is("services.arcgisonline.com")) return EsriPublicTerms;
		if (Is("ibasemaps-api.arcgis.com") || Is("basemaps-api.arcgis.com") || Is("static-map-tiles-api.arcgis.com")) return EsriTerms;
		if (Is("api.maptiler.com")) return MapTilerTerms;
		if (Is("tile.thunderforest.com")) return ThunderforestTerms;
		if (Is("mapy.geoportal.gov.pl")) return GugikTerms;
		if (Is("tile.opentopomap.org")) return OpenTopoMapTerms;
		if (Is("tiles.openfreemap.org")) return OpenFreeMapTerms;
		if (Is("tile.openstreetmap.org")) return OsmServerTerms;
		if (Is("openstreetmap.fr")) return OsmFranceTerms;
		return Is("stadiamaps.com") ? StadiaTerms : null;
	}

	private const string OsmCredit = "© OpenStreetMap contributors";

	// A video can't be clicked, so the credit spells out where the license of the data is stated.
	private const string OsmCopyright = "openstreetmap.org/copyright";

	// The office's conditions for reusing public sector information ask for its full name, when the data was retrieved
	// (MapDataCredit) and that it was processed. Whether they reach this service isn't settled; saying it costs a line.
	internal const string GugikCredit = "Orthophoto © Główny Urząd Geodezji i Kartografii (GUGiK)\nProcessed with Telemavix Studio";

	public static readonly IReadOnlyList<MapProvider> BuiltIn =
	[
		new(EsriImageryId, "Esri World Imagery", "https://ibasemaps-api.arcgis.com/arcgis/rest/services/World_Imagery/MapServer/tile/{z}/{y}/{x}?token={api_key}",
			"Powered by Esri | Esri, Vantor, Earthstar Geographics, and the GIS User Community", EsriTerms, EsriKeyGroup),
		new(MapTilerSatelliteId, "MapTiler Satellite", "https://api.maptiler.com/maps/satellite/256/{z}/{x}/{y}.jpg?key={api_key}",
			$"© MapTiler {OsmCredit}\n{OsmCopyright}", MapTilerTerms, MapTilerKeyGroup),
		new("maptiler-hybrid", "MapTiler Hybrid", "https://api.maptiler.com/maps/hybrid/256/{z}/{x}/{y}.jpg?key={api_key}",
			$"© MapTiler {OsmCredit}\n{OsmCopyright}", MapTilerTerms, MapTilerKeyGroup),
		new(GugikId, CoreStrings.Map_GugikName,
			"https://mapy.geoportal.gov.pl/wss/service/PZGIK/ORTO/WMTS/StandardResolution?SERVICE=WMTS&REQUEST=GetTile&VERSION=1.0.0" +
			"&LAYER=ORTOFOTOMAPA&STYLE=default&FORMAT=image/jpeg&tileMatrixSet=EPSG:3857&tileMatrix=EPSG:3857:{z}&tileRow={y}&tileCol={x}",
			GugikCredit, GugikTerms),
		new(EsriStreetsId, CoreStrings.Map_EsriStreetsName,
			"https://static-map-tiles-api.arcgis.com/arcgis/rest/services/static-basemap-tiles-service/v1/arcgis/navigation/static/tile/{hz}/{hy}/{hx}?token={api_key}",
			"Powered by Esri | Esri, TomTom, Garmin, FAO, NOAA, USGS,\n© OpenStreetMap contributors, and the GIS User Community", EsriTerms, EsriKeyGroup),
		new(OpenFreeMapId, CoreStrings.Map_OpenFreeMapLightName, OpenFreeMap.LightTemplate, $"OpenFreeMap © OpenMapTiles {OsmCredit}\n{OsmCopyright}", OpenFreeMapTerms),
		new(OpenFreeMapDarkId, CoreStrings.Map_OpenFreeMapDarkName, OpenFreeMap.DarkTemplate, $"OpenFreeMap © OpenMapTiles {OsmCredit}\n{OsmCopyright}", OpenFreeMapTerms),
		new(MapTilerStreetsId, "MapTiler Streets", "https://api.maptiler.com/maps/streets-v2/256/{z}/{x}/{y}.png?key={api_key}",
			$"© MapTiler {OsmCredit}\n{OsmCopyright}", MapTilerTerms, MapTilerKeyGroup),
		new("maptiler-topo", "MapTiler Topo", "https://api.maptiler.com/maps/topo-v4/256/{z}/{x}/{y}.png?key={api_key}",
			$"© MapTiler {OsmCredit}\n{OsmCopyright}", MapTilerTerms, MapTilerKeyGroup),
		new("maptiler-topo-dark", CoreStrings.Map_MapTilerTopoDarkName, "https://api.maptiler.com/maps/topo-v4-dark/256/{z}/{x}/{y}.png?key={api_key}",
			$"© MapTiler {OsmCredit}\n{OsmCopyright}", MapTilerTerms, MapTilerKeyGroup),
		new("maptiler-outdoor", "MapTiler Outdoor", "https://api.maptiler.com/maps/outdoor-v4/256/{z}/{x}/{y}.png?key={api_key}",
			$"© MapTiler {OsmCredit}\n{OsmCopyright}", MapTilerTerms, MapTilerKeyGroup),
		new(OpenTopoMapId, "OpenTopoMap", "https://a.tile.opentopomap.org/{z}/{x}/{y}.png",
			$"Map data: {OsmCredit}, SRTM\nMap style: © OpenTopoMap (CC-BY-SA) | {OsmCopyright}", OpenTopoMapTerms),
		new("thunderforest-cycle", "Thunderforest OpenCycleMap", "https://tile.thunderforest.com/cycle/{z}/{x}/{y}.png?apikey={api_key}",
			"Maps © www.thunderforest.com, Data © www.osm.org/copyright", ThunderforestTerms, ThunderforestKeyGroup),
		new("thunderforest-outdoors", "Thunderforest Outdoors", "https://tile.thunderforest.com/outdoors/{z}/{x}/{y}.png?apikey={api_key}",
			"Maps © www.thunderforest.com, Data © www.osm.org/copyright", ThunderforestTerms, ThunderforestKeyGroup),
		new("thunderforest-landscape", "Thunderforest Landscape", "https://tile.thunderforest.com/landscape/{z}/{x}/{y}.png?apikey={api_key}",
			"Maps © www.thunderforest.com, Data © www.osm.org/copyright", ThunderforestTerms, ThunderforestKeyGroup),
		new("thunderforest-atlas", "Thunderforest Atlas", "https://tile.thunderforest.com/atlas/{z}/{x}/{y}.png?apikey={api_key}",
			"Maps © www.thunderforest.com, Data © www.osm.org/copyright", ThunderforestTerms, ThunderforestKeyGroup),
		new("thunderforest-transport", "Thunderforest Transport", "https://tile.thunderforest.com/transport/{z}/{x}/{y}.png?apikey={api_key}",
			"Maps © www.thunderforest.com, Data © www.osm.org/copyright", ThunderforestTerms, ThunderforestKeyGroup),
		new("thunderforest-transport-dark", "Thunderforest Transport Dark", "https://tile.thunderforest.com/transport-dark/{z}/{x}/{y}.png?apikey={api_key}",
			"Maps © www.thunderforest.com, Data © www.osm.org/copyright", ThunderforestTerms, ThunderforestKeyGroup),
		new("thunderforest-spinal-map", "Thunderforest Spinal Map", "https://tile.thunderforest.com/spinal-map/{z}/{x}/{y}.png?apikey={api_key}",
			"Maps © www.thunderforest.com, Data © www.osm.org/copyright", ThunderforestTerms, ThunderforestKeyGroup),
		new("thunderforest-pioneer", "Thunderforest Pioneer", "https://tile.thunderforest.com/pioneer/{z}/{x}/{y}.png?apikey={api_key}",
			"Maps © www.thunderforest.com, Data © www.osm.org/copyright", ThunderforestTerms, ThunderforestKeyGroup),
		new("thunderforest-mobile-atlas", "Thunderforest Mobile Atlas", "https://tile.thunderforest.com/mobile-atlas/{z}/{x}/{y}.png?apikey={api_key}",
			"Maps © www.thunderforest.com, Data © www.osm.org/copyright", ThunderforestTerms, ThunderforestKeyGroup),
		new("thunderforest-neighbourhood", "Thunderforest Neighbourhood", "https://tile.thunderforest.com/neighbourhood/{z}/{x}/{y}.png?apikey={api_key}",
			"Maps © www.thunderforest.com, Data © www.osm.org/copyright", ThunderforestTerms, ThunderforestKeyGroup),
		new("carto-positron", CoreStrings.Map_CartoPositronName, "https://basemaps.cartocdn.com/light_all/{z}/{x}/{y}.png?key={api_key}",
			$"{OsmCredit}, © CARTO\n{OsmCopyright}", CartoTerms, CartoKeyGroup),
		new("carto-dark", CoreStrings.Map_CartoDarkName, "https://basemaps.cartocdn.com/dark_all/{z}/{x}/{y}.png?key={api_key}",
			$"{OsmCredit}, © CARTO\n{OsmCopyright}", CartoTerms, CartoKeyGroup),
		new("carto-voyager", "CARTO Voyager", "https://basemaps.cartocdn.com/rastertiles/voyager/{z}/{x}/{y}.png?key={api_key}",
			$"{OsmCredit}, © CARTO\n{OsmCopyright}", CartoTerms, CartoKeyGroup)
	];

	private const string OsmCopyrightUrl = "https://www.openstreetmap.org/copyright";

	/// <summary>The pages a map's credit stands for - the interface offers them as links, which the terms ask of an application.</summary>
	public static IReadOnlyList<MapCreditLink> CreditLinks(MapProvider provider)
	{
		var osm = new MapCreditLink("© OpenStreetMap", OsmCopyrightUrl);
		return provider.KeyGroup switch
		{
			MapTilerKeyGroup => [new("© MapTiler", "https://www.maptiler.com/copyright/"), osm],
			CartoKeyGroup => [new("© CARTO", "https://carto.com/attribution/"), osm],
			ThunderforestKeyGroup => [new("© Thunderforest", "https://www.thunderforest.com"), osm],
			EsriKeyGroup => [new("Powered by Esri", "https://www.esri.com"), osm],
			_ => provider.Id switch
			{
				OpenFreeMapId or OpenFreeMapDarkId => [new("OpenFreeMap", "https://openfreemap.org"), new("© OpenMapTiles", "https://openmaptiles.org"), osm],
				OpenTopoMapId => [new("© OpenTopoMap", "https://opentopomap.org/about"), osm],
				GugikId => [new("© GUGiK", provider.Terms.TermsUrl)],
				_ => []
			}
		};
	}

	/// <summary>
	///     The built-in provider with this id - the default for null or an id this version doesn't know (a removed one: "esri",
	///     "osm", "eox-2016"). Not the custom one, nor the automatic picks (MapSources.Resolve).
	/// </summary>
	public static MapProvider Get(string? id)
	{
		return BuiltIn.FirstOrDefault(p => p.Id == id) ?? BuiltIn.First(p => p.Id == DefaultId);
	}
}

/// <summary>A page a map's credit names.</summary>
public sealed record MapCreditLink(string Label, string Url);

/// <summary>
///     What turns a provider id into a tile URL and a credit line: the built-in list plus the settings shared by every
///     consumer - the API keys (one per KeyGroup, so a key typed for a widget is the same one the route overview uses) and
///     the custom provider's URL, credit and its credit's rule. Built from OverlaySettings (From) and handed to the
///     renderer, which adds the route's bounds (RouteBounds) - no pick reads them since the default stopped choosing by region.
/// </summary>
public sealed record MapSources(
	IReadOnlyDictionary<string, string>? ApiKeys = null,
	string? CustomUrlTemplate = null,
	string? CustomAttribution = null,
	bool CustomCreditBriefly = false,
	MapBounds? RouteBounds = null,
	string? DefaultProviderId = null,
	bool ShowEsriLabels = true,
	bool ShowRouteIntroEsriLabels = false,
	// The user's word that their plan allows fetching ahead of the view (MapTerms.PrefetchNeedsPlan).
	bool BulkPlanConfirmed = false)
{
	public const string CustomKeyGroup = "custom";

	public static MapSources From(OverlaySettings settings)
	{
		return new MapSources(settings.MapApiKeys, settings.CustomMapUrlTemplate, settings.CustomMapAttribution, settings.CustomMapCreditBriefly,
			DefaultProviderId: settings.DefaultMapProvider, ShowEsriLabels: settings.ShowEsriMapLabels,
			ShowRouteIntroEsriLabels: settings.RouteIntroShowEsriMapLabels, BulkPlanConfirmed: settings.ThunderforestBulkPlan);
	}

	/// <summary>
	///     The provider a map really uses. No choice (null) is the default map (DefaultProviderId, picked in the first-run
	///     window, else MapProviders.DefaultId), and so is an id this version doesn't know. The two automatic picks are Esri's keyed services; without a key (SetupProblem)
	///     nothing is fetched - never Esri's public server, whose terms rule out a film. Any other id as it is.
	/// </summary>
	public string Resolve(string? providerId)
	{
		return (providerId ?? DefaultProviderId) switch
		{
			MapProviders.CustomId => MapProviders.CustomId,
			MapProviders.AutoSatelliteId => MapProviders.EsriImageryId,
			MapProviders.StreetsAutoId => MapProviders.EsriStreetsId,
			{ } id when MapProviders.BuiltIn.Any(p => p.Id == id) => id,
			_ => MapProviders.DefaultId
		};
	}

	/// <summary>The key group a provider's URL takes a key from, or null when it needs none.</summary>
	public string? KeyGroupOf(string? providerId)
	{
		string id = Resolve(providerId);
		return id == MapProviders.CustomId
			? CustomUrlTemplate?.Contains("{api_key}") == true ? CustomKeyGroup : null
			: MapProviders.Get(id).KeyGroup;
	}

	/// <summary>The key the maps use: null without one, and for one Esri has rejected (MapKeyCheck).</summary>
	public string? ApiKey(string? group)
	{
		return StoredApiKey(group) is { } key && !MapKeyCheck.IsRejected(group, key) ? key : null;
	}

	/// <summary>The key as entered, rejected or not - what a settings box shows.</summary>
	public string? StoredApiKey(string? group)
	{
		return group is not null && ApiKeys?.TryGetValue(group, out string? key) == true && !string.IsNullOrWhiteSpace(key) ? key.Trim() : null;
	}

	/// <summary>The provider's URL takes a key and none is set - its server would refuse every tile, so nothing is fetched.</summary>
	public bool MissesApiKey(string? providerId)
	{
		return KeyGroupOf(providerId) is { } group && ApiKey(group) is null;
	}

	/// <summary>
	///     Why a map from this provider can't be fetched at all, as a line for the log, or null when it can: its URL takes a key and none is
	///     set, or a custom server was picked with no URL. Nothing is fetched then - never another provider's map in its place.
	/// </summary>
	public string? SetupProblem(string? providerId)
	{
		if (Resolve(providerId) == MapProviders.CustomId && string.IsNullOrWhiteSpace(CustomUrlTemplate)) return CoreStrings.Map_CustomUrlMissing;
		if (TermsOf(providerId) is { NoPrefetch: true }) return string.Format(CoreStrings.Map_ServerForbidsPrefetch, NameOf(providerId));
		if (!MissesApiKey(providerId)) return LacksBulkPlan(providerId) ? string.Format(CoreStrings.Map_NeedsBulkPlan, NameOf(providerId)) : null;
		return KeyGroupOf(providerId) is { } group && StoredApiKey(group) is not null
			? CoreStrings.Map_EsriKeyRejected
			: string.Format(CoreStrings.Map_ApiKeyMissing, NameOf(providerId));
	}

	private bool LacksBulkPlan(string? providerId)
	{
		return !BulkPlanConfirmed && TermsOf(providerId) is { PrefetchNeedsPlan: true };
	}

	/// <summary>The provider's name as the picker shows it - the custom server's is its URL's host.</summary>
	public string NameOf(string? providerId)
	{
		string id = Resolve(providerId);
		if (id != MapProviders.CustomId) return MapProviders.Get(id).Name;
		return Uri.TryCreate(CustomUrlTemplate?.Trim(), UriKind.Absolute, out Uri? uri) ? uri.Host : MapProviders.CustomId;
	}

	/// <summary>
	///     The tile URL with "{api_key}" filled in. Baking the key into the string means a key edit alone changes it, so the
	///     renderer's "already fetched?" comparisons catch it. A custom server with no URL has an empty one (SetupProblem), and so
	///     has one waiting for the plan to be confirmed, for the same comparisons to see the confirmation.
	/// </summary>
	public string UrlTemplate(string? providerId)
	{
		string id = Resolve(providerId);
		if (LacksBulkPlan(id)) return "";

		if (id is MapProviders.EsriImageryId or MapProviders.EsriStreetsId && StoredApiKey(MapProviders.EsriKeyGroup) is { } stored &&
		    MapKeyCheck.IsRejected(MapProviders.EsriKeyGroup, stored))
			MapKeyCheck.NoteRejectedKeyUsed(stored);
		string template = id == MapProviders.CustomId
			? CustomUrlTemplate?.Trim() ?? ""
			: MapProviders.Get(id).UrlTemplate;
		return template.Replace("{api_key}", Uri.EscapeDataString(ApiKey(KeyGroupOf(id)) ?? ""));
	}

	public bool SupportsLabels(string? providerId)
	{
		return Resolve(providerId) == MapProviders.EsriImageryId;
	}

	public string? LabelsUrlTemplate(string? providerId, bool routeIntro = false, bool? showLabels = null)
	{
		if (!(showLabels ?? (routeIntro ? ShowRouteIntroEsriLabels : ShowEsriLabels)) || !SupportsLabels(providerId)) return null;
		if (ApiKey(MapProviders.EsriKeyGroup) is not { } key) return null;
		return MapProviders.EsriImageryLabelsUrl.Replace("{api_key}", Uri.EscapeDataString(key));
	}

	/// <summary>The credit line the provider requires - null for a custom server given none.</summary>
	/// <param name="data">What the shown tiles add (RouteMapMosaic.DataCredit): without it, the provider's built-in line.</param>
	public string? Attribution(string? providerId, bool routeIntro = false, bool? showLabels = null, MapDataCredit? data = null)
	{
		string id = Resolve(providerId);
		bool labels = LabelsUrlTemplate(providerId, routeIntro, showLabels) is not null;
		if (data?.ImagerySources is { Count: > 0 } sources && id == MapProviders.EsriImageryId)
			return EsriAttribution.Compose(sources, true, labels, data.LabelSources);
		if (data?.StreetSources is { Count: > 0 } streets && id == MapProviders.EsriStreetsId)
			return EsriAttribution.ComposeStreets(streets);
		if (data?.Retrieved is { } retrieved && id == MapProviders.GugikId)
			return string.Create(CultureInfo.InvariantCulture, $"{MapProviders.GugikCredit}, data retrieved {retrieved:yyyy-MM-dd}");
		if (labels)
		{
			return "Powered by Esri | Esri, Vantor, Earthstar Geographics, TomTom, Garmin,\nFAO, NOAA, USGS, © OpenStreetMap contributors, and the GIS User Community";
		}

		string? text = id == MapProviders.CustomId ? CustomAttribution : MapProviders.Get(id).Attribution;
		return string.IsNullOrWhiteSpace(text) ? null : text.Trim();
	}

	/// <summary>The credit line of several maps shown at once: each provider's once, one per line - null with none to credit.</summary>
	public string? Credit(IEnumerable<string?> providerIds)
	{
		return Credit(providerIds.Select(id => (id, (bool?)null)));
	}

	public string? Credit(IEnumerable<(string? ProviderId, bool? ShowLabels)> maps)
	{
		return Credit(maps.Select(map => (map.ProviderId, map.ShowLabels, (MapDataCredit?)null)));
	}

	public string? Credit(IEnumerable<(string? ProviderId, bool? ShowLabels, MapDataCredit? Data)> maps)
	{
		string[] texts = [.. maps.Select(map => Attribution(map.ProviderId, showLabels: map.ShowLabels, data: map.Data)).OfType<string>().Distinct()];
		return texts.Length == 0 ? null : string.Join("\n", texts);
	}

	/// <summary>How long the credit must stay: the provider's terms, or the user's own word for a custom server the app knows nothing about.</summary>
	public MapCreditRule CreditRule(string? providerId)
	{
		string id = Resolve(providerId);
		if (id != MapProviders.CustomId) return MapProviders.Get(id).Terms.Credit;
		if (CustomServerTerms()?.Credit == MapCreditRule.WhileMapVisible) return MapCreditRule.WhileMapVisible;
		return CustomCreditBriefly ? MapCreditRule.Briefly : MapCreditRule.WhileMapVisible;
	}

	public float MinimumCreditOpacity(string? providerId)
	{
		return CreditRule(providerId) == MapCreditRule.Briefly ? 0f : TermsOf(providerId)?.MinimumCreditOpacity ?? 1f;
	}

	/// <summary>How long a fetched tile may be kept - null for as long as wanted.</summary>
	public TimeSpan? CacheMaxAge(string? providerId)
	{
		return TermsOf(providerId)?.CacheMaxAge;
	}

	/// <summary>The terms the app follows for a map: the provider's, or those of a known server typed in as a custom one; null for the user's own.</summary>
	public MapTerms? TermsOf(string? providerId)
	{
		string id = Resolve(providerId);
		return id != MapProviders.CustomId ? MapProviders.Get(id).Terms : CustomServerTerms();
	}

	private MapTerms? CustomServerTerms()
	{
		return Uri.TryCreate(CustomUrlTemplate?.Trim(), UriKind.Absolute, out Uri? uri) ? MapProviders.TermsForHost(uri.Host) : null;
	}
}
