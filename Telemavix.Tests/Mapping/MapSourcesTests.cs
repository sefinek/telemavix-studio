using System.Text.Json;
using Telemavix.Core.Mapping;
using Telemavix.Core.Overlay;

namespace Telemavix.Tests.Mapping;

[TestClass]
public sealed class MapSourcesTests
{
	private static readonly string[] TilePlaceholders = ["{z}", "{x}", "{y}"];
	private static readonly string[] HalfTilePlaceholders = ["{hz}", "{hx}", "{hy}"];

	public TestContext TestContext { get; set; } = null!;

	private static readonly MapBounds InPoland = new(53.2, 16.4, 53.3, 16.5);
	private static readonly MapBounds InGermany = new(52.4, 13.3, 52.6, 13.5);
	private static readonly MapBounds AcrossTheBorder = new(52.3, 13.9, 52.4, 14.6);

	[TestMethod]
	public void UrlTemplate_UsesTheSameKeyForEveryStyleOfAProvider()
	{
		var sources = new MapSources(new Dictionary<string, string>
		{
			[MapProviders.CartoKeyGroup] = " abc_def_1_0123456789abcdef01234567 ",
			[MapProviders.MapTilerKeyGroup] = "mt"
		});

		Assert.Contains("key=abc_def_1_0123456789abcdef01234567", sources.UrlTemplate("carto-dark"));
		Assert.Contains("key=abc_def_1_0123456789abcdef01234567", sources.UrlTemplate("carto-voyager"));
		Assert.Contains("key=mt", sources.UrlTemplate("maptiler-satellite"));
		Assert.Contains("key=mt", sources.UrlTemplate("maptiler-outdoor"));
	}

	[TestMethod]
	public void SetupProblem_NamesWhatStopsAMapFromBeingFetched()
	{
		var empty = new MapSources();

		Assert.IsNotNull(empty.SetupProblem(MapProviders.CustomId), "custom without a URL");
		Assert.IsNull(new MapSources(CustomUrlTemplate: "https://tiles.example.com/{z}/{x}/{y}.png").SetupProblem(MapProviders.CustomId));
		Assert.IsNotNull(empty.SetupProblem("thunderforest-cycle"), "a key missing");
		Assert.IsNotNull(empty.SetupProblem(MapProviders.AutoSatelliteId), "the satellite needs Esri's key");
		Assert.IsNull(empty.SetupProblem(null), "the default needs none");
		Assert.IsNull(empty.SetupProblem(MapProviders.OpenTopoMapId));
	}

	[TestMethod]
	public void MissesApiKey_OnlyForAProviderTakingAKeyWithoutOne()
	{
		var sources = new MapSources(new Dictionary<string, string> { [MapProviders.CartoKeyGroup] = "abc" },
			"https://tiles.example.com/{z}/{x}/{y}.png?k={api_key}");

		Assert.IsTrue(sources.MissesApiKey("thunderforest-outdoors"));
		Assert.IsTrue(sources.MissesApiKey(MapProviders.CustomId), "a custom URL with {api_key}");
		Assert.IsFalse(sources.MissesApiKey("carto-dark"));
		Assert.IsTrue(sources.MissesApiKey(MapProviders.AutoSatelliteId));
		Assert.IsFalse(sources.MissesApiKey("opentopomap"));
		Assert.IsTrue(new MapSources(new Dictionary<string, string> { [MapProviders.ThunderforestKeyGroup] = "  " })
			.MissesApiKey("thunderforest-cycle"), "a blank key");
	}

	[TestMethod]
	public void Satellite_WithoutKeys_StaysEsrisKeyedService_AndFetchesNothing()
	{
		foreach (MapBounds bounds in new[] { InPoland, InGermany, AcrossTheBorder })
			Assert.AreEqual(MapProviders.EsriImageryId, new MapSources(RouteBounds: bounds).Resolve(MapProviders.AutoSatelliteId));
		Assert.IsNotNull(new MapSources().SetupProblem(MapProviders.AutoSatelliteId), "never Esri's public server instead");
		Assert.IsNull(new MapSources().LabelsUrlTemplate(MapProviders.AutoSatelliteId));
	}

