using Telemavix.Core.Overlay;
#if BUGSNAG
using Bugsnag;
using Bugsnag.Payload;
using Telemavix.Core.Logging;
using Telemavix.Core.Updates;
using Exception = System.Exception;
#endif

namespace Telemavix.Core;

// BUGSNAG is defined, and the SDK referenced, only in Release builds with an API key (Directory.Build.props).
public static class CrashReporter
{
#if BUGSNAG
	private static readonly HashSet<string> DeviceFields = new(StringComparer.OrdinalIgnoreCase)
	{
		"osName", "osVersion", "runtimeVersions"
	};

	private static Client? _client;
	private static volatile bool _enabled;

	public static bool IsAvailable => BuildInfo.BugSnagApiKey is { Length: > 0 };

	public static bool Enabled
	{
		get => _enabled;
		set => _enabled = value;
	}

	public static void Start(OverlaySettings settings, string appType)
	{
		if (!IsAvailable) return;
		OverlaySettingsStore.Saved += saved => ApplyConsent(saved, appType);
		ApplyConsent(settings, appType);
	}

	private static void ApplyConsent(OverlaySettings settings, string appType)
	{
		Enabled = settings.CrashReportsConsent is true;
		if (!Enabled || _client is not null || BuildInfo.BugSnagApiKey is not { Length: > 0 } apiKey) return;

		try
		{
			var configuration = new Configuration(apiKey)
			{
				AppVersion = AppUpdates.CurrentVersion.ToFullString(),
				AppType = appType,
				ReleaseStage = "production",
				NotifyReleaseStages = ["production"],
				ProjectNamespaces = ["Telemavix"],
				AutoNotify = true,
				AutoCaptureSessions = false,
				MaximumBreadcrumbs = 0
			};
			var client = new Client(configuration);
			client.BeforeNotify(Scrub);
			_client = client;
		}
		catch (Exception ex)
		{
			AppLogger.Info($"Crash reporting could not be initialized: {ex}");
		}
	}

	public static bool Notify(Exception exception)
	{
		if (!Enabled || _client is not { } client || exception is OperationCanceledException) return false;

		try
		{
			client.Notify(exception, Severity.Warning);
			return true;
		}
		catch (Exception ex)
		{
			AppLogger.Info($"Crash report could not be submitted: {ex}");
			return false;
		}
	}

	internal static void Scrub(Report report)
	{
		if (!Enabled)
		{
			report.Ignore();
			return;
		}

		Device device = report.Event.Device;
		foreach (string key in device.Keys.Where(key => !DeviceFields.Contains(key)).ToList())
			device.Remove(key);

		report.Event.Remove("user");
		report.Event.Remove("request");
		report.Event.Remove("breadcrumbs");
		report.Event.Metadata.Clear();
		foreach (Bugsnag.Payload.Exception exception in report.Event.Exceptions)
		{
			exception["message"] = AppLogger.Scrub(exception.ErrorMessage);
			foreach (StackTraceLine line in exception.StackTrace)
			{
				if (line.FileName is { } file)
					line.FileName = AppLogger.Scrub(file);
			}
		}
	}
#else
	public static bool IsAvailable => false;

	public static bool Enabled { get; set; }

	public static void Start(OverlaySettings settings, string appType)
	{
	}

	public static bool Notify(Exception exception) => false;
#endif
}
