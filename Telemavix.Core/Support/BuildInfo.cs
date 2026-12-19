using System.Globalization;
using System.Reflection;

namespace Telemavix.Core;

/// <summary>
///     When (and from which commit) this build was made. The project stamps the assembly at compile time (BuildDate; the release
///     workflow passes BUILD_DATE). A file time is not used: on Android the assembly has no file.
///     Telemavix GPS has the same class and the same project stamp, keep them in step.
/// </summary>
public static class BuildInfo
{
	private static readonly Dictionary<string, string?> Metadata = typeof(BuildInfo).Assembly
		.GetCustomAttributes<AssemblyMetadataAttribute>()
		.ToDictionary(a => a.Key, a => a.Value);

	public static DateTime? BuiltAtUtc =>
		Metadata.TryGetValue("BuildDate", out string? stamp) &&
		DateTime.TryParse(stamp, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out DateTime date)
			? date
			: null;

	private static string? Informational => typeof(BuildInfo).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;

	/// <summary>The short hash of the commit: the SDK appends it to the informational version of any build from a git checkout ("0.1.0+a1b2c3d...").</summary>
	public static string? Commit { get; } = Informational?.Split('+') is [_, { Length: >= 7 } hash] ? hash[..7] : null;

	/// <summary>The version as shown to people: "v0.1.0 (a1b2c3d)".</summary>
	public static string Version { get; } = $"v{Informational?.Split('+')[0]}" + (Commit is null ? "" : $" ({Commit})");

	internal static string? BugSnagApiKey => Metadata.GetValueOrDefault("BugSnagApiKey");

	/// <summary>The date in the local time zone, with the commit when the build has one: "2026-10-23 14:05 (a1b2c3d)".</summary>
	public static string Describe()
	{
		string date = BuiltAtUtc?.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) ?? "?";
		return Commit is { } commit ? $"{date} ({commit})" : date;
	}
}
