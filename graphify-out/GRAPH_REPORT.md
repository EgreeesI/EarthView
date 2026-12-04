# Graph Report - EarthView  (2026-12-04)

## Corpus Check
- 35 files · ~34,045 words
- Verdict: corpus is large enough that graph structure adds value.
- Unclassified: 7 file(s) not represented in the graph (top: .axaml 2, .config 1, .ico 1)

## Summary
- 906 nodes · 2222 edges · 52 communities (31 shown, 21 thin omitted)
- Extraction: 94% EXTRACTED · 6% INFERRED · 0% AMBIGUOUS · INFERRED: 134 edges (avg confidence: 0.85)
- Token cost: 0 input · 0 output

## Community Hubs (Navigation)
- MainWindow
- MainWindow.axaml.cs
- AdvancedSettingsDialog
- WallpaperHost
- AppSettings
- MainWindow
- Log.Write
- Places
- Application
- Window
- CloudService
- GlobeRenderer
- CloudService
- GlobeGlControl
- CloudOptions
- EvtBuilder.Build
- RoutedEventArgs
- CloudService.FetchGeoAsync
- RoutedPropertyChangedEventArgs
- RadioButton
- MainWindow.OnTick
- CloudMap
- Favorite
- DateTime
- MainWindow.SaveViewSoon
- MainWindow.Layer_Changed
- EarthView.Avalonia.csproj
- MainWindow.UpdateWallpaper
- Bc1Encoder
- Border
- EarthView.csproj
- MainWindow.MenuLayer_Click
- StackPanel
- Grid
- Ellipse
- Slot
- FavoritesList
- MiniMapOverlay
- TexTool.csproj
- AtmoSwatches
- BottomRow
- Gl
- LoadingBar
- MiniFootprint
- MiniMap
- SearchPopup
- SidebarColumn

## God Nodes (most connected - your core abstractions)
1. `MainWindow` - 127 edges
2. `Window` - 106 edges
3. `MainWindow` - 91 edges
4. `AppSettings` - 62 edges
5. `GlobeRenderer` - 40 edges
6. `CloudService` - 36 edges
7. `CloudService` - 32 edges
8. `WallpaperHost` - 27 edges
9. `AdvancedSettingsDialog` - 26 edges
10. `TextBlock` - 22 edges

## Surprising Connections (you probably didn't know these)
- `Notes` --references--> `IDesktopWallpaper`  [INFERRED]
  README.md → src/EarthView/Services/DesktopWallpaper.cs
- `DarkDialog` --inherits--> `Window`  [EXTRACTED]
  Avalonia/EarthView.Avalonia/Dialogs.cs → src/EarthView/MainWindow.xaml
- `AdvancedSettingsDialog` --references--> `AppSettings`  [EXTRACTED]
  Avalonia/EarthView.Avalonia/Dialogs.cs → src/EarthView/Core/AppSettings.cs
- `GlobeGlControl` --references--> `GlobeRenderer`  [EXTRACTED]
  Avalonia/EarthView.Avalonia/GlobeGlControl.cs → src/EarthView/Rendering/GlobeRenderer.cs
- `MainWindow` --references--> `AppSettings`  [EXTRACTED]
  Avalonia/EarthView.Avalonia/MainWindow.axaml.cs → src/EarthView/Core/AppSettings.cs

## Import Cycles
- None detected.

## Communities (52 total, 21 thin omitted)

### Community 0 - "MainWindow"
Cohesion: 0.06
Nodes (12): MainWindow, AppTitle, AppVersion, Renderer, SimUtc, ViewCamera, AltitudeKm, Distance (+4 more)

### Community 1 - "MainWindow.axaml.cs"
Cohesion: 0.05
Nodes (10): TExtension, Key, EarthView.Services, EarthView, EarthView.Rendering, TexTool, EarthView.Core, AutoStart (+2 more)

### Community 2 - "AdvancedSettingsDialog"
Cohesion: 0.05
Nodes (27): AdvancedSettingsDialog, ColorDialog, Value, ConfirmDialog, DarkDialog, Ok, HomeDialog, Lat (+19 more)

### Community 3 - "WallpaperHost"
Cohesion: 0.05
Nodes (21): Building, Data sources and licenses, Download, EarthView, Features, Keyboard shortcuts, License, Notes (+13 more)