	[TestMethod]
	public void Satellite_IsEsri_KeyedWithItsKey()
	{
		var mapTiler = new MapSources(new Dictionary<string, string> { [MapProviders.MapTilerKeyGroup] = "mt" }, RouteBounds: InPoland);
		MapSources both = mapTiler with { ApiKeys = new Dictionary<string, string> { [MapProviders.MapTilerKeyGroup] = "mt", [MapProviders.EsriKeyGroup] = "e" } };

		Assert.IsNotNull(mapTiler.SetupProblem(MapProviders.AutoSatelliteId), "another provider's key doesn't stand in");
		Assert.AreEqual(MapProviders.EsriImageryId, both.Resolve(MapProviders.AutoSatelliteId));
		Assert.IsNull(both.SetupProblem(MapProviders.AutoSatelliteId));
		Assert.Contains("token=e", both.UrlTemplate(MapProviders.AutoSatelliteId));
		Assert.AreEqual("carto-dark", both.Resolve("carto-dark"), "a picked provider stays");
	}

	[TestMethod]
	public void Streets_AreEsrisKeyedMap()
	{
		var esri = new MapSources(new Dictionary<string, string> { [MapProviders.EsriKeyGroup] = "e", [MapProviders.MapTilerKeyGroup] = "mt" });

		Assert.AreEqual(MapProviders.EsriStreetsId, esri.Resolve(MapProviders.StreetsAutoId));
		Assert.AreEqual(MapProviders.EsriStreetsId, new MapSources().Resolve(MapProviders.StreetsAutoId));
		Assert.Contains("token=e", esri.UrlTemplate(MapProviders.StreetsAutoId));
	}

	[TestMethod]
	public void NoChoice_IsTheDefaultMap_WhateverKeysThereAre()
	{
		var esri = new Dictionary<string, string> { [MapProviders.EsriKeyGroup] = "e" };

		Assert.AreEqual(MapProviders.OpenFreeMapDarkId, new MapSources().Resolve(null));
		Assert.AreEqual(MapProviders.OpenFreeMapDarkId, new MapSources(esri).Resolve(null));
		Assert.AreEqual("opentopomap", new MapSources(DefaultProviderId: "opentopomap").Resolve(null));
		Assert.AreEqual(MapProviders.CustomId, new MapSources(DefaultProviderId: MapProviders.CustomId).Resolve(null));
		Assert.AreEqual(MapProviders.EsriStreetsId, new MapSources(DefaultProviderId: MapProviders.StreetsAutoId).Resolve(null));
		Assert.AreEqual(MapProviders.EsriImageryId, new MapSources(DefaultProviderId: MapProviders.StreetsAutoId).Resolve(MapProviders.AutoSatelliteId),
			"a picked style stays");
	}

	[TestMethod]
	public void ARemovedOrUnknownProvider_FallsBackToTheDefault()
	{
		var sources = new MapSources(RouteBounds: InPoland);

		Assert.AreEqual(MapProviders.DefaultId, sources.Resolve("esri"));
		Assert.AreEqual(MapProviders.DefaultId, sources.Resolve("osm"));
		Assert.AreEqual(MapProviders.DefaultId, MapProviders.Get("gone").Id);
		Assert.AreEqual("opentopomap", sources.Resolve("opentopomap"));
		Assert.AreEqual(MapProviders.DefaultId, sources.Resolve("esri-public"));
		Assert.AreEqual(MapProviders.DefaultId, sources.Resolve("esri-streets-public"));
	}

