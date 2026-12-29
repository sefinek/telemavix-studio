using System.Text;
using SkiaSharp;
using Telemavix.Core.Mapping;

namespace Telemavix.Tests.Mapping;

[TestClass]
public sealed class OpenFreeMapTests
{
	private readonly string _root = Path.Combine(Path.GetTempPath(), "telemavix-tests-" + Guid.NewGuid().ToString("N"));

	public TestContext TestContext { get; set; } = null!;

	[TestCleanup]
	public void Cleanup()
	{
		if (Directory.Exists(_root)) Directory.Delete(_root, true);
	}

	private static byte[] Varint(ulong value)
	{
		List<byte> bytes = [];
		for (; value >= 0x80; value >>= 7) bytes.Add((byte)(value | 0x80));
		bytes.Add((byte)value);
		return [.. bytes];
	}

	private static byte[] Field(int number, byte[] content)
	{
		return [(byte)(number << 3 | 2), .. Varint((ulong)content.Length), .. content];
	}

	private static byte[] Field(int number, string text)
	{
		return Field(number, Encoding.UTF8.GetBytes(text));
	}

	private static byte[] Geometry(params int[] values)
	{
		return Field(4, [.. values.SelectMany(v => Varint((ulong)v))]);
	}

	private static byte[] Layer(string name, string key, string value, int kind, byte[] geometry)
	{
		return Field(3, [.. Field(1, name), .. Field(2, [.. Field(2, [0, 0]), 3 << 3, (byte)kind, .. geometry]), .. Field(3, key), .. Field(4, Field(1, value)), 5 << 3, 0x80, 0x20]);
	}

	/// <summary>Water over the left half of the tile: the ring (0,0), (2048,0), (2048,4096), (0,4096).</summary>
	private static byte[] LeftHalfWater()
	{
		return Layer("water", "class", "lake", 3, Geometry(9, 0, 0, 26, 4096, 0, 0, 8192, 4095, 0, 15));
	}

	private void Store(int zoom, int x, int y, byte[] tile)
	{
		string folder = Path.Combine(_root, MapTileCache.ServerId(OpenFreeMap.TileTemplate), zoom.ToString(), x.ToString());
		Directory.CreateDirectory(folder);
		File.WriteAllBytes(Path.Combine(folder, $"{y}.pbf"), tile);
	}

	[TestMethod]
	public void Read_GivesTheWantedLayersOnly_AndRejectsATruncatedTile()
	{
		byte[] tile = Layer("transportation", "class", "path", 2, Geometry(9, 4, 4, 18, 0, 16, 16, 0));

		VectorLayer layer = MvtReader.Read(tile, new HashSet<string> { "transportation" })["transportation"];
		VectorFeature road = layer.Features.Single();

		Assert.AreEqual(4096, layer.Extent);
		Assert.AreEqual(GeometryKind.Line, road.Kind);
		Assert.AreEqual("path", road.Text("class"));
		CollectionAssert.AreEqual(new TilePoint[] { new(2, 2), new(2, 10), new(10, 10) }, road.Parts.Single());
		Assert.IsEmpty(MvtReader.Read(tile, new HashSet<string> { "water" }));
		Assert.ThrowsExactly<InvalidDataException>(() => MvtReader.Read(tile.AsSpan(0, tile.Length - 3), new HashSet<string> { "transportation" }));
	}

	[TestMethod]
	public void MapTiles_AreCutFromDataOneLevelLower_AndFromTheLastLevelPastIt()
	{
		Assert.AreEqual(new VectorTileWindow(new VectorTileId(9, 281, 166), 9, 2, 1, 0), VectorTileWindow.For(10, 563, 332));
		Assert.AreEqual(new VectorTileWindow(new VectorTileId(14, 10, 20), 17, 16, 3, 5), VectorTileWindow.For(18, 163, 325));
		Assert.AreEqual(new VectorTileWindow(new VectorTileId(0, 0, 0), 0, 1, 0, 0), VectorTileWindow.For(0, 0, 0));
	}

	[TestMethod]
	public async Task DrawAsync_DrawsACachedTilesQuarters_InTheColorsOfTheStyle()
	{
		Store(9, 281, 166, LeftHalfWater());
		OpenFreeMap light = OpenFreeMap.For(OpenFreeMap.LightTemplate, _root, TimeSpan.FromDays(7))!;
		OpenFreeMap dark = OpenFreeMap.For(OpenFreeMap.DarkTemplate, _root, TimeSpan.FromDays(7))!;

		using SKBitmap? left = await light.DrawAsync(10, 562, 332, TestContext.CancellationToken);
		using SKBitmap? right = await light.DrawAsync(10, 563, 332, TestContext.CancellationToken);
		using SKBitmap? leftDark = await dark.DrawAsync(10, 562, 332, TestContext.CancellationToken);

		Assert.AreEqual(VectorPalette.Light.Water, left!.GetPixel(128, 128));
		Assert.AreEqual(VectorPalette.Light.Land, right!.GetPixel(128, 128));
		Assert.AreEqual(VectorPalette.Dark.Water, leftDark!.GetPixel(128, 128));
	}