### Community 4 - "AppSettings"
Cohesion: 0.04
Nodes (47): AppSettings, AtmoColor, Atmosphere, AtmoStrength, CityLights, CloudOpacity, CloudRefreshHours, CloudResolution (+39 more)

### Community 5 - "MainWindow"
Cohesion: 0.09
Nodes (8): MainWindow, AppTitle, AppVersion, CloudsOn, IsWallpaper, SimUtc, StartAsWallpaper, WallpaperDir

### Community 6 - "Log.Write"
Cohesion: 0.10
Nodes (10): DesktopWallpaper, DesktopWallpaperClass, Monitor, RECT, Height, Width, Log, FilePath (+2 more)

### Community 7 - "Places"
Cohesion: 0.11
Nodes (10): Loc, Culture, IsEnglish, Lang, Place, DisplayCountry, DisplayName, Places (+2 more)

### Community 8 - "Application"
Cohesion: 0.09
Nodes (12): App, Program, Application, b, knob, PART_Track, track, App (+4 more)

### Community 9 - "Window"
Cohesion: 0.13
Nodes (26): Coords, Foreground, Name, AtmoStrengthLabel, ClockText, CloudOpacityLabel, CloudStatus, DateText (+18 more)

### Community 10 - "CloudService"
Cohesion: 0.12
Nodes (6): CloudService, CacheDir, CachePath, LastSuccessUtc, MixPath, Options

### Community 11 - "GlobeRenderer"
Cohesion: 0.15
Nodes (7): GlobeRenderer, DebugMode, HasPendingWork, InitError, Initialized, ShaderDir, TexArray

### Community 12 - "CloudService"
Cohesion: 0.17
Nodes (7): CloudMap, CloudService, CacheDir, CachePath, LastSuccessUtc, MixPath, Options

### Community 13 - "GlobeGlControl"
Cohesion: 0.18
Nodes (5): GlobeGlControl, AvaloniaBindings, PixelHeight, PixelWidth, Renderer

### Community 14 - "CloudOptions"
Cohesion: 0.16
Nodes (8): MinInterval, CloudOptions, GibsUrl, Online, RefreshHours, SourceUrl, UseGibs, MinInterval

### Community 15 - "EvtBuilder.Build"
Cohesion: 0.21
Nodes (5): EvtBuilder, EvtHeader, HeaderSize, Layers, ImageOps

### Community 18 - "RoutedPropertyChangedEventArgs"
Cohesion: 0.23
Nodes (6): AtmoStrengthSlider, CloudOpacitySlider, MilkyWayOpacitySlider, NightDarkSlider, TimeSlider, Slider

### Community 19 - "RadioButton"
Cohesion: 0.24
Nodes (9): LangEn, LangSk, Q0, Q1, Q2, SeasonAuto, SeasonSummer, SeasonWinter (+1 more)

### Community 20 - "MainWindow.OnTick"
Cohesion: 0.17
Nodes (3): LiveButton, Speed1, Button

### Community 22 - "Favorite"
Cohesion: 0.18
Nodes (10): Favorite, Distance, Lat, Lon, Name, FavoriteItem, Coords, Fav (+2 more)

### Community 25 - "MainWindow.Layer_Changed"
Cohesion: 0.36
Nodes (9): ChkAtmo, ChkClouds, ChkGrid, ChkHome, ChkLights, ChkMilkyWay, ChkNightDark, ChkStars (+1 more)

### Community 26 - "EarthView.Avalonia.csproj"
Cohesion: 0.22
Nodes (8): Microsoft.NET.Sdk, net8.0, Avalonia (11.3.23), Avalonia.Controls.ColorPicker (11.3.23), Avalonia.Desktop (11.3.23), Avalonia.Fonts.Inter (11.3.23), Avalonia.Themes.Fluent (11.3.23), OpenTK.Graphics (4.9.4)

### Community 32 - "Border"
Cohesion: 0.29
Nodes (7): b, BottomPanel, ErrorPanel, GlobeOnlyHint, LoadingPanel, Sidebar, Border

### Community 33 - "EarthView.csproj"
Cohesion: 0.40
Nodes (4): OpenTK (4.9.4), OpenTK.GLWpfControl (4.3.6), net8.0-windows, Microsoft.NET.Sdk

