using System.Security.Cryptography;
using System.Text;
using Telemavix.Core.Localization;
using Telemavix.Core.Logging;
using Telemavix.Core.Overlay;

namespace Telemavix.Core.Mapping;

/// <summary>
///     The map tiles on disk, one folder per URL template, and their removal. MapTileFetcher only stops reusing a tile that is
///     too old, and never looks at one nobody asks for again, so Sweep deletes by each server's terms: what is older than
///     MapTerms.CacheMaxAge, everything of a server whose terms forbid storing, and, where they say so (MapTerms.DeleteWhenUnused:
///     CARTO), everything fetched with a URL the settings no longer make (the key changed or was removed). Only while the program
///     runs: nothing can delete a file on a computer where it isn't started.
/// </summary>
public static class MapTileCache
{
	// In each server's folder: the host its tiles came from, so its terms are known after the key or the URL changes. Never the URL
	// itself, which carries the key.
	internal const string HostFileName = "host.txt";

	// For a folder written before HostFileName whose template the settings no longer make: its server can't be told, so it gets
	// the longest limit any of the terms sets (CARTO's 30 days).
	internal const int UnknownServerDays = 30;

	// Esri's public servers, which earlier versions had built in and could have stored tiles of: named here so those go at once.
	internal static readonly IReadOnlyList<string> RetiredTemplates =
	[
		"https://server.arcgisonline.com/ArcGIS/rest/services/World_Imagery/MapServer/tile/{z}/{y}/{x}",
		"https://server.arcgisonline.com/ArcGIS/rest/services/World_Street_Map/MapServer/tile/{z}/{y}/{x}",
		"https://server.arcgisonline.com/ArcGIS/rest/services/Reference/World_Transportation/MapServer/tile/{z}/{y}/{x}",
		"https://server.arcgisonline.com/ArcGIS/rest/services/Reference/World_Boundaries_and_Places/MapServer/tile/{z}/{y}/{x}"
	];

	private static readonly TimeSpan SweepInterval = TimeSpan.FromHours(6);
	private static readonly Lock HostGate = new();

