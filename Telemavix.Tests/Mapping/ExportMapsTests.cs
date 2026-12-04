using Telemavix.Core.Mapping;
using Telemavix.Core.Overlay;

namespace Telemavix.Tests.Mapping;

[TestClass]
public sealed class ExportMapsTests
{
	[TestMethod]
	[DataRow(MapUse.Allowed, MapUse.Allowed, MapUse.Allowed)]
	[DataRow(MapUse.Allowed, MapUse.NotStated, MapUse.NotStated)]
	[DataRow(MapUse.NotStated, MapUse.Allowed, MapUse.NotStated)]
	[DataRow(MapUse.PaidPlanOnly, MapUse.NotAllowed, MapUse.NotAllowed)]
	[DataRow(MapUse.NotAllowed, MapUse.PaidPlanOnly, MapUse.NotAllowed)]
	[DataRow(MapUse.PaidPlanOnly, MapUse.NotStated, MapUse.NotStated)]
	[DataRow(MapUse.NotStated, MapUse.NotAllowed, MapUse.NotAllowed)]
	[DataRow(MapUse.PaidPlanOnly, MapUse.Conditional, MapUse.PaidPlanOnly)]
	[DataRow(MapUse.Conditional, MapUse.PaidPlanOnly, MapUse.PaidPlanOnly)]
	[DataRow(MapUse.Allowed, MapUse.Conditional, MapUse.Conditional)]
	public void CommercialVideo_RequiresBothPermissions(MapUse commercial, MapUse video, MapUse expected)
	{
		var terms = new MapTerms(commercial, video, MapCreditRule.WhileMapVisible, "https://example.com/terms");

		Assert.AreEqual(expected, terms.CommercialVideo);
	}

	[TestMethod]
	[DataRow("opentopomap")]
	[DataRow("thunderforest-cycle")]
	[DataRow("thunderforest-outdoors")]
	[DataRow("thunderforest-landscape")]
	[DataRow("thunderforest-atlas")]
	[DataRow("thunderforest-transport")]
	[DataRow("thunderforest-transport-dark")]
	[DataRow("thunderforest-spinal-map")]
	[DataRow("thunderforest-pioneer")]
	[DataRow("thunderforest-mobile-atlas")]
	[DataRow("thunderforest-neighbourhood")]
	public void ShareAlikeMaps_ReportTheirVideoConditions(string providerId)
	{
		MapProvider provider = MapProviders.Get(providerId);

		Assert.AreEqual(providerId, provider.Id);
		Assert.IsTrue(provider.Terms.ShareAlike);
		Assert.AreEqual(MapUse.Conditional, provider.Terms.Video);
		Assert.AreEqual(MapUse.Allowed, provider.Terms.Commercial);
	}

	[TestMethod]
	public void NoVisibleMap_NoMaps()
	{
		OverlayElement[] layout = [new MapWidgetElement { X = 0, Y = 0, Visible = false }];

		Assert.IsEmpty(ExportMaps.Used(layout, new OverlaySettings(ShowRouteIntro: false)));
	}

	[TestMethod]
	public void VisibleMaps_AreResolvedAndDistinct()
	{
		OverlayElement[] layout =
		[
			new MapWidgetElement { X = 0, Y = 0, Visible = true, MapProviderId = MapProviders.GugikId },
			new MapWidgetElement { X = 0, Y = 0, Visible = true, MapProviderId = MapProviders.GugikId },
			new MapWidgetElement { X = 0, Y = 0, Visible = true, MapProviderId = null }
		];

		IReadOnlyList<ExportMap> maps = ExportMaps.Used(layout, new OverlaySettings(ShowRouteIntro: false));

		CollectionAssert.AreEqual(new[] { MapProviders.GugikId, MapProviders.EsriImageryId }, maps.Select(m => m.ProviderId).ToArray());
	}

	[TestMethod]
	public void EsriKey_ResolvesTheDefaultToTheKeyedService()
	{
		var settings = new OverlaySettings(ShowRouteIntro: false) { MapApiKeys = new Dictionary<string, string> { [MapProviders.EsriKeyGroup] = "key" } };

		ExportMap map = ExportMaps.Used([new MapWidgetElement { X = 0, Y = 0, Visible = true }], settings).Single();

		Assert.AreEqual(MapProviders.EsriImageryId, map.ProviderId);
	}

