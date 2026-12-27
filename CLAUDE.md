# Development notes

Telemavix Studio burns a telemetry HUD (speed, heading, tilt, sun, stats) onto footage from DJI Osmo Action, GoPro and Insta360 cameras and DJI drones. By default, the picture is re-encoded once using the source's codec and settings. Reserve claims about lossless copying for stream-copy tools.

Only what the code doesn't say by itself: invariants, things that must not change, and where a change has to be made in two places. How a feature works is in the code and its XML docs; history and measurements are in git.

Projects in `Telemavix.slnx` (net11.0):
- `Tracks` - the track model and the FIT/GPX *writers* shared with the phone app (`D:\Projects\vs\telemavix-gps-app` references this project from here, so the repos must sit side by side; Studio never depends on that repo). `TrackFields` holds the FIT developer-field names and the GPX element names: the writers here and `FitReader`/`GpxReader` in Core both use those constants, so a reading is renamed in one place and the phone app's rides keep reading. Knows nothing else; `TrackWriterTests` read the writers' output back through Core's readers.
- `Core` - everything that isn't one camera's: telemetry processing, SkiaSharp overlay renderer, ffmpeg pipeline, preview, 360 reframing, `ICameraFormat`. Depends on no GUI/CLI and no camera.
- `Cameras.Dji`, `Cameras.GoPro`, `Cameras.Insta360`, `Drones.Dji` - one maker each (`Drones.Dji`: `DjiDroneFormat`, an `ICameraFormat` with empty frames, and `DjiFlightLogFormat`, an `ITrackFormat`). They see Core's internals (`InternalsVisibleTo`).
- `Cli` (thin wrapper around `RenderJob`), `Gui` (Avalonia), `Tests` (MSTest), `Build` (release packaging, references nothing).

## Rules by area

Detailed invariants are in `.claude/rules/`. Each file loads by itself once a matching file is read. When planning or answering without opening that code, read the area's file first. A new invariant goes into its area's file, and here only if it matters everywhere.

- `release.md` - CI, release packages, winget, installer, in-app updates, Microsoft Store
- `cameras.md` - DJI Osmo Action, GoPro, Insta360 and 360 reframing
- `tracks.md` - external FIT/GPX tracks, Telemavix GPS, Garmin, synchronization, merging, full telemetry preview
- `drones.md` - DJI flight logs, drone formats, flight alerts, battery widgets
- `overlay.md` - renderer, widgets, built-in presets, the app's credit, GPS alert, route card, settings presets
- `maps.md` - map providers, their terms, tile cache, credits, Esri key check
- `preview.md` - live preview, playback, picture orientation, GPS smoothing, track-only camera
- `render.md` - ffmpeg pipeline, cuts, encoders, output parity, queue, music, camera metadata, export marker

## Build and test

