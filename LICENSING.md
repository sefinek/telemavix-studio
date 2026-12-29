# Licensing and video publication

## Using and sharing Telemavix Studio

The [PolyForm Noncommercial License 1.0.0](LICENSE) allows any noncommercial use.
You can add telemetry to a personal ride video and share it as a hobby project.
The license also allows the organizations listed under
[Noncommercial Organizations](LICENSE#noncommercial-organizations) to use the app
regardless of their funding or the obligations that come with it.

For commercial use outside those permissions, email
[contact@sefinek.net](mailto:contact@sefinek.net) before using the app. Examples
include selling videos, making them to earn ad revenue, creating sponsored or
promotional content, and editing for paying clients. Consider the purpose of each
project. A business ad is commercial even with ads disabled, and a monetized
channel can also carry personal work.

If you distribute the app or a permitted modification, include the license text
or its official URL, plus all applicable `Required Notice:` lines. Release packages
list bundled components in `THIRD-PARTY-NOTICES.txt` and include their licenses in
`licenses/`.

## Publishing videos with maps

Before publishing, make sure you have the rights to the footage, music, and logos
in your video, and that your map provider and plan allow video publication. Keep
the required map credits when you edit the footage or composite an overlay.

If a map with OpenStreetMap data is a major part of the video, the credit on the
map isn't enough: also include `openstreetmap.org/copyright` in the video
description or end credits.
[OpenStreetMap attribution guidelines](https://osmfoundation.org/wiki/Licence/Attribution_Guidelines)

- **MapTiler Cloud** allows videos for online channels with up to 100,000
  subscribers, subject to the plan and the service's tile download limits. Larger
  channels, television and cinema need a separate agreement, and the free plan is
  for non-commercial use only. Keep
  the credit on screen whenever the map is visible. Telemavix adds the logo. The
  terms also forbid exporting map content outside the service without written
  consent; ask MapTiler if you are unsure whether your video is covered.
  [MapTiler Cloud terms](https://www.maptiler.com/terms/cloud/)
- **Thunderforest and OpenTopoMap** publish map images under CC BY-SA. When you
  publish the map, give credit, link to the applicable license, and indicate any
  changes. If you publish an adaptation, share it under the same or a compatible
  license. Whether the video is an adaptation depends on how it uses the map.
  Thunderforest also forbids bulk and advance downloads without an eligible plan
  (Small Business or higher). Telemavix downloads the map of a route before it
  renders, so check that your plan covers this.
  [Thunderforest terms](https://www.thunderforest.com/terms/) ·
  [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/) ·
  [OpenTopoMap license information](https://github.com/der-stefan/OpenTopoMap#mapnik)
- **Esri** basemaps need your own ArcGIS Location Platform API key; Esri does not
  allow keys from ArcGIS Online accounts here. Using these maps, you have to follow
  the agreement. The
  agreement allows their use within your application and in an unalterable static
  form, forbids redistributing them to third parties, and does not mention videos. Get Esri's written confirmation before you
  publish one. A custom source on Esri's keyless public servers can be previewed,
  but Telemavix blocks video and still frame exports that include it.
  [ArcGIS Location Platform agreement](https://www.esri.com/content/dam/esrisites/en-us/media/legal/platform/platform-legal.pdf)
- **CARTO** allows static images of its maps for illustrative, editorial or
  documentary purposes. Its terms say nothing about videos and forbid bulk tile
  downloads. Get CARTO's permission before you publish a video with its maps.
  [CARTO basemap terms](https://carto.com/legal/basemap-terms/)

- **OpenFreeMap** is free without a key, for commercial use too, and allows saving
  an area in advance. Its terms don't mention videos. Keep the credit to
  OpenMapTiles and OpenStreetMap.
  [OpenFreeMap terms](https://openfreemap.org/tos/)

The export notice and render log flag sources whose terms need checking. If a
required key is missing, Telemavix leaves that map out of the video. A failed
tile download can leave a "Map unavailable" message in the video.

### Map tile cache

| Source | Disk cache in Telemavix |
| --- | --- |
| Esri and Stadia Maps | Tiles are never saved. |
| MapTiler | Tiles are reused for up to 7 days, less if the server's headers say so. |
| CARTO, Geoportal (GUGiK), OpenFreeMap, and OpenTopoMap | Tiles are reused for up to 7 days. |
| Thunderforest and custom servers Telemavix does not recognize | Tiles have no automatic expiration. |

Custom URLs on recognized hosts follow that host's rule. Telemavix skips
`tile.openstreetmap.org` and CyclOSM, whose policy prohibits prefetching route
tiles. As a precaution, it also skips the other maps on OpenStreetMap France's
servers (`*.openstreetmap.fr`, such as Humanitarian), which allow only moderate
traffic.
[OpenStreetMap tile policy](https://operations.osmfoundation.org/policies/tiles/),
[OpenStreetMap France usage policy](https://www.openstreetmap.fr/usage/)

Telemavix removes expired tiles while it runs. CARTO allows up to 30 days of
local caching and requires deletion when you stop using its service. If you
change or remove your CARTO or MapTiler key, Telemavix deletes the old tiles
right away. [CARTO terms](https://carto.com/legal/basemap-terms/)

To clear the cache yourself, delete `map-tiles` in the app's data folder
(`%LOCALAPPDATA%\Telemavix\map-tiles` on Windows). The Windows uninstaller clears
this folder when you remove Telemavix, along with the other caches the app can
rebuild (`cache`, `dji-keychains`, `benchmark`). Settings, presets, queue and logs stay.
