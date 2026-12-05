using SkiaSharp;
using Telemavix.Core.Mapping;

namespace Telemavix.Tests.Mapping;

/// <summary>Always on a folder of its own in the temp directory, never the user's cache.</summary>
[TestClass]
public sealed class MapTileCacheTests
{
	private static readonly DateTime Now = new(2026, 12, 4, 12, 0, 0, DateTimeKind.Utc);

	private string _root = null!;

	public TestContext TestContext { get; set; } = null!;

	[TestInitialize]
	public void CreateRoot()
	{
		_root = Directory.CreateTempSubdirectory("telemavix-tiles-").FullName;
	}

	[TestCleanup]
	public void DeleteRoot()
	{
		Directory.Delete(_root, true);
	}

	private static MapSources Carto(string key)
	{
		return new MapSources(new Dictionary<string, string> { [MapProviders.CartoKeyGroup] = key });
	}

	private static string TemplateOf(MapSources sources, string providerId)
	{
		return sources.UrlTemplate(providerId);
	}

	private string Tile(string template, int ageDays, int y = 1)
	{
		string path = MapTileFetcher.CachePath(Path.Combine(_root, MapTileCache.ServerId(template)), 3, 2, y);
		Directory.CreateDirectory(Path.GetDirectoryName(path)!);
		using var bitmap = new SKBitmap(4, 4);
		using SKData png = bitmap.Encode(SKEncodedImageFormat.Png, 100);
		File.WriteAllBytes(path, png.ToArray());
		File.SetLastWriteTimeUtc(path, Now.AddDays(-ageDays));
		return path;
	}

	private int Sweep(MapSources sources)
	{
		return MapTileCache.Sweep(_root, MapTileCache.TemplatesOf(sources), Now);
	}

	[TestMethod]
	public void CartoTiles_AreDeletedWhenTooOld_AndAllOfThemOnceTheKeyIsGone()
	{
		MapSources sources = Carto("first");
		string template = TemplateOf(sources, "carto-dark");
		string fresh = Tile(template, 6), old = Tile(template, 8, 2);

		Assert.AreEqual(1, Sweep(sources));
		Assert.IsTrue(File.Exists(fresh));
		Assert.IsFalse(File.Exists(old));
		string host = Path.Combine(_root, MapTileCache.ServerId(template), MapTileCache.HostFileName);
		Assert.AreEqual("basemaps.cartocdn.com", File.ReadAllText(host), "the host only - the template carries the key");

		Assert.AreEqual(1, Sweep(Carto("second")));
		Assert.IsEmpty(Directory.GetDirectories(_root));
	}

	[TestMethod]
	public void AFolderFromBeforeTheHostWasNoted_OfATemplateNoLongerMade_GetsTheLongestLimit()
	{
		string template = TemplateOf(Carto("forgotten"), "carto-voyager");
		string kept = Tile(template, MapTileCache.UnknownServerDays - 1), gone = Tile(template, MapTileCache.UnknownServerDays + 1, 2);

		Assert.AreEqual(1, Sweep(new MapSources()));
		Assert.IsTrue(File.Exists(kept));
		Assert.IsFalse(File.Exists(gone));
	}

	[TestMethod]
	public void EsriTiles_StoredByAnEarlierVersion_GoAtOnce_LabelLayersIncluded()
	{
		var sources = new MapSources(new Dictionary<string, string> { [MapProviders.EsriKeyGroup] = "e" });
		string[] templates =
		[
			.. MapTileCache.RetiredTemplates, TemplateOf(sources, MapProviders.EsriImageryId),
			.. MapLabelLayers.Split(sources.LabelsUrlTemplate(MapProviders.EsriImageryId))
		];
		string[] tiles = [.. templates.Select(t => Tile(t, 0))];

		Assert.AreEqual(6, Sweep(sources));
		Assert.IsFalse(tiles.Any(File.Exists));
	}

	[TestMethod]
	public void UnlimitedCaches_StayAfterAChangeOfKeyOrServer()
	{
		var sources = new MapSources(new Dictionary<string, string> { [MapProviders.ThunderforestKeyGroup] = "t" }, "https://tiles.example.com/{z}/{x}/{y}.png", BulkPlanConfirmed: true);
		string thunderforest = Tile(TemplateOf(sources, "thunderforest-cycle"), 400);
		string custom = Tile(TemplateOf(sources, MapProviders.CustomId), 400);
		Assert.AreEqual(0, Sweep(sources));

		Assert.AreEqual(0, Sweep(new MapSources()), "both hosts were noted by the first sweep");
		Assert.IsTrue(File.Exists(thunderforest));
		Assert.IsTrue(File.Exists(custom));
	}

	[TestMethod]
	public void ACustomUrlOfCarto_FollowsCartosRules()
	{
		var sources = new MapSources(CustomUrlTemplate: "https://a.basemaps.cartocdn.com/light_all/{z}/{x}/{y}.png?key=k");
		string tile = Tile(TemplateOf(sources, MapProviders.CustomId), 8);

		Assert.AreEqual(1, Sweep(sources));
		Assert.IsFalse(File.Exists(tile));
	}

	[TestMethod]
	public void TheFirstTilesOfANewFolder_NoteItsServerTogether()
	{
		for (int run = 0; run < 100; run++)
		{
			string folder = Directory.CreateDirectory(Path.Combine(_root, run.ToString())).FullName;

			Parallel.For(0, 8, _ => MapTileCache.NoteServer(folder, "https://tiles.example.com/{z}/{x}/{y}.png"));

			Assert.AreEqual("tiles.example.com", File.ReadAllText(Path.Combine(folder, MapTileCache.HostFileName)));
		}
	}

	[TestMethod]
	public void FoldersThatAreNotTheFetchers_AreLeftAlone()
	{
		string other = Path.Combine(_root, "notes", "keep.txt");
		Directory.CreateDirectory(Path.GetDirectoryName(other)!);
		File.WriteAllText(other, "x");
		File.SetLastWriteTimeUtc(other, Now.AddYears(-1));

		Assert.AreEqual(0, Sweep(new MapSources()));
		Assert.IsTrue(File.Exists(other));
	}

	// "not-a-url" fails before any request, so these never touch the network.
	[TestMethod]
	[DataRow(1, 7, true)]
	[DataRow(8, 7, false)]
	[DataRow(0, 0, false)]
	public async Task Fetch_DeletesATileItMayNotUseAnyMore_EvenWhenTheDownloadFails(int ageDays, int maxDays, bool kept)
	{
		string path = Tile("not-a-url", 0, 2);
		File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddDays(-ageDays));

		using SKBitmap? bitmap = await MapTileFetcher.FetchAsync(_root, "not-a-url", 3, 2, 2, TimeSpan.FromDays(maxDays), TestContext.CancellationToken);

		Assert.AreEqual(kept, bitmap is not null);
		Assert.AreEqual(kept, File.Exists(path));
	}
}
