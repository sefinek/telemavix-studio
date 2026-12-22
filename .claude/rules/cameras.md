---
paths:
  - "Telemavix.Cameras.Dji/**"
  - "Telemavix.Cameras.GoPro/**"
  - "Telemavix.Cameras.Insta360/**"
  - "Telemavix.Core/Cameras/**"
  - "Telemavix.Core/Reframe/**"
  - "Telemavix.Tests/Cameras/**"
  - "Telemavix.Tests/Reframe/**"
  - "**/OrientationTilt*.cs"
---

# Cameras

## DJI Osmo Action (`Cameras.Dji`)
- `djmd` protobuf decoded by hand (`DjiMetaTelemetryParser`, verified against exiftool), read from the MP4 sample table; ffmpeg extraction is the byte-identical fallback. `SampleTimeSeconds` is deliberately `index / fps`. `ExifToolTelemetry` runs only when the native decoder throws. All formats share Core's `GpsForwardFill` (altitude only with a fix) and `Mp4Fields.SampleOffsets`.
- The GPS time string is a whole hour off UTC on the Osmo Action 6. `GpsClockZone` shifts it only when it differs from the camera's clock by whole quarter hours (+-2 min drift). Never shift unconditionally.
- A fix is `DjiGpsFix`: `gps_status` (not 1) and a place on Earth, unit converted (0 radians, 1 degrees).
- A camera fed by a remote repeats the last position and time, still marked valid, when the feed stops (6 min 26 s seen with Telemavix GPS). `DjiFrozenFix` takes a position and GPS clock both unchanged for 3 s as no fix (a standstill's clock ticks; normal repeats of a second reached 1.72 s), so Supplement mode fills it from the track. Such frames carry `TelemetryFrozen`, and the GPS alert, the log, the report and the timelines (`GpsGaps.TelemetryStops`) call that loss a telemetry problem, not a lost signal.
- `TelemetryFrame.Orientation` (quaternion) is the camera body's, not the leveled picture's. It drives roll, pitch and G-meter only with `OrientationSource.Quaternion` (default: accelerometer, as it isn't yet shown to beat the GPS-compensated tilt), through `OrientationTilt.Apply`; the tilt then takes no GPS compensation. The device clock (header `f1.f2`) is deliberately unread, and `dbgi`'s second quaternion series is `djmd`'s ~1.06 s late. Don't change video timing to either without a controlled recording.

## GoPro (`Cameras.GoPro`)
- Native GPMF from the `gpmd` sample table, one frame per video frame; the sensor clock is aligned on `SHUT`, then `GRAV`, packet timing is the fallback. GRAV supplies gravity (`GoProTilt`, `OrientationGravity`), never a heading.
- GPS5/GPS9 are covered only by synthetic tests (the real HERO12 sample has no receiver). MAX / multiple video streams are unsupported; other models unverified (`SupportNotice`).
- `TMPC` on ACCL is the motion sensor's temperature (`ImuTemperatureCelsius`), never a GPS track's. `GoProDiagnostics` holds the latest sample in its block aligned by STMP; missing stays null. Wind processing is not wind speed; dBFS is not sound pressure.

## Insta360 (`Cameras.Insta360`)
- `.insv`/`.lrv` telemetry is a trailer after the last MP4 box (`Insta360TrailerParser`). No GPS read yet.
- A 360 recording becomes a flat view (`Core.Reframe`, `FisheyeProjector`), the same C# projector for preview and render, composed in `RenderJob.ProduceComposedAsync`; ffmpeg only encodes it.