	[TestMethod]
	public void Custom_TakesAKeyOnlyWhenItsUrlHasThePlaceholder_AndFallsBackWhenEmpty()
	{
		var plain = new MapSources(CustomUrlTemplate: "https://t.example/{z}/{x}/{y}.png");
		var keyed = new MapSources(new Dictionary<string, string> { [MapSources.CustomKeyGroup] = "k 1" }, "https://t.example/{z}/{x}/{y}.png?k={api_key}");

		Assert.IsNull(plain.KeyGroupOf(MapProviders.CustomId));
		Assert.AreEqual(MapSources.CustomKeyGroup, keyed.KeyGroupOf(MapProviders.CustomId));
		Assert.AreEqual("https://t.example/{z}/{x}/{y}.png?k=k%201", keyed.UrlTemplate(MapProviders.CustomId));
		Assert.AreEqual("", new MapSources().UrlTemplate(MapProviders.CustomId), "a custom server without a URL is not another map");
	}

	[TestMethod]
	public void Attribution_IsTheProvidersOwn_OrTheCustomServersGiven()
	{
		Assert.IsNull(new MapSources().Attribution(MapProviders.CustomId));
		Assert.AreEqual("my credit", new MapSources(CustomAttribution: " my credit ").Attribution(MapProviders.CustomId));
		Assert.Contains("© OpenStreetMap contributors, © CARTO\nopenstreetmap.org/copyright", new MapSources().Attribution("carto-positron")!);
		Assert.Contains("Earthstar Geographics", new MapSources(RouteBounds: InPoland).Attribution(MapProviders.AutoSatelliteId)!);
	}

	[TestMethod]
	public void CreditRule_IsTheProvidersTerms_OrTheUsersWordForACustomServer()
	{
		var sources = new MapSources(RouteBounds: InPoland);

		Assert.AreEqual(MapCreditRule.Briefly, sources.CreditRule(MapProviders.GugikId));
		Assert.AreEqual(MapCreditRule.WhileMapVisible, sources.CreditRule(MapProviders.OpenTopoMapId));
		Assert.AreEqual(MapCreditRule.WhileMapVisible, sources.CreditRule("carto-dark"));
		Assert.AreEqual(MapCreditRule.WhileMapVisible, sources.CreditRule(MapProviders.CustomId), "unless the user says otherwise");
		Assert.AreEqual(MapCreditRule.Briefly, (sources with { CustomCreditBriefly = true }).CreditRule(MapProviders.CustomId));
	}

	[TestMethod]
	public void CacheMaxAge_FollowsTheTerms()
	{
		var sources = new MapSources();

		Assert.AreEqual(TimeSpan.Zero, sources.CacheMaxAge("esri-imagery"), "never stored");
		Assert.AreEqual(TimeSpan.Zero, new MapSources(CustomUrlTemplate: MapTileCache.RetiredTemplates[0]).CacheMaxAge(MapProviders.CustomId), "never stored");
		Assert.AreEqual(TimeSpan.FromDays(7), sources.CacheMaxAge("maptiler-satellite"), "a temporary cache only");
		Assert.IsNull(sources.CacheMaxAge("thunderforest-cycle"), "the terms allow it");
		Assert.IsNull(sources.CacheMaxAge(MapProviders.CustomId));
		Assert.AreEqual(TimeSpan.FromDays(7), sources.CacheMaxAge("carto-positron"), "30 days at most by the terms");
		Assert.IsTrue(MapProviders.Get("carto-positron").Terms.DeleteWhenUnused);
	}

