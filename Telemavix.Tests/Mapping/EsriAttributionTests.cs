using System.Text;
using Telemavix.Core.Mapping;

namespace Telemavix.Tests.Mapping;

/// <summary>On a made-up list in the real one's shape - never fetched.</summary>
[TestClass]
public sealed class EsriAttributionTests
{
	private static readonly IReadOnlyList<EsriAttribution.Contributor> List = EsriAttribution.Parse(Encoding.UTF8.GetBytes(
		"""
		{"contributors":[
		  {"attribution":"World","coverageAreas":[{"zoomMin":0,"zoomMax":13,"score":50,"bbox":[-85,-180,85,180]}]},
		  {"attribution":"Town","coverageAreas":[{"zoomMin":12,"zoomMax":23,"score":100,"bbox":[53.0,16.0,53.5,17.0]}]},
		  {"attribution":"Elsewhere","coverageAreas":[{"zoomMin":0,"zoomMax":23,"score":100,"bbox":[10,10,11,11]}]}
		]}
		"""));

	private static readonly GeoBounds Here = new(53.2, 53.3, 16.4, 16.5);

	[TestMethod]
	public void SourcesAreTheAreasThatReachTheMapAtItsZoom_BestFirst()
	{
		CollectionAssert.AreEqual(new[] { "World" }, EsriAttribution.SourcesIn(List, Here, 10).ToArray());
		CollectionAssert.AreEqual(new[] { "Town", "World" }, EsriAttribution.SourcesIn(List, Here, 12).ToArray());
		CollectionAssert.AreEqual(new[] { "Town" }, EsriAttribution.SourcesIn(List, Here, 18).ToArray());
	}

	[TestMethod]
	public void TheCredit_NamesThemInLinesTheRendererCanDraw()
	{
		string[] many = [.. Enumerable.Range(1, 30).Select(i => $"Contributor {i}")];

		string credit = EsriAttribution.Compose(many, true, true);

		Assert.StartsWith("Powered by Esri | Esri, Contributor 1,", credit);
		Assert.Contains("TomTom", credit);
		Assert.EndsWith("GIS User Community", credit.Replace('\n', ' '));
		foreach (string line in credit.Split('\n')) Assert.IsLessThanOrEqualTo(85, line.Length, line);
		Assert.StartsWith("Source: Esri, Town", EsriAttribution.Compose(["Town"], false, false));
	}

	[TestMethod]
	public void AMapsTilesReplaceTheBuiltInCredit()
	{
		var sources = new MapSources(new Dictionary<string, string> { [MapProviders.EsriKeyGroup] = "k" }, ShowEsriLabels: false);

		Assert.Contains("Town", sources.Attribution(MapProviders.AutoSatelliteId, data: new MapDataCredit(["Town"]))!);
		Assert.EndsWith("data retrieved 2026-12-04", sources.Attribution(MapProviders.GugikId, data: new MapDataCredit(Retrieved: new DateOnly(2026, 12, 4)))!);
		Assert.DoesNotContain("retrieved", sources.Attribution(MapProviders.GugikId)!);
		Assert.DoesNotContain("retrieved", sources.Attribution("carto-dark", data: new MapDataCredit(Retrieved: new DateOnly(2026, 12, 4)))!);
	}

	[TestMethod]
	public void OnlyWorldImageryTilesAskForTheList()
	{
		Assert.IsTrue(EsriAttribution.Covers(new MapSources(new Dictionary<string, string> { [MapProviders.EsriKeyGroup] = "k" }).UrlTemplate(MapProviders.AutoSatelliteId)));
		Assert.IsFalse(EsriAttribution.Covers(MapTileCache.RetiredTemplates[0]), "not built in any more");
		Assert.IsFalse(EsriAttribution.Covers(MapProviders.Get(MapProviders.EsriStreetsId).UrlTemplate));
		Assert.IsFalse(EsriAttribution.Covers("https://tiles.example.com/World_Imagery/MapServer/tile/{z}/{y}/{x}"));
	}

	[TestMethod]
	public void ABlockOfTilesCoversItsArea()
	{
		GeoBounds world = WebMercator.TileBounds(1, 0, 0, 1, 1);

		Assert.AreEqual(-180, world.MinLon, 1e-9);
		Assert.AreEqual(180, world.MaxLon, 1e-9);
		Assert.AreEqual(85.0511, world.MaxLat, 1e-3);
		Assert.AreEqual(-85.0511, world.MinLat, 1e-3);
	}
}