### Community 34 - "MainWindow.MenuLayer_Click"
Cohesion: 0.60
Nodes (4): MenuClouds, MenuGrid, MenuLights, MenuItem

### Community 37 - "StackPanel"
Cohesion: 0.50
Nodes (4): AtmoOptions, Hud, ZoomButtons, StackPanel

### Community 38 - "Grid"
Cohesion: 0.50
Nodes (4): HomeMarker, MainArea, RootGrid, Grid

### Community 39 - "Ellipse"
Cohesion: 0.50
Nodes (4): MiniCenter, MiniHome, MiniSun, Ellipse

### Community 40 - "Slot"
Cohesion: 0.50
Nodes (4): Slot, DayA, DayB, Night

### Community 41 - "FavoritesList"
Cohesion: 0.67
Nodes (3): FavoritesList, SearchResults, ItemsControl

### Community 42 - "MiniMapOverlay"
Cohesion: 0.67
Nodes (3): MiniMapOverlay, Overlay, Canvas

## Knowledge Gaps
- **148 isolated node(s):** `Ok`, `Value`, `Value`, `PlaceName`, `Lat` (+143 more)
  These have ≤1 connection - possible missing edges or undocumented components. (Counts symbols only; 241 node(s) total have ≤1 connection when file, concept and rationale nodes are included.)
- **21 thin communities (<3 nodes) omitted from report** — run `graphify query` to explore isolated nodes.

## Suggested Questions
_Questions this graph is uniquely positioned to answer:_

- **Why does `MainWindow` connect `MainWindow` to `MainWindow`, `MainWindow.axaml.cs`, `AdvancedSettingsDialog`, `WallpaperHost`, `AppSettings`, `Log.Write`, `Places`, `Application`, `Window`, `CloudService`, `GlobeRenderer`, `CloudOptions`, `RoutedEventArgs`, `RoutedPropertyChangedEventArgs`, `RadioButton`, `MainWindow.OnTick`, `DateTime`, `MainWindow.SaveViewSoon`, `MainWindow.Layer_Changed`, `MainWindow.ExitWallpaper`, `MainWindow.RequestRender`, `MainWindow.UpdateWallpaper`, `MainWindow.MenuLayer_Click`, `MainWindow.Gl_Render`?**
  _High betweenness centrality (0.305) - this node is a cross-community bridge._
- **What connects `Ok`, `Value`, `Value` to the rest of the system?**
  _148 weakly-connected nodes found - possible documentation gaps or missing edges._
- **Should `MainWindow` be split into smaller, more focused modules?**
  _Cohesion score 0.05596801827527127 - nodes in this community are weakly interconnected._
- **Why does `MainWindow` connect `MainWindow` to `MainWindow.axaml.cs`, `WallpaperHost`, `AppSettings`, `MainWindow`, `MainWindow.Gl_Render`, `Places`, `Log.Write`, `Window`, `CloudService`, `GlobeRenderer`, `DateTime`, `MainWindow.UpdateWallpaper`?**
  _High betweenness centrality (0.210) - this node is a cross-community bridge._
- **Should `MainWindow.axaml.cs` be split into smaller, more focused modules?**
  _Cohesion score 0.050883898709985664 - nodes in this community are weakly interconnected._
- **Why does `Window` connect `Window` to `MainWindow`, `AdvancedSettingsDialog`, `MainWindow`, `Places`, `RoutedEventArgs`, `RoutedPropertyChangedEventArgs`, `RadioButton`, `MainWindow.OnTick`, `MainWindow.SaveViewSoon`, `MainWindow.Layer_Changed`, `MainWindow.RequestRender`, `Border`, `MainWindow.MenuLayer_Click`, `StackPanel`, `Grid`, `Ellipse`, `FavoritesList`, `MiniMapOverlay`, `AtmoSwatches`, `BottomRow`, `Gl`, `LoadingBar`, `MiniFootprint`, `MiniMap`, `SearchPopup`, `SidebarColumn`?**
  _High betweenness centrality (0.200) - this node is a cross-community bridge._
- **Should `AdvancedSettingsDialog` be split into smaller, more focused modules?**
  _Cohesion score 0.05225885225885226 - nodes in this community are weakly interconnected._