	[TestMethod]
	[DataRow("https://basemaps.cartocdn.com/light_all/{z}/{x}/{y}.png", 7.0)]
	[DataRow("https://server.arcgisonline.com/ArcGIS/rest/services/World_Imagery/MapServer/tile/{z}/{y}/{x}", 0.0)]
	[DataRow("https://tile.openstreetmap.org/{z}/{x}/{y}.png", 7.0)]
	[DataRow("https://a.tile-cyclosm.openstreetmap.fr/cyclosm/{z}/{x}/{y}.png", 7.0)]
	[DataRow("https://tiles.stadiamaps.com/tiles/outdoors/{z}/{x}/{y}.png", 0.0)]
	[DataRow("https://tiles.arcgis.com/tiles/mine/arcgis/rest/services/own/MapServer/tile/{z}/{y}/{x}", null)]
	[DataRow("https://notbasemaps.cartocdn.com.example.com/{z}/{x}/{y}.png", null)]
	public void ACustomUrlOfAKnownServer_KeepsItsCacheAndCreditRules(string url, double? days)
	{
		var sources = new MapSources(CustomUrlTemplate: url, CustomCreditBriefly: true);

		Assert.AreEqual(days is { } d ? TimeSpan.FromDays(d) : null, sources.CacheMaxAge(MapProviders.CustomId));
		Assert.AreEqual(days is null ? MapCreditRule.Briefly : MapCreditRule.WhileMapVisible, sources.CreditRule(MapProviders.CustomId));
	}

	[TestMethod]
	[DataRow("https://tile.openstreetmap.org/{z}/{x}/{y}.png", true)]
	[DataRow("https://a.tile-cyclosm.openstreetmap.fr/cyclosm/{z}/{x}/{y}.png", true)]
	[DataRow("https://a.tile.openstreetmap.fr/hot/{z}/{x}/{y}.png", true)]
	[DataRow("https://tiles.example.com/{z}/{x}/{y}.png", false)]
	public void OpenStreetMapsServers_AreNeverFetchedFrom_AsARoutesMapIsAPrefetch(string url, bool refused)
	{
		Assert.AreEqual(refused, new MapSources(CustomUrlTemplate: url).SetupProblem(MapProviders.CustomId) is not null);
	}

	[TestMethod]
	public void CacheMaxAge_TermsThatSayNothingAreNotPermission()
	{
		var sources = new MapSources();
		var unstated = TimeSpan.FromDays(MapTerms.UnstatedCacheDays);

		Assert.AreEqual(unstated, sources.CacheMaxAge(MapProviders.OpenTopoMapId));
		Assert.AreEqual(unstated, sources.CacheMaxAge(MapProviders.GugikId));
	}

	[TestMethod]
	public void CacheMaxAge_EveryBuiltInProviderHasAnExplicitRule()
	{
		foreach (MapProvider provider in MapProviders.BuiltIn)
		{
			TimeSpan? age = provider.Terms.CacheMaxAge;
			Assert.AreEqual(provider.Terms.Cache == MapCache.Allowed, age is null, provider.Id);
			Assert.AreEqual(provider.Terms.Cache == MapCache.Forbidden, age == TimeSpan.Zero, provider.Id);
		}
	}

	[TestMethod]
	public void EsriLabels_FollowTheSatelliteSelectionAndItsOwnKey()
	{
		var sources = new MapSources(new Dictionary<string, string> { [MapProviders.EsriKeyGroup] = " e &1 " });
		string? labels = sources.LabelsUrlTemplate(MapProviders.AutoSatelliteId);

		Assert.IsNotNull(labels);
		Assert.Contains("/arcgis/imagery/labels/static/tile/{hz}/{hy}/{hx}?token=e%20%261", labels);
		Assert.AreEqual(labels, sources.LabelsUrlTemplate(MapProviders.EsriImageryId));
		Assert.IsNull(sources.LabelsUrlTemplate(MapProviders.AutoSatelliteId, true));
		Assert.IsNull(sources.LabelsUrlTemplate(null), "the default map has its own names");
		Assert.AreEqual(labels, (sources with { ShowRouteIntroEsriLabels = true, ShowEsriLabels = false }).LabelsUrlTemplate(MapProviders.AutoSatelliteId, true));
		Assert.IsNull(sources.LabelsUrlTemplate(MapProviders.StreetsAutoId));
		Assert.IsNull(sources.LabelsUrlTemplate(MapProviders.MapTilerSatelliteId));
		Assert.IsNull(sources.LabelsUrlTemplate(MapProviders.CustomId));
		Assert.IsNull((sources with { ShowEsriLabels = false }).LabelsUrlTemplate(MapProviders.AutoSatelliteId));
		Assert.IsNull(sources.LabelsUrlTemplate(MapProviders.AutoSatelliteId, showLabels: false));
		Assert.AreEqual(labels, (sources with { ShowEsriLabels = false }).LabelsUrlTemplate(MapProviders.AutoSatelliteId, showLabels: true));
		Assert.IsNull(sources.LabelsUrlTemplate(MapProviders.MapTilerSatelliteId, showLabels: true));
		Assert.IsNull(new MapSources().LabelsUrlTemplate(MapProviders.EsriImageryId), "a keyed provider never requests labels without its key");
	}