	[TestMethod]
	public async Task DrawLabels_WritesANameAcrossTheEdgeOfItsTile()
	{
		Store(9, 281, 166, Layer("waterway", "name", "Wisła", 2, Geometry(9, 0, 4096, 10, 8190, 0)));
		OpenFreeMap map = OpenFreeMap.For(OpenFreeMap.LightTemplate, _root, TimeSpan.FromDays(7))!;
		using var picture = new SKBitmap(512, 512);
		using var canvas = new SKCanvas(picture);
		canvas.Clear(SKColors.Red);

		using SKBitmap? left = await map.DrawAsync(10, 562, 333, TestContext.CancellationToken);
		using SKBitmap? right = await map.DrawAsync(10, 563, 333, TestContext.CancellationToken);
		map.DrawLabels(canvas, 562, 332);

		bool Written(int from, int to)
		{
			return Enumerable.Range(from, to - from).Any(x => Enumerable.Range(240, 32).Any(y => picture.GetPixel(x, y) != SKColors.Red));
		}

		Assert.IsTrue(Written(240, 256), "left of the edge");
		Assert.IsTrue(Written(256, 270), "right of the edge");
	}

	[TestMethod]
	public void Labels_LeaveOutTheLessImportantOneInTheWay()
	{
		using var picture = new SKBitmap(200, 60);
		using var canvas = new SKCanvas(picture);
		var city = new MapLabel(100, 30, "Wrocław", LabelKind.City, 0, 0, 0);

		LabelPainter.Draw(canvas, [city], VectorPalette.Light);
		byte[] alone = picture.Bytes;
		canvas.Clear();
		LabelPainter.Draw(canvas, [new MapLabel(104, 32, "Village", LabelKind.Village, 0, 0, 200), city], VectorPalette.Light);

		CollectionAssert.AreEqual(alone, picture.Bytes);
	}

	[TestMethod]
	public void Ordered_KeepsTheMapTilesOfOneDownloadTogether()
	{
		List<(int X, int Y)> tiles = [];
		for (int x = 100; x < 104; x++)
		for (int y = 200; y < 204; y++)
			tiles.Add((x, y));

		List<(int X, int Y)> ordered = OpenFreeMap.Ordered(tiles, 12);

		CollectionAssert.AreEquivalent(tiles, ordered);
		foreach ((int X, int Y)[] four in ordered.Chunk(4)) Assert.HasCount(1, four.Select(t => (t.X >> 1, t.Y >> 1)).Distinct());
	}

	[TestMethod]
	[DataRow("""{"tiles":["https://example.com/planet/1/{z}/{x}/{y}.pbf"]}""")]
	[DataRow("""{"tiles":[]}""")]
	[DataRow("""{"tiles":"no"}""")]
	[DataRow("[]")]
	[DataRow("<html>")]
	public void AddressFrom_RefusesAnythingButItsOwnTiles(string json)
	{
		Assert.ThrowsExactly<InvalidDataException>(() => OpenFreeMap.AddressFrom(Encoding.UTF8.GetBytes(json)));
	}

	[TestMethod]
	public void AddressFrom_ReadsTheCurrentAddress()
	{
		const string address = "https://tiles.openfreemap.org/planet/20261220_080001_pt/{z}/{x}/{y}.pbf";

		Assert.AreEqual(address, OpenFreeMap.AddressFrom(Encoding.UTF8.GetBytes($$"""{"tiles":["{{address}}"]}""")));
	}

	[TestMethod]
	public void BothStyles_AreBuiltIn_KeylessAndShareOneCacheFolder()
	{
		var sources = new MapSources();

		Assert.IsNotNull(OpenFreeMap.For(sources.UrlTemplate(MapProviders.OpenFreeMapId), _root, null));
		Assert.IsNotNull(OpenFreeMap.For(sources.UrlTemplate(MapProviders.OpenFreeMapDarkId), _root, null));
		Assert.IsNull(OpenFreeMap.For(sources.UrlTemplate(MapProviders.OpenTopoMapId), _root, null));
		Assert.IsNull(sources.SetupProblem(MapProviders.OpenFreeMapId));
		CollectionAssert.Contains(MapTileCache.TemplatesOf(sources).ToList(), OpenFreeMap.TileTemplate);
		Assert.AreEqual(TimeSpan.FromDays(MapTerms.UnstatedCacheDays), sources.CacheMaxAge(MapProviders.OpenFreeMapId));
	}

	[TestMethod]
	public void AName_InAScriptThatNeedsShaping_IsWrittenInItsLatinForm()
	{
		static VectorFeature Named(string name)
		{
			return new VectorFeature(GeometryKind.Point, [], new Dictionary<string, object> { ["name"] = name, ["name:latin"] = "Latin" });
		}

		Assert.AreEqual("Łódź", VectorLabels.NameOf(Named("Łódź")));
		Assert.AreEqual("東京", VectorLabels.NameOf(Named("東京")));
		Assert.AreEqual("Latin", VectorLabels.NameOf(Named("القاهرة")));
	}
}