	[TestMethod]
	public void RouteIntro_AddsItsOwnProviderOnlyWhenOn()
	{
		var off = new OverlaySettings(ShowRouteIntro: false) { ShowRouteIntro = false, RouteIntroMapProvider = MapProviders.MapTilerSatelliteId };
		OverlaySettings on = off with { ShowRouteIntro = true };

		Assert.IsEmpty(ExportMaps.Used(null, off));
		Assert.AreEqual(MapProviders.MapTilerSatelliteId, ExportMaps.Used(null, on).Single().ProviderId);
	}

	[TestMethod]
	public void ATrackWithoutARecording_HasNoRouteIntroMap()
	{
		var settings = new OverlaySettings(ShowRouteIntro: true) { RouteIntroMapProvider = MapProviders.MapTilerSatelliteId };

		Assert.AreEqual(MapProviders.EsriImageryId, ExportMaps.Used(null, settings, true).Single().ProviderId);
	}

	[TestMethod]
	public void Notices_NameEveryMapNotPlainlyAllowedInAFilm()
	{
		OverlayElement[] layout =
		[
			new MapWidgetElement { X = 0, Y = 0, Visible = true, MapProviderId = MapProviders.GugikId },
			new MapWidgetElement { X = 0, Y = 0, Visible = true, MapProviderId = MapProviders.OpenTopoMapId },
			new MapWidgetElement { X = 0, Y = 0, Visible = true, MapProviderId = "carto-dark" },
			new MapWidgetElement { X = 0, Y = 0, Visible = true, MapProviderId = MapProviders.CustomId }
		];

		var settings = new OverlaySettings(ShowRouteIntro: false) { MapApiKeys = new Dictionary<string, string> { [MapProviders.CartoKeyGroup] = "c" } };

		IReadOnlyList<string> notices = ExportMaps.Notices(ExportMaps.Used(layout, settings));

		Assert.HasCount(3, notices);
		Assert.Contains(MapProviders.Get(MapProviders.OpenTopoMapId).Terms.TermsUrl, notices[0]);
		Assert.Contains(MapProviders.Get("carto-dark").Terms.TermsUrl, notices[1]);
	}

	[TestMethod]
	[DataRow(MapProviders.CustomId, "https://server.arcgisonline.com/ArcGIS/rest/services/World_Imagery/MapServer/tile/{z}/{y}/{x}", true)]
	[DataRow(MapProviders.CustomId, "https://tiles.example.com/{z}/{x}/{y}.png", false)]
	[DataRow(MapProviders.GugikId, null, false)]
	[DataRow("carto-dark", null, false)]
	[DataRow(MapProviders.AutoSatelliteId, null, false)]
	public void ARender_IsRefusedOnlyWithAMapWhoseTermsRuleOutAFilm(string providerId, string? customUrl, bool refused)
	{
		var settings = new OverlaySettings(ShowRouteIntro: false) { CustomMapUrlTemplate = customUrl };
		IReadOnlyList<ExportMap> maps = ExportMaps.Used([new MapWidgetElement { X = 0, Y = 0, Visible = true, MapProviderId = providerId }], settings);

		Assert.AreEqual(refused, ExportMaps.Refusal(maps) is not null);
	}

	[TestMethod]
	public void AMapThatCannotBeFetched_IsLeftOutOfARender_AndSaid()
	{
		OverlayElement[] layout =
		[
			new MapWidgetElement { X = 0, Y = 0, Visible = true },
			new MapWidgetElement { X = 0, Y = 0, Visible = true, MapProviderId = MapProviders.GugikId }
		];

		IReadOnlyList<OverlayElement> drawn = ExportMaps.Drawable(layout, new MapSources());

		Assert.AreEqual(MapProviders.GugikId, ((MapWidgetElement)drawn.Single()).MapProviderId);
		Assert.AreEqual(new MapSources().SetupProblem(null), ExportMaps.Notices(ExportMaps.Used(layout, new OverlaySettings(ShowRouteIntro: false))).Single());
	}

	[TestMethod]
	public void CustomSource_HasNoProviderTerms()
	{
		ExportMap map = ExportMaps.Used([new MapWidgetElement { X = 0, Y = 0, Visible = true, MapProviderId = MapProviders.CustomId }], new OverlaySettings(ShowRouteIntro: false)).Single();

		Assert.IsNull(map.Provider);
	}
}
