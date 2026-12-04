# Changelog

All notable changes to EarthView are recorded here. Every update raises the version number
([Semantic Versioning](https://semver.org/): new feature → minor, fix → patch), and each GitHub
Release lists the changes since the previous release. Versions 1.1.0–1.3.1 were developed
between public releases and are published together in release 1.4.0.

## [1.5.0] – 2026-12-04

### Added
- **Advanced settings** (button at the bottom of the side panel, below *Wallpaper settings*, and in the right-click menu):
  - turn downloading of live clouds on or off (offline mode uses the last saved or bundled map),
  - cloud map URL (template with `{w}` and `{h}`), map resolution 2048 / 4096 / 8192,
  - how often to download (1–24 h) and a *Download now* button,
  - NASA GIBS gap filling on/off and its service URL,
  - globe exposure (brightness),
  - paths to the cloud cache, settings and log file with *Open* buttons,
  - *Defaults* restores all of them.
- The same dialog in the cross-platform Avalonia version (2.0.0 preview, folder `Avalonia/`).

### Changed
- *Wallpaper settings* (monitor, refresh, globe size, start with Windows) open in their own window from a button
  instead of a fold-out panel.

## [1.4.0] – 2026-12-03

### Fixed
- **Clouds stretched into horizontal streaks** over the Americas, the Pacific and East Asia.
  The cloud source currently covers only the Meteosat area and fills the rest by smearing the edges.
  Areas outside Meteosat coverage are now filled with infrared imagery from **GOES-East, GOES-West and
  Himawari** (NASA GIBS), blended smoothly by viewing angle. Incomplete satellite frames are skipped
  automatically. The globe, mini-map and live wallpaper all use the completed map.
- The credits line and cloud status now name NASA GIBS as a cloud data source.
- New English screenshot in the README.

## [1.3.1] – 2026-12-03

### Fixed
- `build.ps1`: when Inno Setup is not installed, a portable Inno Setup is downloaded automatically
  (NuGet, SHA-256 verified) – no installation or admin rights needed.
- `build.ps1`: clear message when EarthView is still running from `publish\`; a locked `publish`
  folder (open in Explorer/terminal) no longer stops the build.

### Changed
- The portable ZIP is now always created, with start scripts, manuals and license at the top level
  and the app in the `EarthView\` subfolder.
- Installer is bilingual (English/Slovak), shows the MIT license and names the author.
- Version number is taken from `EarthView.csproj` and shown in the window title and file names.

## [1.3.0] – 2026-12-03

### Added
- **Darker night side** switch with a **darkness intensity** slider (0–100 %). It removes the bluish
  base of the night texture while city lights keep shining.

### Changed
- Sliders and options that belong to a layer (clouds, atmosphere, Milky Way, darker night) are greyed
  out and disabled while the layer is switched off.

## [1.2.0] – 2026-12-03

### Added
- **Milky Way** layer: our galaxy in its real position on the sky, rotating together with the stars,
  with star clouds and dark dust lanes. Switch plus visibility slider (0–100 %).
- Code graph of the project generated with [Graphify](https://github.com/safishamsi/graphify) in `graphify-out/`.

## [1.1.0] – 2026-12-03

### Added
- **English user interface** with a language switch (English / Slovak). The default follows the
  Windows display language.
- MIT license; third-party data notices moved to `THIRD_PARTY_NOTICES.md`.

### Fixed
- Invisible text in the right-click menu of saved views.
- Flickering of some stars while the view moves.

## 1.0.0 – 2026-12-03

First public version: real-time globe with sunlight, live clouds, city lights, 3D atmosphere,
stars, saved views, time travel, full screen, globe-only mode and live desktop wallpaper.

[1.5.0]: https://github.com/EgreeesI/EarthView/releases/tag/v1.5.0
[1.4.0]: https://github.com/EgreeesI/EarthView/releases/tag/v1.4.0