	internal static readonly string Root = Path.Combine(
		Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Telemavix", "map-tiles");

	/// <summary>Sweeps now and every few hours for as long as the process lives (the GUI).</summary>
	public static void StartMaintenance()
	{
		_ = Task.Run(async () =>
		{
			using var timer = new PeriodicTimer(SweepInterval);
			do
			{
				Sweep();
			} while (await timer.WaitForNextTickAsync());
		});
	}

	public static void SweepInBackground()
	{
		_ = Task.Run(Sweep);
	}

	/// <summary>Never throws: a file that can't be deleted now is tried again next time.</summary>
	public static void Sweep()
	{
		try
		{
			int deleted = Sweep(Root, TemplatesOf(MapSources.From(OverlaySettingsStore.Load())), DateTime.UtcNow);
			if (deleted > 0) AppLogger.Info($"Map tile cache: {deleted} expired files deleted");
		}
		catch (Exception ex)
		{
			AppLogger.Warn(ex, CoreStrings.Map_CacheSweepFailed);
		}
	}

	/// <summary>Every URL template these settings can fetch tiles with: each provider whose key is set, the label layers and the custom server.</summary>
	internal static IReadOnlyList<string> TemplatesOf(MapSources sources)
	{
		List<string> templates = [];

		void Add(string template, string? group)
		{
			if (!template.Contains("{api_key}")) templates.Add(template);
			else if (sources.StoredApiKey(group) is { } key) templates.Add(template.Replace("{api_key}", Uri.EscapeDataString(key)));
			// A custom URL is used with an empty key too (SetupProblem stops it, but an earlier version may have stored its tiles).
			else if (group == MapSources.CustomKeyGroup) templates.Add(template.Replace("{api_key}", ""));
		}

		foreach (MapProvider provider in MapProviders.BuiltIn.Where(p => p.UrlTemplate is not (OpenFreeMap.LightTemplate or OpenFreeMap.DarkTemplate)))
			Add(provider.UrlTemplate, provider.KeyGroup);
		templates.Add(OpenFreeMap.TileTemplate);
		templates.AddRange(RetiredTemplates);
		Add(MapProviders.EsriImageryLabelsUrl, MapProviders.EsriKeyGroup);
		if (!string.IsNullOrWhiteSpace(sources.CustomUrlTemplate)) Add(sources.CustomUrlTemplate.Trim(), MapSources.CustomKeyGroup);
		return templates;
	}

	/// <summary>The folder's name for a template - two templates could otherwise collide on the same z/x/y path.</summary>
	internal static string ServerId(string urlTemplate)
	{
		return Convert.ToHexString(MD5.HashData(Encoding.UTF8.GetBytes(urlTemplate)))[..8];
	}

	internal static void NoteServer(string serverFolder, string urlTemplate)
	{
		if (HostOf(urlTemplate) is not { } host) return;

		string path = Path.Combine(serverFolder, HostFileName);
		// The first tiles of a new folder arrive together, and two writers can't move their files onto the same name at once.
		lock (HostGate)
		{
			if (!File.Exists(path)) AtomicFile.WriteAllText(path, host);
		}
	}

	/// <summary>Returns how many files were deleted.</summary>
	internal static int Sweep(string root, IReadOnlyList<string> currentTemplates, DateTime utcNow)
	{
		var folders = new DirectoryInfo(root);
		if (!folders.Exists) return 0;

		var current = currentTemplates.Distinct().ToDictionary(ServerId, StringComparer.OrdinalIgnoreCase);
		int deleted = 0;
		foreach (DirectoryInfo folder in folders.GetDirectories())
		{
			// Only the fetcher's own folders, and never through a link to somewhere else.
			if (!IsServerId(folder.Name) || folder.Attributes.HasFlag(FileAttributes.ReparsePoint)) continue;

			try
			{
				bool inUse = current.TryGetValue(folder.Name, out string? template);
				if (inUse) NoteServer(folder.FullName, template!);
				string? host = inUse ? HostOf(template!) : ReadHost(folder.FullName);
				TimeSpan? maxAge = TimeSpan.FromDays(UnknownServerDays);
				if (host is not null)
				{
					// A server the app knows nothing about (the user's own) is kept for good.
					MapTerms? terms = MapProviders.TermsForHost(host);
					maxAge = terms is { DeleteWhenUnused: true } && !inUse ? TimeSpan.Zero : terms?.CacheMaxAge;
				}

				if (maxAge is { } limit) deleted += DeleteOlder(folder, limit, utcNow);
			}
			catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
			{
				AppLogger.Warn(ex, CoreStrings.Map_CacheSweepFailed);
			}
		}

		return deleted;
	}

	internal static bool TryDelete(FileInfo file)
	{
		try
		{
			file.Delete();
			return true;
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
		{
			AppLogger.Warn(ex, CoreStrings.Map_CacheSweepFailed);
			return false;
		}
	}

	private static int DeleteOlder(DirectoryInfo folder, TimeSpan maxAge, DateTime utcNow)
	{
		var options = new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint, IgnoreInaccessible = true };
		string hostFile = Path.Combine(folder.FullName, HostFileName);
		int deleted = 0;
		foreach (FileInfo file in folder.GetFiles("*", options))
		{
			if (string.Equals(file.FullName, hostFile, StringComparison.OrdinalIgnoreCase)) continue;
			if ((maxAge == TimeSpan.Zero || file.LastWriteTimeUtc <= utcNow - maxAge) && TryDelete(file)) deleted++;
		}

		// Deepest first, so a parent is empty by the time it is looked at.
		foreach (DirectoryInfo child in folder.GetDirectories("*", options).OrderByDescending(d => d.FullName.Length))
		{
			if (!child.EnumerateFileSystemInfos().Any()) child.Delete();
		}

		if (folder.EnumerateFileSystemInfos().All(i => string.Equals(i.FullName, hostFile, StringComparison.OrdinalIgnoreCase)))
		{
			File.Delete(hostFile);
			folder.Delete();
		}

		return deleted;
	}

	private static bool IsServerId(string name)
	{
		return name.Length == 8 && name.All(char.IsAsciiHexDigit);
	}

	private static string? ReadHost(string serverFolder)
	{
		string path = Path.Combine(serverFolder, HostFileName);
		if (!File.Exists(path)) return null;

		string host = File.ReadAllText(path).Trim();
		return host.Length == 0 ? null : host;
	}

	private static string? HostOf(string urlTemplate)
	{
		return Uri.TryCreate(urlTemplate, UriKind.Absolute, out Uri? uri) && uri.Host.Length > 0 ? uri.Host : null;
	}
}
