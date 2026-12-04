using System.Text;
using System.Text.Json;
using System.Xml.Linq;

namespace Telemavix.Build;

/// <summary>
///     Puts the third-party notices into a published folder: THIRD-PARTY-NOTICES.txt and licenses/. The list is read from the
///     folder's own *.deps.json, so it is what this package really carries (the runtime of a self-contained one included).
///     A package's own license and notice files are copied; one that ships none gets the standard text of the license its
///     nuspec names, from Telemavix.Build/Licenses. Anything that can't be accounted for fails the build.
/// </summary>
internal static class ThirdPartyNotices
{
	private const string NoticesFile = "THIRD-PARTY-NOTICES.txt";
	private const string LicensesFolder = "licenses";

	// What a package carries under a license its nuspec doesn't name: the file in Telemavix.Build/Licenses and what it covers.
	private static readonly (string Package, string File, string What)[] Bundled =
	[
		("Avalonia.Fonts.Inter", "Inter-OFL-1.1.txt", "The Inter font family (SIL Open Font License 1.1)"),
		("ppy.SDL3-CS", "SDL-zlib.txt", "The SDL native library (zlib license)")
	];

	/// <summary>`texts` is Telemavix.Build/Licenses.</summary>
	public static void Write(string publishDir, string texts)
	{
		SortedDictionary<string, string> packages = Packages(publishDir);
		string cache = Environment.GetEnvironmentVariable("NUGET_PACKAGES") is { Length: > 0 } folder
			? folder
			: Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".nuget", "packages");
		string licenses = Path.Combine(publishDir, LicensesFolder);
		Directory.CreateDirectory(licenses);

		var notices = new StringBuilder();
		notices.AppendLine("Third-party components bundled with Telemavix Studio. Each component is covered by its own license.");
		notices.AppendLine("FFmpeg and the optional ExifTool are installed separately and have their own licenses.");
		notices.AppendLine("The MapTiler logo is a trademark of MapTiler, used only to credit their maps.");

		foreach ((string name, string version) in packages.Select(p => (p.Key.Split('/')[0], p.Value)))
		{
			string packageDir = Path.Combine(cache, name.ToLowerInvariant(), version.ToLowerInvariant());
			string nuspec = Path.Combine(packageDir, name.ToLowerInvariant() + ".nuspec");
			if (!File.Exists(nuspec)) throw new BuildFailedException($"{name} {version}: no package in {cache}, so its license can't be copied.");

			XElement metadata = XDocument.Load(nuspec).Root!.Elements().Single(e => e.Name.LocalName == "metadata");

			string? Value(string element)
			{
				return metadata.Elements().FirstOrDefault(e => e.Name.LocalName == element)?.Value.Trim() is { Length: > 0 } value ? value : null;
			}

			XElement? license = metadata.Elements().FirstOrDefault(e => e.Name.LocalName == "license");
			string? expression = license?.Attribute("type")?.Value == "expression" ? license.Value.Trim() : null;
			List<string> own =
			[
				.. Directory.GetFiles(packageDir).Where(f =>
				{
					string file = Path.GetFileName(f);
					return file.Contains("license", StringComparison.OrdinalIgnoreCase) || file.Contains("notice", StringComparison.OrdinalIgnoreCase);
				})
			];

			notices.AppendLine();
			notices.AppendLine($"{name} {version}");
			notices.AppendLine($"  License: {expression ?? "see its license file"}");
			notices.AppendLine($"  {Value("copyright") ?? "Authors: " + Value("authors")}");
			if (Value("projectUrl") is { } url) notices.AppendLine($"  {url}");

			if (own.Count > 0)
			{
				string target = Path.Combine(licenses, $"{name}-{version}");
				Directory.CreateDirectory(target);
				foreach (string file in own) File.Copy(file, Path.Combine(target, Path.GetFileName(file)), true);
				notices.AppendLine($"  Files: {LicensesFolder}/{name}-{version}/");
			}

			// A package with only a notice file still needs the license's text.
			if (!own.Any(f => Path.GetFileName(f).StartsWith("license", StringComparison.OrdinalIgnoreCase)))
			{
				if (expression is null || !File.Exists(Path.Combine(texts, expression + ".txt")))
					throw new BuildFailedException($"{name} {version}: no license file and no text for '{expression ?? "(none)"}' in {texts}.");

				File.Copy(Path.Combine(texts, expression + ".txt"), Path.Combine(licenses, expression + ".txt"), true);
				notices.AppendLine($"  Text: {LicensesFolder}/{expression}.txt");
			}

			foreach ((_, string file, string what) in Bundled.Where(b => b.Package.Equals(name, StringComparison.OrdinalIgnoreCase)))
			{
				File.Copy(Path.Combine(texts, file), Path.Combine(licenses, file), true);
				notices.AppendLine($"  Includes: {what}, {LicensesFolder}/{file}");
			}
		}

		File.WriteAllText(Path.Combine(publishDir, NoticesFile), notices.ToString());
	}

	// "Name/Version" -> version, from every deps.json in the folder (the app's and the command line's share it).
	private static SortedDictionary<string, string> Packages(string publishDir)
	{
		var packages = new SortedDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		string[] manifests = Directory.GetFiles(publishDir, "*.deps.json");
		if (manifests.Length == 0) throw new BuildFailedException($"No *.deps.json in {publishDir}.");

		foreach (string manifest in manifests)
		{
			using JsonDocument document = JsonDocument.Parse(File.ReadAllBytes(manifest));
			foreach (JsonProperty library in document.RootElement.GetProperty("libraries").EnumerateObject())
			{
				string type = library.Value.GetProperty("type").GetString()!;
				if (type is not ("package" or "runtimepack")) continue;

				string[] parts = library.Name.Split('/');
				string name = type == "runtimepack" ? parts[0].Replace("runtimepack.", "") : parts[0];
				packages[$"{name}/{parts[1]}"] = parts[1];
			}
		}

		return packages;
	}
}
