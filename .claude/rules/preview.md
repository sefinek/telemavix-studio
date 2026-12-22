---
paths:
  - "Telemavix.Core/Preview/**"
  - "Telemavix.Core/Telemetry/*.cs"
  - "Telemavix.Tests/Preview/**"
  - "Telemavix.Gui/Windows/Main/Preview/**"
  - "Telemavix.Gui/Controls/Timelines/**"
  - "**/Preview*.cs"
  - "**/VideoView*.cs"
  - "**/TrackBackdrop*.cs"
  - "**/TrackCamera*.cs"
---

# Live preview

- `PreviewPlayer` decodes in-process through FFmpeg's shared libraries, GPU first. **No ffmpeg-process fallback on purpose** (a seek takes seconds); missing libraries are a dependency problem.
- **Picture orientation** (`PictureOrientation`: Auto / AsStored / UpsideDown, toolbar button, `.ovproj`, CLI `--orientation`): a file's 180 degree display matrix is applied by the ffmpeg process in a render (a chosen orientation replaces it with `-display_rotation`), but not by the in-process decoder, so `LibavVideoSource` turns the picture itself. A turned picture also flips gravity's X and Y (`TelemetryProcessor.InPicture`) - pass `turned` wherever telemetry is processed for a recording (`FileSummary.IsTurned`); cached derived frames follow the file's matrix. 360 recordings ignore it. 90/270 degrees are not handled. The tilt's sign when turned is derived from the accelerometer, not verified by a controlled lean.
- **Smooth GPS-derived motion** (`SmoothGpsMotion`, on by default, the same for every format) is `GpsInterpolation` (positions between fixes) and `GpsSpeedSmoothing` (the receiver's speed, a median then a mean of +-1 s, in seconds so the frame rate doesn't matter). The speed smoothing feeds only `DerivedFrame.SpeedKmh` (and so the heading and tilt gates): `TelemetryFrame.GpsSpeedMs` stays the receiver's reading for the outlier repair, the GPS alert and the distance's standstill test. FIT carries the receiver's speed (a GPX does not, so Studio derives it from positions); the smoothing is the same either way. Cached summaries use no smoothing, so extraction is unchanged and `FormatVersion` is not bumped for it.
- `TelemetryProcessor.MeasuredFrames` reuses summary-derived frames only without GPS smoothing; otherwise it processes the raw frames with smoothing. The GUI shares the measured result between speed statistics and preview preparation, then applies speed correction and orientation once. Preview opening logs media-source, compositor and first-frame times; `Preview UI` and `Recording load` log the surrounding stages to the file log.
- The overlay is composited on the CPU on purpose. All use of `OverlayRenderer` (not thread-safe) goes through the compositor's lock; decoding runs outside it.
- Frame buffers come from one `FrameBufferPool` per recording. A still's `Bgra` is valid only during `FrameReady`; a played frame belongs to the caller until `PlaybackFrameSource.Release`.
- Presentation is driven by the display on the compositor's render thread (`VideoView` -> `TakeDueFrame`), not by a timer, `Task.Delay` or `RequestAnimationFrame`. A stopped playback logs a summary to app.log - the first place to look when it isn't smooth.
- `PlaybackClock` follows the audio device; two sessions never share the decoder or the device. Seeks: latest wins, keyframe while dragging, exact on release; cancellation is a cooperative `null`, not an exception. `PreviewFrames.IndexAt` is the one rule for "which frame is on screen".
- Full screen and the second screen (F9) *move* the viewport (`PreviewViewport`), never mirror it; playback pauses for the move, `_movingViewport` prevents a second one, they are never active together.
- Whatever ends a drag puts back `RestingCursor` (or runs `UpdateHoverState`), never a plain `null`.
- The GUI's overlay element list is **copy-on-write** (`ReplaceActiveElements`): the compose thread may be enumerating it. Dragging an element pauses playback.
- The preview keeps the source's shape even when the export has another (`OutputAspect`): widgets are edited on it.
- **Track-only camera** (`TrackBackdrop`, `TrackCamera.Plan`): the following view's width is planned once for the whole track (a path through per-moment bands of widths with a cost per octave of change, so it holds a shot and moves only when the scene asks; a slow stretch closes in whatever lies ahead, the last seconds ease out to the whole route). It depends on the frames alone - keep it so (drawing stays idempotent) - and is built under the backdrop's lock on the first draw of a set of frames and picture shape. Widths are in meters; `_pixelsPerMeter` is read off the mosaic, which is why a following map gets its own tile budget (`FollowMaxTiles`): at the shared 300 a long ride falls to a level the camera can't zoom in on. The finale's window may be wider than the map; the coarser `_wide` mosaic is fetched only for a route that needs it and fills the sides. The map's halved levels reach as far as the widest view needs (`LevelsFor`), else the zoom out to the whole route shimmers. The position marker is `TrailMarker`, shared with the Compass and Map widgets (the arrow turns by `SteadyHeadingDegrees`).
