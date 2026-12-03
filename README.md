# EarthView

🇸🇰 [Slovenská verzia](README.sk.md)

[![Latest release](https://img.shields.io/github/v/release/EgreeesI/EarthView?label=release)](https://github.com/EgreeesI/EarthView/releases/latest)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)
![Platform: Windows 10/11](https://img.shields.io/badge/platform-Windows%2010%2F11-0078D6)
![Linux & macOS: coming soon](https://img.shields.io/badge/Linux%20%26%20macOS-coming%20soon-orange)

> [!IMPORTANT]
> **Linux and macOS versions are in preparation.** EarthView currently runs on Windows 10/11 (64-bit).
> Native builds for Linux and macOS are planned for an upcoming release – watch or star the repository to be notified.

![EarthView](docs/screenshot.png)

A Windows 11 app that shows the Earth as seen from a satellite in space, with **real-time sunlight**, **live cloud cover** and **city lights at night**. It can also run as a **live desktop wallpaper**.

> The user interface is available in **English** and **Slovak** (switch in the side panel).

## Download

Get the ready-to-run portable version from **[Releases](https://github.com/EgreeesI/EarthView/releases/latest)** – download the ZIP, extract it and run `Start EarthView.cmd`. No installation needed (Windows 10/11, 64-bit). See `MANUAL-EN.txt` inside the ZIP.

## Gallery

| | |
|---|---|
| ![Europe and Africa](docs/gallery/europe-africa.jpg) | ![The Americas](docs/gallery/americas.jpg) |
| Europe and Africa – live clouds and the terminator | The Americas – clouds from GOES-East/West |
| ![City lights at night](docs/gallery/city-lights-night.jpg) | ![Milky Way](docs/gallery/milky-way.jpg) |
| Darker night side with city lights | The Milky Way behind the Earth |

## Features

- **Realistic lighting:** the Sun's position is computed with the NOAA algorithm (accuracy ~0.01°). The terminator has a soft twilight transition, water reflects a sun glint, and the atmosphere scatters light at the edge of the disc.
- **High resolution:** NASA Blue Marble Next Generation, 21,600 × 10,800 px (500 m per pixel). The globe is ray-traced per pixel on the GPU, so it stays sharp at every zoom level.
- **Seasons:** the app blends smoothly between the bundled months (January and July by default), so snow and vegetation match the date.
- **Live clouds:** a global cloud map from EUMETSAT satellites, updated every 3 hours, completed outside Meteosat coverage with GOES-East, GOES-West and Himawari infrared imagery (NASA GIBS). Without internet the last downloaded map is used.
- **City lights:** NASA Black Marble 2016.
- **Choose your view:** drag to rotate, scroll to zoom, double-click to center, search for a city or coordinates, save favorite views, or click the day/night map.
- **Time control:** live time, an offset of ±24 h, and time-lapse at ×60 / ×600 / ×3600.
- **My location:** entered manually; shows a marker and local sunrise and sunset times.
- **Globe only** (key `H`): hides all controls.
- **Languages:** English and Slovak, chosen automatically from Windows on first start and switchable in the side panel.
- **Atmosphere:** light scattering with a blue haze toward the limb and a glowing rim; color and visibility are adjustable.
- **Clouds:** visibility slider (0–100 %) and cloud shadows on the surface.
- **Milky Way:** our galaxy in its real position on the sky, turning with the stars; visibility slider.
- **Darker night side:** removes the bluish glow of the night texture while city lights stay; intensity slider.
- **Live wallpaper** (key `W`): the globe is rendered at the monitor's resolution and set as the Windows wallpaper, refreshed every 30 s – 5 min. Controlled from the tray icon; can start automatically with Windows.

## Keyboard shortcuts

| Key | Action |
|---|---|
| `H` | Globe only / show controls |
| `Esc` | Leave globe-only or full-screen mode |
| `F11` | Full screen |
| `W` | Live wallpaper |
| `F9` | Diagnostics (debug views) |
| `L` | Back to live time |
| `C` | Clouds on/off |
| `G` | Grid |
| `+` / `−` | Zoom in / out |
| Arrow keys | Rotate |

## Building

You need:

1. **Windows 10/11 x64** and a graphics card with OpenGL 3.3 (any common card from the last ~10 years).
2. **.NET SDK 8**: `winget install Microsoft.DotNet.SDK.8`
3. Optionally **Inno Setup 6** for the installer (`winget install JRSoftware.InnoSetup`) – otherwise the build script downloads a portable copy.

Then run in PowerShell from this folder:

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

The script:

1. downloads the NASA textures (~80 MB, first run only),
2. splits them into tiles and compresses them to BC1 with mipmaps (takes a few minutes),
3. builds the app (self-contained, no .NET runtime needed on the target PC),
4. creates `dist\EarthView-<version>-portable.zip` and the installer `dist\EarthView-<version>-Setup.exe`
   (if Inno Setup is not installed, a portable copy is downloaded automatically).

The version number comes from `<Version>` in `src/EarthView/EarthView.csproj`; every change is recorded in [CHANGELOG.md](CHANGELOG.md).

To bundle more months, for example: `.\build.ps1 -Months 1,4,7,10`. Each month adds ~155 MB.

For quick development, after the first run of the script open `EarthView.sln` in Visual Studio or run `dotnet run --project src\EarthView`. The `data\` folder is copied automatically.

## Project structure

```
src/EarthView/
  Core/          Sun position math, camera, texture format, settings, place list, translations (Loc.cs)
  Rendering/     OpenGL renderer + shaders (globe.frag = the whole look of the Earth)
  Services/      clouds, live wallpaper (IDesktopWallpaper), tray icon, autostart, logging
  MainWindow     user interface ("Mission Control" design)
tools/TexTool/   texture preparation at build time
installer/       Inno Setup script
release/         start scripts and manuals for the portable ZIP
docs/            screenshot and gallery images
graphify-out/    code graph of the project (Graphify)
```

Settings are stored in `%APPDATA%\EarthView\settings.json` and the cloud cache in `%LOCALAPPDATA%\EarthView`.

## Data sources and licenses

- **NASA Blue Marble Next Generation** (Reto Stöckli, NASA Earth Observatory) and **NASA Black Marble 2016**: public domain (US Government work).
- **Clouds:** *Contains modified EUMETSAT data.* Processed by the [live-cloud-maps](https://github.com/matteason/live-cloud-maps) project (CC0). The app downloads at most once every 3 hours. Areas outside Meteosat coverage are filled with GOES-East, GOES-West and Himawari infrared imagery from [NASA GIBS](https://earthdata.nasa.gov/gibs).

## Changelog

Every update raises the version number and is listed in [CHANGELOG.md](CHANGELOG.md) and in the notes of each [release](https://github.com/EgreeesI/EarthView/releases).

## License

The source code is released under the [MIT License](LICENSE). The texture and cloud data come from third parties – see [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).

## Notes

- **Wallpaper mode** uses the official Windows `IDesktopWallpaper` API, so it works on all versions of Windows 10/11 (including 24H2+) and on each monitor separately. The original wallpaper is restored on exit.
- **Diagnostics:** `F9` cycles through texture debug views; a runtime log is written to `earthview.log` next to the program. The shader in the `shaders\` folder can be edited while the app is running.
- On a weaker graphics card, choose the 10K or 5K texture resolution in the side panel. It saves GPU memory: 21K ≈ 400 MB, 10K ≈ 100 MB.

## Code graph

![EarthView code graph](graphify-out/graph.png)

Map of classes, methods and their relations in the source code (interactive version: [`graphify-out/graph.html`](graphify-out/graph.html), summary: [`GRAPH_REPORT.md`](graphify-out/GRAPH_REPORT.md)).
Generated with **[Graphify](https://github.com/Graphify-Labs/graphify)** (graphify.com, Apache-2.0) using local AST extraction – no source code was sent to any external service.
