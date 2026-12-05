using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Telemavix.Core.Mapping;

namespace Telemavix.Tests.Mapping;

[TestClass]
public sealed class MapProviderRulesTests
{
	private sealed class Answer(CacheControlHeaderValue? control) : HttpMessageHandler
	{
		protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
		{
			var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent([1]) };
			response.Headers.CacheControl = control;
			return Task.FromResult(response);
		}
	}

	private static async Task<TimeSpan?> LifetimeOf(CacheControlHeaderValue? control)
	{
		using var http = new HttpClient(new Answer(control));
		return (await new MapTileHttpClient(http).GetAsync("https://tiles.example/1", CancellationToken.None)).Lifetime;
	}

	[TestMethod]
	public async Task TheServersHeaders_SayHowLongATileMayBeReused()
	{
		Assert.IsNull(await LifetimeOf(null));
		Assert.AreEqual(TimeSpan.FromHours(4), await LifetimeOf(new CacheControlHeaderValue { MaxAge = TimeSpan.FromHours(4) }));
		Assert.AreEqual(TimeSpan.Zero, await LifetimeOf(new CacheControlHeaderValue { NoStore = true }));
	}

	[TestMethod]
	public void AShorterLife_DatesTheFileBack_ALongerOneDoesNot()
	{
		string path = Path.GetTempFileName();
		try
		{
			var now = new DateTime(2026, 12, 5, 12, 0, 0, DateTimeKind.Utc);
			File.SetLastWriteTimeUtc(path, now);

			MapTileFetcher.ShortenLife(path, TimeSpan.FromDays(7), TimeSpan.FromDays(30), now);
			Assert.AreEqual(now, File.GetLastWriteTimeUtc(path));

			MapTileFetcher.ShortenLife(path, TimeSpan.FromDays(7), TimeSpan.FromDays(1), now);
			Assert.AreEqual(now.AddDays(-6), File.GetLastWriteTimeUtc(path));
		}
		finally
		{
			File.Delete(path);
		}
	}

	[TestMethod]
	public void EsriStaticTiles_AreCreditedWithWhatTheirServiceNames()
	{
		var sources = new MapSources(new Dictionary<string, string> { [MapProviders.EsriKeyGroup] = "k" });

		Assert.AreEqual("https://static-map-tiles-api.arcgis.com/arcgis/rest/services/static-basemap-tiles-service/v1/arcgis/navigation/static?token=k",
			EsriAttribution.ServiceUrl(sources.UrlTemplate(MapProviders.EsriStreetsId)));
		Assert.IsNull(EsriAttribution.ServiceUrl(sources.UrlTemplate(MapProviders.EsriImageryId)));

		IReadOnlyList<string> names = EsriAttribution.ParseServiceSources(Encoding.UTF8.GetBytes("""{"copyrightText":"Esri, Somebody, and the GIS User Community"}"""));

		CollectionAssert.AreEqual(new[] { "Esri", "Somebody" }, names.ToArray());
		Assert.AreEqual("Powered by Esri | Esri, Somebody, and the GIS User Community", sources.Attribution(MapProviders.EsriStreetsId, data: new MapDataCredit(StreetSources: names)));
		Assert.IsEmpty(EsriAttribution.ParseServiceSources(Encoding.UTF8.GetBytes("{}")));
	}
}
