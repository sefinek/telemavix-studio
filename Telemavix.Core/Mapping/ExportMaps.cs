using Telemavix.Core.Localization;
using Telemavix.Core.Overlay;

namespace Telemavix.Core.Mapping;

/// <summary>
///     A tile source an export draws: the built-in provider, null for the user's own server. Terms are the provider's or a known
///     custom server's (null: unknown to the app). Problem: why it can't be fetched at all, so nothing of it gets into the film.
/// </summary>
public sealed record ExportMap(string ProviderId, string Name, MapProvider? Provider, MapTerms? Terms = null, string? Problem = null);

/// <summary>Which map sources a render really draws - what the export rights notice lists, never guessed from a preset's name.</summary>
public static class ExportMaps
{
	/// <summary>
	///     The distinct sources of every visible Map widget and, with the route overview on, its card, resolved as the renderer
	///     resolves them (MapSources.Resolve). Whether a widget is hidden for lack of a GPS fix isn't known here, so a source
	///     may be listed that the finished film doesn't show.
	/// </summary>
	public static IReadOnlyList<ExportMap> Used(IEnumerable<OverlayElement>? layout, OverlaySettings settings, bool trackBackdrop = false)
	{
		var sources = MapSources.From(settings);
		List<string?> ids = [.. (layout ?? []).OfType<MapWidgetElement>().Where(m => m.Visible).Select(m => m.MapProviderId)];
		// A track without a recording has no route overview card (TrackRenderJob).
		if (settings.ShowRouteIntro && !trackBackdrop) ids.Add(settings.RouteIntroMapProvider);
		if (trackBackdrop) ids.Add(TrackMapSettings.From(settings).ProviderId);

		return
		[
			.. ids.Select(sources.Resolve).Distinct()
				.Select(id => new ExportMap(id, sources.NameOf(id), id == MapProviders.CustomId ? null : MapProviders.Get(id), sources.TermsOf(id),
					sources.SetupProblem(id)))
		];
	}

	/// <summary>The sources of a saved project as a render of it would draw them.</summary>
	public static IReadOnlyList<ExportMap> Used(OverlayProject project, OverlaySettings current, IReadOnlyList<SettingsPreset> presets)
	{
		OverlaySettings settings = ProjectRender.SettingsFor(project, current, presets);
		return Used(project.Preset is { } preset ? OverlayLayers.Drawn(preset.Elements, preset.Layers) : null, settings);
	}

	/// <summary>The maps whose terms rule out a published film: a render drawing one is refused (RenderJob, TrackRenderJob), the preview isn't.</summary>
	public static IReadOnlyList<ExportMap> Blocked(IEnumerable<ExportMap> maps)
	{
		return [.. maps.Where(m => m is { Problem: null, Terms.Video: MapUse.NotAllowed })];
	}

	/// <summary>Why a render with these maps is refused, or null when it may go on.</summary>
	public static string? Refusal(IEnumerable<ExportMap> maps)
	{
		IReadOnlyList<ExportMap> blocked = Blocked(maps);
		return blocked.Count == 0 ? null : string.Format(CoreStrings.Map_ExportRefused, string.Join(", ", blocked.Select(m => m.Name)));
	}

	/// <summary>
	///     The layout a render draws: without the Map widgets whose map can't be fetched at all (no key, no custom URL), so the film
	///     doesn't get a "map unavailable" placeholder. The preview keeps them.
	/// </summary>
	public static IReadOnlyList<OverlayElement> Drawable(IReadOnlyList<OverlayElement> layout, MapSources sources)
	{
		return [.. layout.Where(e => e is not MapWidgetElement map || sources.SetupProblem(map.MapProviderId) is null)];
	}

	/// <summary>
	///     What a render's log says about its maps, so the command line and the queue say what the GUI's rights notice does: why a map
	///     is left out, or that its use in a film needs a look; nothing for a map allowed without conditions. Last, OsmDescription.
	/// </summary>
	public static IReadOnlyList<string> Notices(IReadOnlyList<ExportMap> maps)
	{
		List<string> notices = [];
		foreach (ExportMap map in maps)
		{
			if (map.Problem is { } problem) notices.Add(problem);
			else if (map.Terms?.Video == MapUse.NotAllowed) notices.Add(string.Format(CoreStrings.Map_ExportNotAllowed, map.Name, map.Terms.TermsUrl));
			else if (map.Provider is null) notices.Add(string.Format(CoreStrings.Map_ExportCustom, map.Name));
			else if (map.Terms!.Video != MapUse.Allowed) notices.Add(string.Format(CoreStrings.Map_ExportCheckTerms, map.Name, map.Terms.TermsUrl));
		}

		if (OsmDescription(maps) is { } description) notices.Add(description);
		return notices;
	}

	/// <summary>
	///     What OpenStreetMap's attribution guidelines ask of a film besides the credit on the map: its address in the description or
	///     the end credits. Null when no map drawn is known to show its data.
	/// </summary>
	public static string? OsmDescription(IEnumerable<ExportMap> maps)
	{
		string names = string.Join(", ", maps.Where(m => m is { Problem: null, Provider.ShowsOsmData: true }).Select(m => m.Name));
		return names.Length == 0 ? null : string.Format(CoreStrings.Map_ExportOsmDescription, names);
	}

	public static IReadOnlyList<ExportMap> Merge(IEnumerable<IReadOnlyList<ExportMap>> lists)
	{
		return [.. lists.SelectMany(l => l).DistinctBy(m => m.ProviderId)];
	}
}
