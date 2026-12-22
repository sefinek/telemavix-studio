---
paths:
  - "Telemavix.Core/Rendering/**"
  - "Telemavix.Core/Ffmpeg/**"
  - "Telemavix.Core/Editing/**"
  - "Telemavix.Core/Cameras/**"
  - "Telemavix.Core/Preview/Audio/**"
  - "Telemavix.Cli/**"
  - "Telemavix.Gui/Windows/Queue/**"
  - "Telemavix.Tests/Rendering/**"
  - "Telemavix.Tests/Ffmpeg/**"
  - "Telemavix.Tests/Editing/**"
  - "**/Music*.cs"
  - "**/ExportMarker*.cs"
---

# Render

- **Range and cuts**: `RenderPlan.Resolve` gives whole kept frames from range and `CutOuts`. The GUI has only cuts; the CLI has `--from/--to/--cut/--frames`. Telemetry follows the cut video (`OutputTimeline.MapFrames`).
- **ffmpeg** (`FfmpegPipeline`) - each of these was found by breaking frame-exactness or sync on real files; don't "simplify" them:
  - No concat `inpoint`/`-ss` (stuck frames); keep the audio list's `-itsoffset` (audio leads by 0.3-0.8 s).
  - Each piece's video gets a one-frame time base and timestamps from the frame number (`settb=den/num,setpts=N`, also a single piece over several files, `FrameNumbered`), or `xfade` rejects the time bases and overlay pairs frames wrong after a join.
  - The overlay's `scale` runs with `threads=0`, and the main picture's format is set before the overlay (hardware decoding gives p010, which overlay can't take) - large speedups, bit-identical output.
  - A piece starting in a later file opens its sound where the container-duration timeline puts it (`SoundFor`). A partial render doesn't copy the camera's data tracks.
- **Cut transitions** (`CutTransition`): fades happen inside the kept frames, so frame count, telemetry and overlay timing never change; crossfade/wipe/push (`Overlaps`) shorten the output. Flat recordings blend in the ffmpeg graph, 360 in C# with the same curves; the preview doesn't blend.
- **Cut captions** never change a frame count; the renderer gets them on the output's timeline so preview and render match.
- **Route across a cut** (`RouteJoin`): each cut carries its own (`FrameRange.Join` -> `TimeRange.Join` -> `RenderPiece.JoinIn` -> `DerivedFrame.CutJoin`), null is `RouteJoins.Default`; there is no global setting. The same default covers a gap between files.
- **Output parity**: the default export matches the source 1:1 (constant bitrate at the source's rate, no B-frames, GOP/level/tier from the source's first file, `hvc1`, exact frame count via `overlay=...:shortest=1`, `creation_time` + timecode). Options may deviate only when the user picks a non-default value - never change the defaults. Resolution, shape (`OutputAspect`), codec and 8-bit go through one place, `OutputVideo.For`. The shape is applied before the resolution; `ResizeFilter` tells a new shape from a scale by `OutputVideo.Reshapes` (1% tolerance, so even rounding isn't one).
- **Encoders** (`SelectVideoEncoder`): the graphics card's first (NVENC, then AMF and Quick Sync on Windows), else x264/x265. Each is probed with the render's own `AddVideoEncoderArgs` at the output's size; only a success is cached, failures keep FFmpeg's error in the file log. The log names the card the encoder runs on (`EncoderCard`), and a failed probe where that vendor's card exists is a warning - a render that fell to another card (the integrated one) shouldn't pass unseen. `HevcEncodingLimits` keeps a known source level/tier only when the requested bitrate fits; it promotes tier, then level without lowering bitrate (Mavic Air 2 declares Main Tier 5.1 at 122 Mbps, which NVENC rejects). Settings' preset stays NVENC's p1-p7 scale (`PresetName` maps it). Quick Sync is untested.
- **A render's settings** are `RenderOptions.Settings` when set, else the settings file's - a project's settings preset, an export profile or `--settings-preset` never write to `settings.json`. `ProjectRender` turns an `OverlayProject` into `RenderOptions`; the CLI's projects and `RenderQueue` both go through it, so a field added to `OverlayProject` that affects the render is added there too.
- **Render queue**: every job is a project copied into the queue's folder, so a later edit doesn't change what is rendered; only the queue's own copies are ever deleted. A job shows under the project's name, never its copy's GUID. It and a main-window render never run together; items change under the queue's lock because `Progress<T>` can report after the render ended.
- **Transparent overlay** (`AlphaOverlay`): the green screen path's twin - no picture, sound, music or camera metadata - with its own CPU encoder (ProRes 4444, VP9), so no GPU encoder is probed. Colors always BT.709.
- **Volume line** (`VolumeLine`): the preview applies it in `PlaybackSession`, the render as one `volume` filter after the join, which re-encodes the sound; stream copy applies only without a line.
- **Music**: clips are on the *output* timeline (after cuts), stored as edited and cut down only where played (`MusicTrack.Normalize`). A clip is added whole at the playhead and may run past the output's end (the rest is never played - the render's `-t` and the mixer cut it, `Normalize` keeps it), so moving it back brings the rest of the song with it. A clip's `DuckDb` lowers the recording's sound in the render (`DuckExpression`) and the preview (`MusicMixer.DuckDbAt`) - keep the two in step. Green screen renders carry no music.
- **Camera metadata**: ffmpeg can't mux `djmd`/`dbgi`, so `ICameraFormat.CopyMetadata` does it after ffmpeg at the box level. The serial number (first djmd sample, udta `©uid`) is removed unless explicitly kept.
- **Export marker**: a render's `comment` (`©cmt`) says program, version, `FileSummaryCache.FormatVersion`, tilt source and the license note (`ExportMarker`); it is always written - there is no setting to turn it off; comparing renders between releases reads it, so keep its shape stable. The camera's udta replaces ffmpeg's after the render, so `Mp4Comment.Carry` moves the comment into it - any other tag ffmpeg writes would be lost the same way.
