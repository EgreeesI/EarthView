# EarthView – cross-platform version (Avalonia UI)

**Status: preview (2.0.0).** The same EarthView – real-time globe, live clouds, city lights, atmosphere, stars and the
Milky Way – built with [Avalonia UI](https://avaloniaui.net/) so that it runs on **Windows and Linux** (macOS planned).

The original Windows (WPF) app in `../src/EarthView` is unchanged. This project only *links* its platform-independent
parts, so both versions always render the same way:

| Shared with the WPF app (linked, not copied) | Avalonia-specific (this folder) |
|---|---|
| `Core/` – sun math, camera, places, settings, translations | `MainWindow.axaml` – the "Mission Control" user interface |
| `Rendering/GlobeRenderer.cs` + `globe.frag` shader | `GlobeGlControl.cs` – OpenGL surface (OpenTK on Avalonia) |
| `Services/Log.cs` | `Services/CloudService.cs` – same logic, images via SkiaSharp |

Not yet available in this version: live desktop wallpaper, tray icon and autostart (planned).

## Run in Docker on Windows 11

Requirements: Docker Desktop (WSL 2 backend) and the textures in `..\data` (created by `..\build.ps1`).

```powershell
cd Avalonia
.\docker-build.ps1          # builds the image earthview:2.0.0 (first time: a few minutes)
.\docker-run-browser.ps1    # starts it and opens http://localhost:6080 in your browser
.\docker-stop.ps1           # stops it
```

- **Browser mode** (recommended): a virtual Linux screen streamed with noVNC. Works everywhere; only reachable from
  this computer (`127.0.0.1:6080`).
- **Window mode** (experimental): `.\docker-run-wslg.ps1` shows the Linux window directly on the Windows desktop via WSLg.
- The container has no GPU access, so OpenGL runs in software (Mesa llvmpipe). If it feels slow, choose the 5K or 10K
  texture resolution in the side panel.
- Settings and the cloud cache are kept in the Docker volume `earthview-home`.

## Build natively (without Docker)

```powershell
.\build-avalonia.ps1                    # Windows  -> publish\win-x64\EarthView.exe
.\build-avalonia.ps1 -Runtime linux-x64 # Linux    -> publish\linux-x64\EarthView
```

On Linux the app needs an X11 or XWayland session with OpenGL 3.3 (any current Mesa or GPU driver).

---

## Slovensky – stručne

Multiplatformová verzia EarthView (Windows, Linux, neskôr macOS). Pôvodná WPF aplikácia ostáva bez zmeny – jadro,
renderer a shader sa sem len pripájajú, takže obe verzie kreslia rovnako.

**Docker na Windows 11:** spusti Docker Desktop, potom v priečinku `Avalonia`:
`.\docker-build.ps1` (postaví obraz) → `.\docker-run-browser.ps1` (otvorí EarthView v prehliadači na
http://localhost:6080) → `.\docker-stop.ps1` (zastaví). Okno priamo vo Windows cez WSLg skús cez `.\docker-run-wslg.ps1`.
Živá tapeta, ikona v lište a autoštart v tejto verzii zatiaľ nie sú.