	[TestMethod]
	public void EsriLabels_IncludeOnlyTheVisibleLayersInTheCredit()
	{
		var sources = new MapSources(new Dictionary<string, string> { [MapProviders.EsriKeyGroup] = "e" });
		string? hybrid = sources.Attribution(MapProviders.AutoSatelliteId);
		string? imagery = (sources with { ShowEsriLabels = false }).Attribution(MapProviders.AutoSatelliteId);

		Assert.IsNotNull(hybrid);
		Assert.IsNotNull(imagery);
		Assert.Contains("Earthstar Geographics", hybrid);
		Assert.Contains("TomTom", hybrid);
		Assert.Contains("© OpenStreetMap contributors", hybrid);
		Assert.Contains("Earthstar Geographics", imagery);
		Assert.DoesNotContain("TomTom", imagery!);
		Assert.DoesNotContain("TomTom", sources.Attribution(MapProviders.AutoSatelliteId, true)!);
		Assert.Contains("TomTom", (sources with { ShowRouteIntroEsriLabels = true }).Attribution(MapProviders.AutoSatelliteId, true)!);
	}

	[TestMethod]
	public void EsriLabels_AreOnForExistingSettingsAndRememberAnOptOut()
	{
		OverlaySettings settings = JsonSerializer.Deserialize<OverlaySettings>("{}")!;
		Assert.IsTrue(settings.ShowEsriMapLabels);
		Assert.IsTrue(MapSources.From(settings).ShowEsriLabels);
		Assert.IsFalse(settings.RouteIntroShowEsriMapLabels);
		Assert.IsFalse(MapSources.From(settings).ShowRouteIntroEsriLabels);

		OverlaySettings restored = JsonSerializer.Deserialize<OverlaySettings>(JsonSerializer.Serialize(settings with { ShowEsriMapLabels = false, RouteIntroShowEsriMapLabels = true }))!;
		Assert.IsFalse(restored.ShowEsriMapLabels);
		Assert.IsFalse(MapSources.From(restored).ShowEsriLabels);
		Assert.IsTrue(restored.RouteIntroShowEsriMapLabels);
		Assert.IsTrue(MapSources.From(restored).ShowRouteIntroEsriLabels);
	}

	[TestMethod]
	public async Task EsriLabels_ChangingEachSwitchInvalidatesOnlyItsOwnPreparedMap()
	{
		var sources = new MapSources(new Dictionary<string, string> { [MapProviders.EsriKeyGroup] = "e" });
		OverlayElement[] layout = [new MapWidgetElement { X = 0, Y = 0, Visible = true, MapProviderId = MapProviders.AutoSatelliteId }];
		using var renderer = new OverlayRenderer(1280, 720, 0, layout, [], mapSources: sources,
			routeIntro: RouteIntroSettings.From(new OverlaySettings(RouteIntroMapProvider: MapProviders.AutoSatelliteId)));

		await renderer.BuildMapMosaicAsync(ct: TestContext.CancellationToken);
		await renderer.BuildRouteIntroMosaicAsync(ct: TestContext.CancellationToken);
		Assert.IsFalse(renderer.NeedsMapPrepare(layout));
		Assert.IsFalse(renderer.NeedsRouteIntroPrepare());

		renderer.MapSources = sources with { ShowEsriLabels = false };
		Assert.IsTrue(renderer.NeedsMapPrepare(layout));
		Assert.IsFalse(renderer.NeedsRouteIntroPrepare());

		renderer.MapSources = sources with { ShowRouteIntroEsriLabels = true };
		Assert.IsFalse(renderer.NeedsMapPrepare(layout));
		Assert.IsTrue(renderer.NeedsRouteIntroPrepare());
	}

