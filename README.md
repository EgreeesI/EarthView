# EarthView

🇸🇰 [Slovenská verzia](README.sk.md)

![EarthView](docs/screenshot.png)

A Windows 11 app that shows the Earth as seen from a satellite in space, with **real-time sunlight**, **live cloud cover** and **city lights at night**. It can also run as a **live desktop wallpaper**.

> The user interface is currently in Slovak.

## Features

- **Realistic lighting:** the Sun's position is computed with the NOAA algorithm (accuracy ~0.01°). The terminator has a soft twilight transition, water reflects a sun glint, and the atmosphere scatters light at the edge of the disc.
- **High resolution:** NASA Blue Marble Next Generation, 21,600 × 10,800 px (500 m per pixel). The globe is ray-traced per pixel on the GPU, so it stays sharp at every zoom level.
- **Seasons:** the app blends smoothly between the bundled months (January and July by default), so snow and vegetation match the date.
- **Live clouds:** a global cloud map from EUMETSAT satellites, updated every 3 hours. Without internet the last downloaded map is used.
- **City lights:** NASA Black Marble 2016.
- **Choose your view:** drag to rotate, scroll to zoom, double-click to center, search for a city or coordinates, save favorite views, or click the day/night map.
- **Time control:** live time, an offset of ±24 h, and time-lapse at ×60 / ×600 / ×3600.
- **My location:** entered manually; shows a marker and local sunrise and sunset times.
- **Globe only** (key `H`): hides all controls.
- **Atmosphere:** light scattering with a blue haze toward the limb and a glowing rim; color and visibility are adjustable.
- **Clouds:** visibility slider (0–100 %) and cloud shadows on the surface.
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
3. Optionally **Inno Setup 6** for the installer: `winget install JRSoftware.InnoSetup`

Then run in PowerShell from this folder:

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

The script:

1. downloads the NASA textures (~80 MB, first run only),
2. splits them into tiles and compresses them to BC1 with mipmaps (takes a few minutes),
3. builds the app (self-contained, no .NET runtime needed on the target PC),
4. creates `dist\EarthView-Setup.exe` (or `dist\EarthView-portable.zip` if Inno Setup is not installed).

To bundle more months, for example: `.\build.ps1 -Months 1,4,7,10`. Each month adds ~155 MB.

For quick development, after the first run of the script open `EarthView.sln` in Visual Studio or run `dotnet run --project src\EarthView`. The `data\` folder is copied automatically.

## Project structure

```
src/EarthView/
  Core/          Sun position math, camera, texture format, settings, place list
  Rendering/     OpenGL renderer + shaders (globe.frag = the whole look of the Earth)
  Services/      clouds, live wallpaper (IDesktopWallpaper), tray icon, autostart, logging
  MainWindow     user interface ("Mission Control" design)
tools/TexTool/   texture preparation at build time
installer/       Inno Setup script
navrhy/          design mock-ups and preview renders
```

Settings are stored in `%APPDATA%\EarthView\settings.json` and the cloud cache in `%LOCALAPPDATA%\EarthView`.

## Data sources and licenses

- **NASA Blue Marble Next Generation** (Reto Stöckli, NASA Earth Observatory) and **NASA Black Marble 2016**: public domain (US Government work).
- **Clouds:** *Contains modified EUMETSAT data.* Processed by the [live-cloud-maps](https://github.com/matteason/live-cloud-maps) project (CC0). The app downloads at most once every 3 hours.

## License

The source code is released under the [MIT License](LICENSE). The texture and cloud data come from third parties – see [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).

## Notes

- **Wallpaper mode** uses the official Windows `IDesktopWallpaper` API, so it works on all versions of Windows 10/11 (including 24H2+) and on each monitor separately. The original wallpaper is restored on exit.
- **Diagnostics:** `F9` cycles through texture debug views; a runtime log is written to `earthview.log` next to the program. The shader in the `shaders\` folder can be edited while the app is running.
- On a weaker graphics card, choose the 10K or 5K texture resolution in the side panel. It saves GPU memory: 21K ≈ 400 MB, 10K ≈ 100 MB.
