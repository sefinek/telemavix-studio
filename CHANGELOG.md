# Changelog

## 0.8.0

1. Upgraded to .NET 11.
2. Updated dependencies.
3. The [Telemavix GPS](https://play.google.com/store/apps/details?id=com.sefinek.telemavixgps) app is now available on Android!
4. Migrated the interface to Avalonia's Fluent 2 theme.
5. Added widgets for scooter readings recorded by Telemavix GPS: speed, battery, range, trip, and odometer. The speed gauge can also show the scooter's speed instead of the GPS speed.
6. Added humidity and thermometer battery widgets for an external thermometer paired with the phone. Its air temperature also feeds the ambient temperature widget.
7. Added the built-in "Telemavix GPS - Extended layout" preset for rides with a scooter and an external thermometer.
8. When you attach a track, you can now choose whether position, altitude, temperature, and satellites come from the recording or the file. This replaces the "Keep the camera's own GPS" switch. If both have a reading, the recording is preselected until you choose otherwise, and the app remembers your choice. In the CLI, use `--track-use`.
9. A track is now matched automatically using the recording's own GPS time, if it has one and the positions in the recording and the file agree.
10. FIT files with sensor readings but no GPS positions can now be attached to a recording.
11. Crash reports are now sent only with your consent. The app asks once at startup, and you can change your choice in Settings > Privacy.
12. Links in locked settings panels now respond to hover, and they also work in the route card settings while the card is turned off.
13. Added units and the default output folder to Settings; until now, they could be changed only in the welcome guide.
14. Fixed unsaved changes in Settings being lost after opening the welcome guide or the performance test, and language, scale, and shadow changes not taking effect after switching the settings preset.
15. Improved the wording of messages and map terms in both languages, and tidied up the Settings window.
16. Clicking another widget while a widget's settings are open now switches to its settings, and the settings header shows the full widget name.
17. The speed gauge now shows "--" instead of 0 while the GPS signal is lost, or passes smoothly to the scooter's speed if you turn that on in the widget's settings.
18. The alert widget now also reports when the scooter or thermometer loses its connection and when it reconnects. You can turn off either one in the widget's settings.
19. Fixed a widget's settings staying open after the widget was deleted.
20. The map credit is now always drawn on top of the other widgets, stays inside the picture, and its text can't be made transparent. In the map comparison window, it is now shown on the map itself. MapTiler's logo is no longer in front of the text, but in the bottom-right corner of the map.
21. Custom map URLs on OpenStreetMap France's servers (CyclOSM, Humanitarian) are no longer used, because those servers aren't meant for downloading a route's map in advance.
22. The connection check in the welcome guide no longer contacts Esri's servers.
23. The export notice and render log now remind you to include `openstreetmap.org/copyright` in the video description or end credits when a map with OpenStreetMap data is a major part of the video.
24. Shortened the list of maps: seven rarely useful Thunderforest styles are no longer offered. Presets that already use one keep it.
25. Fixed some map names and notes being shown in the system's language instead of the one chosen in Settings.
26. Added OpenFreeMap in a light and a dark style: free street maps of the whole world that need no key or account. The dark one is now the default map, so maps work right away. If you used the default satellite map, select it again in the map settings.
27. Added MapTiler Topo (dark), and MapTiler Topo and Outdoor now use MapTiler's newer versions of these maps.
28. Rebuilt the map step of the welcome guide: you can now pick any map from the full list, enter its API key, and see a large preview.

## 0.7.1

1. Fixed the "You must install or update .NET" error after updating from a version before 0.7.0: Setup now removes leftover files of the old self-contained build.
2. Improved the update and install flow. Setup now waits until the previous version is fully removed, shows the progress, and records the result in its log.
3. The "Ready to Install" page now says when old files will be removed first. The language dialog is shown at every install.
4. The Windows uninstaller now also clears the summary cache, DJI keys and benchmark data. Settings, presets and logs stay, and an update keeps everything.
5. The interface sounds are now shipped as files in `Assets\Sounds` instead of inside `Telemavix.dll`.

## 0.7.0

1. Added a picture orientation control for upside-down recordings. The preview, export, and tilt follow it. In the CLI, use `--orientation` with `auto`, `0`, or `180`.
2. The GPS alert and timeline now identify a stopped DJI GPS feed when the camera keeps repeating its last reading. An external track can fill the gap in Supplement mode.
3. The GPS alert now shows when a track was paused or resumed. Fixed GPS loss totals for gaps that include a pause.
4. Improved GPS timing when joining recording segments and fixed a case where GPS cleanup discarded valid speed readings after a sharp start.
5. The track summary now shows where Telemavix GPS timestamps came from when the file includes that information. Studio also reads subsecond timestamps from Telemavix GPS FIT files that include them.
6. The default Esri maps now require an ArcGIS API key and are skipped if the key is missing. The keyless public Esri basemaps were removed; a map that used one now uses the default.
7. Updated map usage guidance in the source picker and export dialog, which now also link to each map's copyright pages. MapTiler, CARTO and OpenTopoMap credits name openstreetmap.org/copyright. The render log, including CLI output, now tells you when to check a map provider's video terms.
8. MapTiler maps now show the logo next to the credit. Esri satellite credits name the imagery sources for the area shown when available, and GUGiK orthophoto credits show the retrieval date.
9. Added map credits to the comparison window and fixed missing credits in track-only exports. Required credits stay readable while the map is visible: at full opacity for most maps, and at 30% or more for Esri. The map credit widget now defaults to 85% opacity where the map allows it.
10. The app now removes expired map tiles and cleans up old CARTO tiles after a key change or removal. The Windows uninstaller clears the map cache when you remove Telemavix.
11. Stadia Maps tiles now stay in memory. Telemavix blocks `tile.openstreetmap.org` as a custom source because its policy prohibits prefetching route tiles.
12. Release packages now include third-party licenses and notices.
13. Thunderforest maps are downloaded only after you confirm a plan that allows fetching maps in advance, as Thunderforest's terms require.
14. MapTiler tiles follow the server's cache headers and are deleted when you change or remove the key. Esri street and label credits name the sources the services list. Updated the notes on MapTiler and Esri terms, including which Esri keys are allowed.
15. Updated Avalonia to 12.2.1 and SkiaSharp to 4.159.0.

## 0.6.2

1. The LOG panel now shows the progress of an app update download.
2. Removed the "Skip this update" option. The app now offers an available update at every startup.
3. Added a link to the program's website in Settings > About.
4. Prepared the app for publishing in the Microsoft Store and winget.

## 0.6.1

1. Fixed crashes when exporting telemetry or opening the performance test while viewing a GPS track without a recording.
2. Added a one-time invitation to the [Telemavix GPS closed alpha testing](https://sefinek.net/projects/telemavix/closed-alpha-testing).
3. Updated dependencies: Avalonia 12.2.0 and SkiaSharp 4.158.0.

## 0.6.0

1. Improved the appearance of dialog windows.
2. The "Rendering complete" dialog now includes more information.
3. Added support for DJI Lito X1 Plus.
4. Added support for Garmin 7X.
5. Created Telemavix GPS, a mobile app for recording routes and phone sensor data for use in Studio. [Join the closed alpha testing](https://sefinek.net/projects/telemavix/closed-alpha-testing) to try it and share your feedback.
6. Added optional error reporting (BugSnag). It can be disabled in Settings > Privacy.
7. The route overview card for drones now shows height above the takeoff point instead of altitude above sea level.
8. Updated dependencies: Avalonia 12.1.6, SkiaSharp 4.156.1, and NuGet.Versioning 8.0.0.
9. Reorganized the settings to make them easier to use.
10. A track from a phone that lost its GPS for minutes is now shown as lost GPS instead of a straight line between the last and the next fix.
11. Many other improvements and fixes.
