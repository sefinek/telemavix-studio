using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Telemavix.Core.Localization;
using Telemavix.Core.Mapping;
using Telemavix.Core.Overlay;

namespace Telemavix.Gui;

/// <summary>
///     Which tile server one map uses (a Map widget, the route overview card): the provider belongs to that map and is
///     reported through SelectionChanged; everything else - the API key, the custom server's URL, credit and its credit's
///     rule - is shared by every map, so it's written to the settings right here (SharedChanged) and shows up the same in
///     every picker. The list is MapProviders' - one for the whole app - and so are the terms shown for each (MapTerms).
/// </summary>
public sealed partial class MapSourcePicker : UserControl
{
	// What the two automatic picks resolve to, then styles too close to another one or of little use under a route. A map that
	// already has one chosen (an older preset) still shows it, see Load.
	internal static readonly HashSet<string> NotOffered =
	[
		MapProviders.EsriImageryId, MapProviders.EsriStreetsId, "thunderforest-landscape", "thunderforest-atlas", "thunderforest-transport-dark",
		"thunderforest-spinal-map", "thunderforest-pioneer", "thunderforest-mobile-atlas", "thunderforest-neighbourhood"
	];

	internal static readonly HashSet<string> SatelliteIds =
		[MapProviders.EsriImageryId, MapProviders.MapTilerSatelliteId, "maptiler-hybrid", MapProviders.GugikId];

	/// <summary>
	///     The list top to bottom: OpenFreeMap, which needs no key (its dark map is the default), Esri's two automatic picks, each saying which map it is (and that it still needs Esri's key),
	///     then the others under their headings, the custom server last. `own` is a provider the
	///     map already has chosen that the list no longer offers (NotOffered), kept so the box still shows it.
	/// </summary>
	private static List<object> BuildItems(MapSources sources, string? own)
	{
		string withoutKey = sources.ApiKey(MapProviders.EsriKeyGroup) is null ? Strings.MapSource_WithoutKey : "";
		List<object> items =
		[
			new ProviderOption(MapProviders.OpenFreeMapDarkId, string.Format(Strings.MapSource_Default, MapProviders.Get(MapProviders.OpenFreeMapDarkId).Name)),
			new ProviderOption(MapProviders.OpenFreeMapId, MapProviders.Get(MapProviders.OpenFreeMapId).Name),
			new ProviderOption(MapProviders.AutoSatelliteId, string.Format(Strings.MapSource_AutoSatellite, "Esri World Imagery" + withoutKey)),
			new ProviderOption(MapProviders.StreetsAutoId, string.Format(Strings.MapSource_AutoStreets, "Esri Navigation" + withoutKey))
		];

		MapProvider[] others = [.. MapProviders.BuiltIn.Where(p => p.Id is not (MapProviders.OpenFreeMapId or MapProviders.OpenFreeMapDarkId) && (!NotOffered.Contains(p.Id) || p.Id == own))];
		AddGroup(Strings.MapSource_GroupSatellite, others.Where(p => SatelliteIds.Contains(p.Id)));
		AddGroup(Strings.MapSource_GroupStreets, others.Where(p => !SatelliteIds.Contains(p.Id)));
		items.Add(Header(Strings.MapSource_GroupOther));
		items.Add(new ProviderOption(MapProviders.CustomId, Strings.MapSource_Custom));
		return items;

		void AddGroup(string title, IEnumerable<MapProvider> providers)
		{
			items.Add(Header(title));
			items.AddRange(providers.Select(p => new ProviderOption(p.Id, p.Name)));
		}
	}