- `dotnet build Telemavix.Core|Cli|Gui` - build Core/Cli alone when verifying logic (doesn't need the GUI closed).
- `dotnet test --project Telemavix.Tests` - MSTest.Sdk on Microsoft.Testing.Platform (`global.json` opts in). Pure logic with synthetic data, never a real recording. The CodeCoverage extension is versioned by `MicrosoftTestingExtensionsCodeCoverageVersion` in the csproj - a `PackageReference Update` has no effect on it.
- Anything touching ffmpeg/ffprobe is verified by a real build plus the CLI on a real file; visual changes by rendering `OverlayRenderer` to a PNG via SkiaSharp.
- Auto Assign runs on `pull_request_target` and must never check out the PR's code. Workflows and XAML carry no comments - reasoning lives here and in `.claude/rules/`.
- `Directory.Build.props` holds shared settings and `Version` (the one place to bump it). Release builds treat warnings as errors (NuGet audit excepted): keep zero warnings.
- Package versions live only in `Directory.Packages.props`, each written out, never a `$(property)` (Visual Studio's NuGet manager replaces it). A family's packages (Avalonia, SkiaSharp) carry one version (`PackageVersionsTests`).

## Old names, switch-off and the Store copy

- The program was called OsmoOverlay until the rename to Telemavix Studio (code prefix `Telemavix`). Four old names stay on purpose, so an installed copy updates in place and its data stays readable: `AppGuid`/`InstallerGuid`, the mutex (`Global\OsmoOverlay-<guid>`, in the .iss and `AppUpdates.MutexName`), the `.ovproj` `ProgId` (`OsmoOverlay.Project`) and `SecretProtector`'s entropy (`OsmoOverlay.Secrets.v1` - changing it makes every stored key unreadable). Don't "finish the rename" on them. The data folder is `%LOCALAPPDATA%/Telemavix`; `LegacyDataFolder.Migrate` (first line of both entry points, before the logger creates the new folder) moves the old `OsmoOverlay` one. `ExportMarker` still reads comments starting with `OsmoOverlay`, and the updater picks the installer by suffix (`-win-x64-setup.exe`), so old releases' asset names don't matter. The v0.4.0 download links in README keep their `OsmoOverlay-0.4.0-` file names: that release exists under them.
- **Remote switch-off** (`RemoteAccess`, `RemoteAccessFlow`; API: `/api/v2/telemavix/access` in api.sefinek.net, `TELEMAVIX_MIN_VERSION`): a version below the minimum doesn't run. Off while the server sets none. The answer is ECDSA P-256 signed and checked against the key built into `RemoteAccess` (`RemoteAccess.PublicKeys`: the one in use and a spare whose private half is kept offline; rotate by putting the spare's private key in the API's `TELEMAVIX_SIGNING_KEY`. Removing or replacing a built-in key breaks every released copy's check). An answer older than the kept one is refused (replay). The API refuses a minimum above the newest GitHub release. The GUI asks again every 6 h and closes only after a render in progress. Fails open: no answer, a bad signature or no network never blocks; a block seen once is kept in `access.json` and acts offline. GUI at start (`MainWindow`), CLI before any work; the smoke test returns before it. Don't make a failing check block, and don't add a setting or env var to skip it.
- The Store copy is told by `AppPackage.IsPackaged`: no GitHub update check, no `.ovproj` switches (the manifest associates it), the switched-off dialog links to the Store. Anything new that writes to the app's folder or the registry, or updates the app, has to ask it.

## Dependencies (external)

- FFmpeg is required as `ffmpeg`/`ffprobe` and as shared libraries matching `FFmpeg.AutoGen`'s major (the preview decodes in-process). The executables start from the install the libraries come from (`DependencyChecker.FromFfmpegLibraryFolder`).
- `exiftool` is optional (`ExternalTool.IsOptional`). Install/update never go past `ExternalTool.SupportedMajorVersion`.
- Windows can't upgrade FFmpeg while its DLLs are loaded: Update closes the app, upgrades in a PowerShell window and restarts it.

## Telemetry

- **Camera formats.** Core knows no camera. An `ICameraFormat` detects its files, extracts telemetry, gives `Gravity` (which way gravity pulls in its accelerometer's axes, null = unknown) and copies its metadata into a render. Registered in both `Program`s (`CameraFormats.Register`, tried in order). `FileSummary.CameraFormatId` is part of the cache - never change a released one. A new camera is a new project; nothing changes in Core. Exception: `SyntheticCamera` (id `synthetic`), found after the registered ones, never listed in `All`.
- Telemetry frames keep the camera's own axes. Core does the physics once (`CameraTilt`, G-meter, `HorizonLeveling`); nothing in Core reads `AccelX/Y/Z` as a direction. `OverlayAvailability` turns widgets off when `Gravity` is null.
- Extract telemetry only through `TelemetryExtraction.ExtractCombined`.
- **Cache**: `FileSummaryCache.FormatVersion` **must be bumped by 1 whenever extraction/processing logic changes**. Entries are Brotli JSON, streamed, never read into a string.
- `TelemetryProcessor.Process`: windows and EMA constants are in **seconds**, not samples. Speed prefers the receiver's `GpsSpeedMs`. Distance skips a step the receiver measured as standing still at both ends. Gradient is over `GradientWindowMeters` of distance, never per second.
- **No speed limits**: neither the phone app nor Studio rejects a speed or a position for being fast. `GpsOutliers` judges only against the neighboring readings (acceleration and position noise over the time between them). The app records raw receiver speed; smoothing for display happens once, here (`SmoothGpsMotion`). Climb is counted by `Tracks`' `ClimbCounter` everywhere.
- **GPS outliers** (`GpsOutliers`, first in `Process`): what was repaired is shown (log, timelines, GPS alert), never hidden. A phone feeding a camera gives one speed a second, repeated in every frame, so a rejected speed that is held until it becomes reachable is kept (a sharp start was "repaired" before). `CameraTilt` takes the vehicle's acceleration out only with a fix at both ends of its derivative window.
- **Speed correction** (`SpeedCalibration`): applied in `Process` to `DerivedFrame.SpeedKmh` only. Cached summary frames are derived without it - use `SpeedCalibration.Apply` where they're consumed. It uses the cruising speed (`CruisingSpeedKmh`), never a top speed.
- **Tilt**: roll = asin(g_x), pitch = -asin(g_z), vehicle acceleration (from GPS) taken out. DJI's gravity is (-AccelY, -AccelZ, -AccelX), Insta360 X4's (AccelZ, -AccelX, AccelY), GoPro's (AccelX, AccelZ, AccelY) - DJI and Insta360 verified on real recordings, GoPro's pitch on a HERO12 (roll's sign still needs a controlled sideways lean). Don't change axes, signs or compensation without similar verification.
- **Map heading**: the map turns by `DerivedFrame.StableHeadingDegrees` (`HeadingStabilizer`, computed once over the whole recording in `Process`, so it never depends on play order), not by `HeadingDegrees`; `MapWidgetElement.StabilizeHeading` picks. Rotation is on by default for the map widget (`MapWidgetElement` constructor; the compass stays off) and in the two drone presets. It trusts a direction from 4 km/h (1.5 km/h for a flight log's aircraft, whose positions are fused and steady) and turns to a new one at 180 deg/s at most, so a hold ends as a visible turn, not a jump.
- **Drone marker**: a drone's track direction is not where its camera looks. `MapWidgetElement.DotWhenNotFacingTravel` (on in the two drone presets, off elsewhere) draws a dot instead of the arrow when the log's yaw (`DroneAttitude`) is further than `DroneFacingToleranceDegrees` (default 60, `OverlayRenderer.DroneFacingToleranceMin/Max` in the GUI) from the heading the map turns by. Decided from the frame alone (`DroneNotFacingTravel`); without yaw it never fires.
- `OverlayDataRequirements` forces off widgets that need missing data (no GPS fix, no GPS time) wherever a layout reaches the renderer; time widgets fall back to the container's `creation_time`. With no telemetry at all the preview plays with stand-in frames (`PlainRecordingFrames`) and render stays disabled.
- **Multi-file recordings** are joined by *frames* (`VideoSegments.Join`), never by container duration. Audio is joined by container duration (`VideoSegments.LocateAudio`), the render does the same. A file starting over 2 s after the previous one ended gets `StartsAfterGap`; smoothing, windows and routes don't cross it.
- **GPS clock** (`ApplyGpsClock` in `ExtractCombined`): one clock running with the video, continued across splits. Time widgets, `RecordedAtUtc` and the sun all read it.

## Projects

- `OverlayProject` (`.ovproj`, JSON): `Format` bumps only when old files can't be read. The overlay is an embedded copy of the preset plus its id; a changed or deleted preset asks, and the project's copy is added as its own preset. The external track is applied to the summary first, then the project's overlay, cuts and 360 view before opening the preview at its saved position. Unsaved changes are the difference from `OverlayProject.Fingerprint()` (checked every two seconds): the fingerprint leaves the playhead out, and a field that changes without an edit would show the project as unsaved for good.

## Settings and window layout

- Settings: `OverlaySettingsStore` (`settings.json`) holds cross-preset state. Secrets (`MapApiKeys`, `CustomMapUrlTemplate`, `DjiApiKey`) go through `SecretProtector` and never into a preset or `.ovproj`. `SettingsWindow` is one `Load`/`Apply` pair - a new setting goes there. A window opened from it that saves settings itself needs `SaveEdits` before it and the values loaded again after, and `OnSettingsClick` compares with the settings from before the window opened (a preset switch saves in between).
- Interface scale: Linux uses `AVALONIA_GLOBAL_SCALE_FACTOR`; on Windows/macOS every window's content sits in a `LayoutTransformControl`. Code counting device pixels uses `UiScale.DeviceScaling`, not `RenderScaling`.
- Panel widths asked for are kept apart from the ones shown (`FitColumns`), so they come back when the window grows.
- While the summary loads, `WorkingView` replaces `TopGrid` (unless `WorkingAnimation` is off); a render keeps its panels.

## Tools and performance test

- `ComparePlayer`: exported videos side by side on one clock; no sound on purpose; views must be attached again at every `PlaybackStarted`. `ComparePlayer.OpenSmoothingAsync` plays one recording twice (tiles with a `Compositor`, `Smoothed` false then true): the only difference is `TelemetryProcessor.Process`'s `smoothGps`, so keep the layout, settings and compositor (`OverlayCompositor.Create`, shared with `PreviewPlayer`) identical for both. `CameraAudioConverter` has no MP3 on purpose.
- **Performance test** (`RenderBenchmark`) always runs on the generated recording (`SyntheticRecording`, read through `SyntheticCamera`). **Bump `SyntheticRecording.Version` whenever the picture or telemetry changes.** ffmpeg's input options go before any `-map`; frames a second come from `-progress` only. `Advise` suggests only decoding and the preview's shadows - the encoder preset changes quality, so it's never suggested. Only real renders feed `RenderSpeedHistory`; the load is sampled first (`BenchmarkLoad`). Preview measurements leave the route card out (`SuppressRouteIntro`).
- Hardware decoding is checked by a real try on a tiny clip (`HardwareCheck`), since `-hwaccel` alone falls back to the CPU silently.

## Localization

- **Polish is the source language, English is the default.** Write the Polish first (natural word order, no calques, lowercase "ty/twój" in UI), then translate. When changing a text, change the Polish one first.
- GUI texts in `Gui/Resources/Strings*.resx`, Core/camera texts in `Core/Localization/CoreStrings*.resx` (internal). Classes are generated by MSBuild (no Designer.cs); `Strings` must stay public (XAML `{x:Static}`).
- A new user-facing text goes into both files at once (`ResourceParityTests`). Plurals are one resource with forms split by `|` (English `one|other`, Polish `one|few|many`), read through `Plural.Format`.
- `UiLanguage` (null = system's, else English) is applied once in `Program.Main` as the UI culture only - `CurrentCulture` (number formats, ffmpeg args) is untouched. The CLI forces English.
- Overlay built-in texts are `CoreStrings` `Overlay_*`; a user's text is kept as typed in every language; a default is never written into a preset or settings (null = built-in). Resources are in natural case; capitals are applied where drawn.
- Not translated: the CLI's own output, the export comment, file-log-only `AppLogger.Info` lines, ffmpeg/parser exception details, `DeveloperWindow`, the PowerShell update script, the `.ovproj` ProgId description, the performance test's window title.

## Developer tools

In Debug builds, Ctrl+Shift+D opens `DeveloperWindow`: every `ConfirmDialog` kind, notifications, sounds, log lines, taskbar states and the first-run windows. Release builds exclude the window and its shortcut. A new dialog or notification gets a button there. `DebugMode` (Shift at startup for one run) makes `AppLogger.Info` also raise `Notified` as `Debug`.

## Conventions

- Real recordings embed GPS tracks and the camera serial number. Never commit one (`.gitignore` excludes them) and never paste their telemetry into anything shared externally.
- Namespaces follow the first-level folder only, never a subfolder. `Core`: `Telemavix.Core.<Folder>`, except `Editing`, `Recordings`, `Rendering` and `Support` (plain `Telemavix.Core`). `Gui` is flat `Telemavix.Gui` except `Native`. Tests mirror Core's folders in `Telemavix.Tests.<Folder>`.
- Custom controls' `Render` runs on every playhead move: no new `FormattedText`, brush or geometry per call for the same input (cache it, as `LayerTimeline` and `PreviewTimeline` do). `LiveChart` is the exception: it reads the palette at every draw so a theme change recolors it.
- `ProcessHelper.CreateHidden` for every external tool - never a hand-built `ProcessStartInfo`.
- GUI colors only in the palette (`Resources/Themes/*.axaml`, brushes in `App.axaml`, C# through `Palette`), never a hex literal; every theme defines every key. The overlay's render colors are content, not UI. `LiveChart` lines take `ChartSeries1-4` in order, never status colors, at most two lines. Fluent 2's colors are aliased to palette brushes in `App.axaml`; its dark controls take their accent from `SystemAccentColorLight2`, so every theme sets that one to `AccentColor`, not to a lighter shade; read a Fluent control's template in the Avalonia source for the exact version before restyling it.
- A `BrushTransition` from `Transparent` to an opaque color passes through light gray: hover to a translucent white (`SubtleFillBrush`), fade opacity, or turn `Transitions` off.
- GUI icons only in `Icons.axaml`, shown with `IconView` (not `PathIcon`, not Unicode glyphs): a filled shape on a 16x16 grid, never stroked; a hole is a subpath running the other way under `F1`.
- `AngleMath` is the only place for angle conversions.
- Viewing another overlay preset (F8) changes only what the preview draws (`ShownLayout`); any edit or a switch of the active preset ends it.
- `--report --expect-lean` and `--encoder-test` verify a camera or a graphics card the app wasn't verified on (sign of roll and pitch on a recording leaned one known way; each encoder tried as a render would). Quick Sync stays unverified until it passes on an Intel card.