	[TestMethod]
	public async Task MapWidgets_ChangingOneWidgetsSourceInvalidatesThePreparedMaps_AndSameSourcesShareOne()
	{
		MapWidgetElement first = new() { X = 0, Y = 0, Visible = true, MapProviderId = MapProviders.MapTilerSatelliteId };
		MapWidgetElement second = new() { X = 100, Y = 0, Visible = true, MapProviderId = MapProviders.MapTilerSatelliteId };
		OverlayElement[] layout = [first, second];
		using var renderer = new OverlayRenderer(1280, 720, 0, layout, [], routeIntro: RouteIntroSettings.From(new OverlaySettings()));

		await renderer.BuildMapMosaicAsync(ct: TestContext.CancellationToken);
		Assert.IsFalse(renderer.NeedsMapPrepare(layout));

		OverlayElement[] changed = [first, second with { MapProviderId = MapProviders.GugikId }];
		Assert.IsTrue(renderer.NeedsMapPrepare(changed));

		OverlayElement[] zoomed = [first, second with { MapZoom = first.MapZoom + 1 }];
		Assert.IsTrue(renderer.NeedsMapPrepare(zoomed));

		OverlayElement[] hidden = [first, second with { Visible = false }];
		Assert.IsFalse(renderer.NeedsMapPrepare(hidden), "A hidden widget's own source isn't wanted - the other still shares the prepared one");
	}

	[TestMethod]
	public void EveryBuiltInCredit_BreaksItsLongLinesByHand()
	{
		// The credit is drawn line by line, never wrapped - a longer line runs across the frame (OverlayRenderer.DrawCredit).
		var sources = new MapSources(new Dictionary<string, string> { [MapProviders.EsriKeyGroup] = "key" });
		IEnumerable<string> credits = MapProviders.BuiltIn.Select(p => p.Attribution)
			.Append(sources.Attribution(MapProviders.EsriImageryId)!);

		foreach (string line in credits.SelectMany(c => c.Split('\n')))
			Assert.IsLessThanOrEqualTo(85, line.Length, line);
	}

	[TestMethod]
	public void EveryBuiltInProvider_LinksThePagesItsCreditStandsFor()
	{
		foreach (MapProvider provider in MapProviders.BuiltIn)
		{
			IReadOnlyList<MapCreditLink> links = MapProviders.CreditLinks(provider);

			Assert.IsNotEmpty(links, provider.Id);
			bool namesOsm = provider.Attribution.Contains("OpenStreetMap") || provider.Attribution.Contains("osm.org");
			if (namesOsm) Assert.IsTrue(links.Any(l => l.Url == "https://www.openstreetmap.org/copyright"), provider.Id);
		}
	}

	[TestMethod]
	public void EveryBuiltInProvider_HasItsTermsAndACredit()
	{
		foreach (MapProvider provider in MapProviders.BuiltIn)
		{
			Assert.IsFalse(string.IsNullOrWhiteSpace(provider.Attribution), provider.Id);
			Assert.StartsWith("https://", provider.Terms.TermsUrl, provider.Id);
			Assert.IsTrue(TilePlaceholders.All(provider.UrlTemplate.Contains) || HalfTilePlaceholders.All(provider.UrlTemplate.Contains),
				provider.Id);
			Assert.AreEqual(provider.NeedsApiKey, provider.UrlTemplate.Contains("{api_key}"), provider.Id);
		}
	}
}
