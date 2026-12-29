using Avalonia;
using Telemavix.Cameras.Dji;
using Telemavix.Cameras.GoPro;
using Telemavix.Cameras.Insta360;
using Telemavix.Core;
using Telemavix.Core.Cameras;
using Telemavix.Core.Localization;
using Telemavix.Core.Logging;
using Telemavix.Core.Mapping;
using Telemavix.Core.Overlay;
using Telemavix.Core.Telemetry.External;
using Telemavix.Core.Updates;
using Telemavix.Drones.Dji;
using Telemavix.Gui.Native;

namespace Telemavix.Gui;

internal class Program
{
	[STAThread]
	public static int Main(string[] args)
	{
		LegacyDataFolder.Migrate();
		if (SmokeTest.IsRequested(args)) SmokeTest.Start();

		// Held while the app runs - the installer's AppMutex, so an update waits for the app to close.
		using var appMutex = new Mutex(false, AppUpdates.MutexName);
		OverlaySettings settings = OverlaySettingsStore.Load();
		// Before anything that touches MapProviders: its names and notes are read once and stay in the language of that moment.
		UiLanguages.Apply(settings.UiLanguage);
		if (!SmokeTest.Enabled)
		{
			CrashReporter.Start(settings, "GUI");
			// Cached map tiles their terms no longer let the app keep, now and while it stays open.
			MapTileCache.StartMaintenance();
		}

		_ = MapKeyCheck.EnsureAsync(settings.MapApiKeys);
		StartupKeys.Capture();
		AppLogger.Verbose = settings.DebugMode || StartupKeys.ShiftHeld;
		CameraFormats.Register(new DjiDroneMetaFormat(), new DjiOsmoFormat(), new GoProFormat(), new Insta360Format(), new DjiDroneFormat());
		ExternalTrackReader.Register(new DjiFlightLogFormat());
		UiScale.Initialize();
		return BuildAvaloniaApp()
			.StartWithClassicDesktopLifetime(args);
	}

	public static AppBuilder BuildAvaloniaApp()
	{
		return AppBuilder.Configure<App>()
			.UsePlatformDetect()
			.WithInterFont()
			.LogToTrace();
	}
}