	private static ComboBoxItem Header(string text)
	{
		return new ComboBoxItem { Content = text.ToUpperInvariant(), IsEnabled = false, FontSize = 11, FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 6, 0, 0) };
	}

	private bool _loading;
	private bool _perMapLabels;
	private bool? _showLabels;

	public bool IsRouteIntro { get; set; }

	/// <summary>
	///     Where the terms go when not in the picker itself: a wide place, so the facts stand side by side and only the map's
	///     description stays under the list (the welcome window). Set before Load.
	/// </summary>
	public Panel? TermsPanel
	{
		get;
		set
		{
			field = value;
			CompareButton.HorizontalAlignment = value is null ? HorizontalAlignment.Center : HorizontalAlignment.Stretch;
		}
	}

	public MapSourcePicker()
	{
		InitializeComponent();
		ApiKeyPageLink.Tag = (Action)OpenApiKeyPage;
	}

	/// <summary>The provider id, after the user picked another one.</summary>
	public event Action<string>? SelectionChanged;
	public event Action<bool>? LabelsChanged;

	/// <summary>A key or the custom server changed in the settings - the preview fetches again what it affects.</summary>
	public event Action? SharedChanged;

	public void Load(string? providerId, OverlaySettings settings, bool? showLabels = null, bool perMapLabels = false)
	{
		_loading = true;
		_perMapLabels = perMapLabels;
		_showLabels = showLabels;
		string shown = providerId ?? settings.DefaultMapProvider ?? MapProviders.DefaultId;
		ShowItems(settings, shown);
		CustomUrlBox.Text = settings.CustomMapUrlTemplate;
		CustomAttributionBox.Text = settings.CustomMapAttribution;
		CustomCreditBrieflyCheck.IsChecked = settings.CustomMapCreditBriefly;
		ShowSelected(settings);
		_loading = false;
		if (new MapSources(settings.MapApiKeys).StoredApiKey(MapProviders.EsriKeyGroup) is { } stored) _ = VerifyEsriKeyAsync(stored);
	}

	private void ShowItems(OverlaySettings settings, string selectedId)
	{
		List<object> items = BuildItems(CurrentSources(settings), NotOffered.Contains(selectedId) ? selectedId : null);
		ProviderCombo.ItemsSource = items;
		ProviderCombo.SelectedItem = items.OfType<ProviderOption>().FirstOrDefault(o => o.Id == selectedId) ?? items.OfType<ProviderOption>().First();
	}

	private string SelectedId => (ProviderCombo.SelectedItem as ProviderOption)?.Id ?? MapProviders.DefaultId;

	private MapSources CurrentSources(OverlaySettings settings)
	{
		return new MapSources(settings.MapApiKeys, CustomUrlBox.Text, CustomAttributionBox.Text, CustomCreditBrieflyCheck.IsChecked == true,
			ShowEsriLabels: settings.ShowEsriMapLabels, ShowRouteIntroEsriLabels: settings.RouteIntroShowEsriMapLabels,
			BulkPlanConfirmed: settings.ThunderforestBulkPlan);
	}

	private bool IsBestAvailable => SelectedId is MapProviders.AutoSatelliteId or MapProviders.StreetsAutoId;

	/// <summary>
	///     Top to bottom: what the pick means (a best-available one says what it uses now), whether that map may go in a film,
	///     then what it needs - the custom server's URL, a key.
	/// </summary>
	private void ShowSelected(OverlaySettings settings)
	{
		bool best = IsBestAvailable;
		bool custom = SelectedId == MapProviders.CustomId;
		MapSources sources = CurrentSources(settings);
		string? group = KeyGroupShown(sources);
		EsriLabelsSwitch.IsVisible = sources.SupportsLabels(SelectedId);
		bool loading = _loading;
		_loading = true;
		EsriLabelsSwitch.IsChecked = _showLabels ?? (IsRouteIntro ? settings.RouteIntroShowEsriMapLabels : settings.ShowEsriMapLabels);
		_loading = loading;

		AutoHint.IsVisible = best;
		AutoHint.Text = SelectedId == MapProviders.StreetsAutoId ? Strings.MapSource_AutoStreetsDescription : Strings.MapSource_AutoDescription;
		ShowStatus(sources, best, custom);

		CustomUrlLabel.IsVisible = custom;
		CustomUrlBox.IsVisible = custom;
		CustomUrlMissingHint.IsVisible = custom && string.IsNullOrWhiteSpace(CustomUrlBox.Text);

		ApiKeyHeader.IsVisible = group is not null;
		ApiKeyBox.IsVisible = group is not null;
		ApiKeyLabel.Text = group is not null && KeyGroupNames.TryGetValue(group, out string? owner)
			? string.Format(Strings.MapSource_KeyFor, owner)
			: Strings.MapSource_ApiKey;
		ApiKeyPageLink.IsVisible = group is not null && MapProviders.KeyPages.ContainsKey(group);
		// Esri's key gets the walk through its wizard; the others only their sign-up page, and the link says so.
		ApiKeyPageLink.Text = group == MapProviders.EsriKeyGroup ? Strings.MapSource_GetKeyShort
			: group is not null && KeyGroupNames.TryGetValue(group, out string? site) ? string.Format(Strings.MapSource_KeyPage, site) : "";
		ApiKeyBox.Text = sources.StoredApiKey(group);
		BulkPlanCheck.IsVisible = sources.TermsOf(SelectedId) is { PrefetchNeedsPlan: true };
		BulkPlanCheck.IsChecked = settings.ThunderforestBulkPlan;
		SharedHint.IsVisible = group is not null || custom;
		UpdateKeyValidation(group);

		CustomAttributionLabel.IsVisible = custom;
		CustomAttributionBox.IsVisible = custom;
		CustomCreditBrieflyCheck.IsVisible = custom;
	}

	private static readonly Dictionary<string, string> KeyGroupNames = new()
	{
		[MapProviders.EsriKeyGroup] = "Esri",
		[MapProviders.MapTilerKeyGroup] = "MapTiler",
		[MapProviders.ThunderforestKeyGroup] = "Thunderforest",
		[MapProviders.CartoKeyGroup] = "CARTO"
	};

	/// <summary>
	///     One card for the map really used: may it go in a film (the answer people pick a map by) and the link to the terms, then
	///     the rest of them as short facts (commercial use, the credit, saving tiles), then the description with what stands behind
	///     the facts: what's used now or the provider's own note, the cache rule, the credit's time. A custom server's terms are the user's.
	/// </summary>
	private void ShowStatus(MapSources sources, bool best, bool custom)
	{
		bool wide = TermsPanel is not null;
		Panel host = TermsPanel ?? StatusPanel;
		host.Children.Clear();
		StatusPanel.Children.Clear();
		if (custom)
		{
			return;
		}

		string resolved = sources.Resolve(SelectedId);
		MapProvider provider = MapProviders.Get(resolved);
		MapTerms terms = provider.Terms;

		(IBrush color, Geometry icon, string verdict) = terms.Video switch
		{
			MapUse.Allowed => (Palette.Success, Icons.Check, Strings.MapTerms_VideoAllowed),
			MapUse.NotAllowed => (Palette.Danger, Icons.Warning, Strings.MapTerms_VideoNotAllowed),
			MapUse.PaidPlanOnly => (Palette.Warning, Icons.Warning, Strings.MapTerms_VideoPaid),
			MapUse.Conditional => (Palette.Warning, Icons.Exclamation, Strings.MapTerms_VideoConditional),
			_ => (Palette.TextMuted, Icons.Info, Strings.MapTerms_VideoNotStated)
		};
		var headline = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = wide ? 12 : 8 };
		var verdictIcon = new IconView { Data = icon, Foreground = color, Width = 16, Height = 16, VerticalAlignment = VerticalAlignment.Center };
		headline.Children.Add(wide ? new Border { Classes = { "iconBadge" }, Child = verdictIcon } : verdictIcon);
		var verdictText = new TextBlock
		{
			Text = verdict, Foreground = wide && terms.Video == MapUse.NotStated ? Palette.TextPrimary : color, FontWeight = FontWeight.SemiBold,
			TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center
		};
		Grid.SetColumn(verdictText, 1);
		headline.Children.Add(verdictText);
		TextBlock termsLink = Link(Strings.MapTerms_ReadTerms, terms.TermsUrl);
		termsLink.VerticalAlignment = VerticalAlignment.Center;
		Grid.SetColumn(termsLink, 2);
		headline.Children.Add(termsLink);

		var panel = new StackPanel { Spacing = wide ? 14 : 8 };
		panel.Children.Add(headline);

		Grid facts = wide
			? new Grid { RowDefinitions = new RowDefinitions("Auto,Auto"), ColumnSpacing = 24, RowSpacing = 2 }
			: new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 12, RowSpacing = 3 };

		void Fact(string label, string value, IBrush? color = null)
		{
			var name = new TextBlock { Text = label, Classes = { "hint" } };
			var text = new TextBlock { Text = value, TextWrapping = TextWrapping.Wrap };
			if (color is not null) text.Foreground = color;
			if (wide)
			{
				int column = facts.ColumnDefinitions.Count;
				facts.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
				text.FontWeight = FontWeight.SemiBold;
				Grid.SetColumn(name, column);
				Grid.SetColumn(text, column);
				Grid.SetRow(text, 1);
			}
			else
			{
				int row = facts.RowDefinitions.Count;
				facts.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
				Grid.SetRow(name, row);
				Grid.SetRow(text, row);
				Grid.SetColumn(text, 1);
			}

			facts.Children.Add(name);
			facts.Children.Add(text);
		}

		Fact(Strings.MapTerms_Commercial, UseText(terms.Commercial), terms.Commercial switch
		{
			MapUse.Allowed => Palette.Success,
			MapUse.NotAllowed => Palette.Danger,
			MapUse.PaidPlanOnly or MapUse.Conditional => Palette.Warning,
			_ => null
		});
		Fact(Strings.MapTerms_Credit, terms.Credit == MapCreditRule.Briefly ? Strings.MapTerms_CreditBriefly : Strings.MapTerms_CreditWhileVisible);
		(string cache, IBrush? cacheColor) = terms.Cache switch
		{
			MapCache.Allowed => (Strings.MapTerms_CacheAllowed, Palette.Success),
			MapCache.Forbidden => (Strings.MapTerms_CacheForbidden, Palette.Danger),
			MapCache.Temporary => (Strings.MapTerms_CacheTemporary, Palette.Warning),
			_ => (Strings.MapTerms_CacheNotStated, null)
		};
		Fact(Strings.MapTerms_Cache, cache, cacheColor);
		if (terms.Region is { } region) Fact(Strings.MapTerms_Coverage, region.Name);
		panel.Children.Add(facts);

		var credits = new WrapPanel { ItemSpacing = 12, LineSpacing = 3 };
		foreach (MapCreditLink link in MapProviders.CreditLinks(provider)) credits.Children.Add(Link(link.Label, link.Url));
		panel.Children.Add(credits);

		StackPanel about = wide ? new StackPanel { Spacing = 8 } : panel;

		bool needsKey = best && sources.MissesApiKey(SelectedId);
		string? detail = best
			? needsKey ? Strings.MapSource_BestNoKey : string.Format(Strings.MapSource_BestUses, provider.Name)
			: terms.Note;
		if (detail is not null) about.Children.Add(Hint(detail));
		panel.Children.Add(Hint(CacheInfo(terms)));
		if (terms.Credit == MapCreditRule.Briefly) panel.Children.Add(Hint(Strings.MapTerms_CreditBrieflyInfo));
		if (terms.ShareAlike) panel.Children.Add(Hint(Strings.ExportNotice_ShareAlike));

		if (needsKey) about.Children.Add(Link(Strings.MapSource_GetEsriKey, MapProviders.KeyPages[MapProviders.EsriKeyGroup]));
		TextBlock disclaimer = Hint(Strings.MapTerms_Disclaimer);
		if (wide) disclaimer.Classes.Add("caption");
		panel.Children.Add(disclaimer);

		var card = new Border { Padding = wide ? new Thickness(16) : new Thickness(12, 10), Child = panel };
		card.Classes.Add("card");
		host.Children.Add(card);
		if (wide) StatusPanel.Children.Add(about);
	}

	/// <summary>Why the facts say what they say about the disk: the rule of the terms and what the app does because of it, with the days it keeps tiles for.</summary>
	private static string CacheInfo(MapTerms terms)
	{
		int days = (int)(terms.CacheMaxAge?.TotalDays ?? 0);
		return terms.Cache switch
		{
			MapCache.Allowed => Strings.MapTerms_CacheAllowedInfo,
			MapCache.Forbidden => Strings.MapTerms_CacheForbiddenInfo,
			MapCache.Temporary => Plural.Format(Strings.MapTerms_CacheTemporaryInfo, days),
			_ => Plural.Format(Strings.MapTerms_CacheNotStatedInfo, days)
		};
	}

	private static TextBlock Link(string text, string url)
	{
		Action open = () => AppUpdateFlow.OpenInBrowser(url);
		var link = new TextBlock { Text = text, Classes = { "link" }, HorizontalAlignment = HorizontalAlignment.Left, Tag = open };
		link.PointerPressed += (_, _) => open();
		return link;
	}

	private static TextBlock Hint(string text)
	{
		return new TextBlock { Text = text, Classes = { "hint" }, TextWrapping = TextWrapping.Wrap };
	}

	private static string UseText(MapUse use)
	{
		return ExportNotice.UseText(use);
	}

	// CARTO's own basemap keys follow a fixed "<id>_<id>_<n>_<24 hex chars>" shape.
	[GeneratedRegex(@"^[a-z0-9]+_[a-z0-9]+_\d+_[0-9a-f]{24}$", RegexOptions.IgnoreCase)]
	private static partial Regex CartoApiKeyPattern();

	/// <summary>
	///     A key the provider needs and nobody gave (nothing is fetched then - MapSources.MissesApiKey), or a soft hint for
	///     a key that doesn't look like a CARTO one (a render is still attempted - only CARTO's server
	///     really validates it). Not for the other providers: their keys have no published shape.
	/// </summary>
	private void UpdateKeyValidation(string? group)
	{
		string? key = ApiKeyBox.Text;
		ApiKeyMissingHint.IsVisible = group is not null && string.IsNullOrWhiteSpace(key);
		ApiKeyHint.IsVisible = group == MapProviders.CartoKeyGroup && !string.IsNullOrWhiteSpace(key) && !CartoApiKeyPattern().IsMatch(key.Trim());
		ApiKeyRejectedHint.IsVisible = MapKeyCheck.IsRejected(group, key);
	}

	private void OnProviderChanged(object? sender, SelectionChangedEventArgs e)
	{
		if (_loading || ProviderCombo.SelectedItem is null) return;

		ShowSelected(OverlaySettingsStore.Load());
		SelectionChanged?.Invoke(SelectedId);
	}

	private void OnCompareClick(object? sender, RoutedEventArgs e)
	{
		if (TopLevel.GetTopLevel(this) is not Window owner) return;

		var window = new MapComparisonWindow(CurrentSources(OverlaySettingsStore.Load()), SelectedId, PickProvider);
		_ = window.ShowDialog(owner);
	}

	private void PickProvider(string id)
	{
		if (ProviderCombo.ItemsSource is IEnumerable<object> items && items.OfType<ProviderOption>().FirstOrDefault(o => o.Id == id) is { } option)
			ProviderCombo.SelectedItem = option;
	}

	private void OnApiKeyPageClick(object? sender, PointerPressedEventArgs e)
	{
		OpenApiKeyPage();
	}

	private void OpenApiKeyPage()
	{
		if (KeyGroupShown(CurrentSources(OverlaySettingsStore.Load())) is not { } group) return;

		if (group == MapProviders.EsriKeyGroup) FlyoutBase.ShowAttachedFlyout(ApiKeyPageLink);
		else if (MapProviders.KeyPages.TryGetValue(group, out string? url)) AppUpdateFlow.OpenInBrowser(url);
	}

	private async void OnApiKeyLostFocus(object? sender, RoutedEventArgs e)
	{
		OverlaySettings settings = OverlaySettingsStore.Load();
		if (KeyGroupShown(CurrentSources(settings)) is not { } group) return;

		string key = ApiKeyBox.Text?.Trim() ?? "";
		// Leaving the box without a change saves nothing - a save makes the preview fetch its maps again.
		if (key == (settings.MapApiKeys?.GetValueOrDefault(group)?.Trim() ?? "")) return;

		Dictionary<string, string> keys = settings.MapApiKeys is { } existing ? new Dictionary<string, string>(existing) : [];
		if (key.Length == 0) keys.Remove(group);
		else keys[group] = key;

		// Another key may belong to another plan.
		bool planKey = group == MapProviders.ThunderforestKeyGroup || group == MapSources.CustomKeyGroup && NeedsBulkPlan(settings.CustomMapUrlTemplate);
		bool bulkPlan = settings.ThunderforestBulkPlan && !planKey;
		SaveShared(settings with { MapApiKeys = keys.Count == 0 ? null : keys, ThunderforestBulkPlan = bulkPlan });
		OverlaySettings saved = OverlaySettingsStore.Load();
		bool loading = _loading;
		_loading = true;
		ShowItems(saved, SelectedId);
		_loading = loading;
		ShowSelected(saved);
		if (group == MapProviders.EsriKeyGroup && key.Length > 0) await VerifyEsriKeyAsync(key);
	}

	/// <summary>
	///     Asks Esri about the key (once per run - MapKeyCheck) and, if it says no, redraws what a rejected key changes: the pick's
	///     label says it needs a key, and the preview prepares its maps again.
	/// </summary>
	private async Task VerifyEsriKeyAsync(string key)
	{
		if (await MapKeyCheck.CheckEsriAsync(key) != MapKeyVerdict.Rejected || ApiKeyBox.Text?.Trim() != key) return;

		OverlaySettings settings = OverlaySettingsStore.Load();
		bool loading = _loading;
		_loading = true;
		ShowItems(settings, SelectedId);
		_loading = loading;
		ShowSelected(settings);
		SharedChanged?.Invoke();
		if (TopLevel.GetTopLevel(this) is Window owner) await MapKeyNotice.ShowAsync(owner, key);
	}

	// The automatic picks take Esri's key.
	private string? KeyGroupShown(MapSources sources)
	{
		return SelectedId is MapProviders.AutoSatelliteId or MapProviders.StreetsAutoId ? MapProviders.EsriKeyGroup : sources.KeyGroupOf(SelectedId);
	}

	private void OnCustomUrlLostFocus(object? sender, RoutedEventArgs e)
	{
		OverlaySettings settings = OverlaySettingsStore.Load();
		string? url = string.IsNullOrWhiteSpace(CustomUrlBox.Text) ? null : CustomUrlBox.Text.Trim();
		// The confirmation was given for the server the address named then.
		bool planServer = url != settings.CustomMapUrlTemplate && (NeedsBulkPlan(url) || NeedsBulkPlan(settings.CustomMapUrlTemplate));
		SaveShared(settings with { CustomMapUrlTemplate = url, ThunderforestBulkPlan = settings.ThunderforestBulkPlan && !planServer });
		ShowSelected(OverlaySettingsStore.Load());
	}

	private void OnCustomAttributionLostFocus(object? sender, RoutedEventArgs e)
	{
		string? text = string.IsNullOrWhiteSpace(CustomAttributionBox.Text) ? null : CustomAttributionBox.Text.Trim();
		SaveShared(OverlaySettingsStore.Load() with { CustomMapAttribution = text });
	}

	private void OnEsriLabelsChanged(object? sender, RoutedEventArgs e)
	{
		if (_loading) return;
		OverlaySettings settings = OverlaySettingsStore.Load();
		bool showLabels = EsriLabelsSwitch.IsChecked == true;
		if (_perMapLabels)
		{
			_showLabels = showLabels;
			LabelsChanged?.Invoke(showLabels);
			return;
		}

		SaveShared(IsRouteIntro
			? settings with { RouteIntroShowEsriMapLabels = showLabels }
			: settings with { ShowEsriMapLabels = showLabels });
	}

	private void OnBulkPlanClick(object? sender, RoutedEventArgs e)
	{
		SaveShared(OverlaySettingsStore.Load() with { ThunderforestBulkPlan = BulkPlanCheck.IsChecked == true });
		ShowSelected(OverlaySettingsStore.Load());
	}

	private void OnCustomCreditBrieflyClick(object? sender, RoutedEventArgs e)
	{
		SaveShared(OverlaySettingsStore.Load() with { CustomMapCreditBriefly = CustomCreditBrieflyCheck.IsChecked == true });
	}

	private static bool NeedsBulkPlan(string? customUrl)
	{
		return new MapSources(CustomUrlTemplate: customUrl).TermsOf(MapProviders.CustomId) is { PrefetchNeedsPlan: true };
	}

	private void SaveShared(OverlaySettings settings)
	{
		if (settings == OverlaySettingsStore.Load()) return;

		OverlaySettingsStore.Save(settings);
		// A changed or removed key may end the use of a server whose cached tiles must then go (MapTerms.DeleteWhenUnused).
		MapTileCache.SweepInBackground();
		SharedChanged?.Invoke();
	}

	private sealed record ProviderOption(string Id, string Name)
	{
		public override string ToString()
		{
			return Name;
		}
	}
}
