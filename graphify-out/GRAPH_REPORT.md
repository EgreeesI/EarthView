# Graph Report - EarthView  (2026-12-04)

## Corpus Check
- 27 files · ~25,314 words
- Verdict: corpus is large enough that graph structure adds value.
- Unclassified: 4 file(s) not represented in the graph (top: .ico 1, .frag 1, .vert 1)

## Summary
- 696 nodes · 1521 edges · 41 communities (29 shown, 12 thin omitted)
- Extraction: 95% EXTRACTED · 5% INFERRED · 0% AMBIGUOUS · INFERRED: 77 edges (avg confidence: 0.85)
- Token cost: 0 input · 0 output

## Community Hubs (Navigation)
- AdvancedSettingsDialog
- MainWindow.xaml.cs
- MainWindow.EnterWallpaper
- AppSettings
- WallpaperHost
- MainWindow
- GlobeRenderer
- CloudService
- Places
- EvtBuilder.Build
- IDesktopWallpaper
- Window
- ViewCamera
- Application
- MainWindow.SaveViewSoon
- RoutedEventArgs
- RadioButton
- RoutedPropertyChangedEventArgs
- MainWindow.Layer_Changed
- Favorite
- TExtension
- Grid
- Border
- MainWindow.MenuLayer_Click
- FavoriteItem
- EarthView.csproj
- StackPanel
- DockPanel
- Ellipse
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

## God Nodes (most connected - your core abstractions)
1. `MainWindow` - 127 edges
2. `Window` - 103 edges
3. `AppSettings` - 59 edges
4. `GlobeRenderer` - 38 edges
5. `CloudService` - 34 edges
6. `WallpaperHost` - 27 edges
7. `TextBlock` - 22 edges
8. `AdvancedSettingsDialog` - 19 edges
9. `IDesktopWallpaper` - 18 edges
10. `CloudOptions` - 16 edges

## Surprising Connections (you probably didn't know these)
- `Notes` --references--> `IDesktopWallpaper`  [INFERRED]
  README.md → src/EarthView/Services/DesktopWallpaper.cs
- `FavoriteItem` --references--> `Favorite`  [EXTRACTED]
  src/EarthView/MainWindow.xaml.cs → src/EarthView/Core/AppSettings.cs
- `AdvancedSettingsDialog` --references--> `AppSettings`  [EXTRACTED]
  src/EarthView/Dialogs.cs → src/EarthView/Core/AppSettings.cs
- `WallpaperSettingsDialog` --references--> `AppSettings`  [EXTRACTED]
  src/EarthView/Dialogs.cs → src/EarthView/Core/AppSettings.cs
- `MainWindow` --references--> `AppSettings`  [EXTRACTED]
  src/EarthView/MainWindow.xaml.cs → src/EarthView/Core/AppSettings.cs

## Import Cycles
- None detected.

## Communities (41 total, 12 thin omitted)

### Community 0 - "AdvancedSettingsDialog"
Cohesion: 0.06
Nodes (19): CloudOptions, GibsUrl, Online, RefreshHours, SourceUrl, UseGibs, AdvancedSettingsDialog, DarkDialog (+11 more)

### Community 1 - "MainWindow.xaml.cs"
Cohesion: 0.09
Nodes (5): EarthView.Services, EarthView, EarthView.Rendering, TexTool, EarthView.Core

### Community 2 - "MainWindow.EnterWallpaper"
Cohesion: 0.07
Nodes (10): DesktopWallpaper, DesktopWallpaperClass, Monitor, RECT, Height, Width, Log, FilePath (+2 more)

### Community 3 - "AppSettings"
Cohesion: 0.04
Nodes (47): AppSettings, AtmoColor, Atmosphere, AtmoStrength, CityLights, CloudOpacity, CloudRefreshHours, CloudResolution (+39 more)

### Community 4 - "WallpaperHost"
Cohesion: 0.11
Nodes (11): DarkTitleBar, WallpaperHost, EnumProc, IsActive, MonitorEnumProc, MonitorInfo, MONITORINFOEX, RECT (+3 more)

### Community 5 - "MainWindow"
Cohesion: 0.08
Nodes (8): MainWindow, AppTitle, AppVersion, CloudsOn, IsWallpaper, SimUtc, StartAsWallpaper, WallpaperDir

### Community 6 - "GlobeRenderer"
Cohesion: 0.09
Nodes (12): FrameParams, GlobeRenderer, DebugMode, HasPendingWork, InitError, Initialized, ShaderDir, Slot (+4 more)

### Community 7 - "CloudService"
Cohesion: 0.11
Nodes (8): CloudMap, CloudService, CacheDir, CachePath, GeoImage, LastSuccessUtc, MixPath, Options

### Community 8 - "Places"
Cohesion: 0.10
Nodes (10): Loc, Culture, IsEnglish, Lang, Place, DisplayCountry, DisplayName, Places (+2 more)

### Community 9 - "EvtBuilder.Build"
Cohesion: 0.11
Nodes (7): EvtBuilder, Bc1Encoder, EvtHeader, HeaderSize, Layers, ImageOps, Program

### Community 10 - "IDesktopWallpaper"
Cohesion: 0.08
Nodes (10): Building, Data sources and licenses, Download, EarthView, Features, Keyboard shortcuts, License, Notes (+2 more)

### Community 11 - "Window"
Cohesion: 0.13
Nodes (26): Coords, Foreground, Name, AtmoStrengthLabel, ClockText, CloudOpacityLabel, CloudStatus, DateText (+18 more)

### Community 12 - "ViewCamera"
Cohesion: 0.14
Nodes (8): SunMath, ViewCamera, AltitudeKm, Distance, HorizonDeg, Lat, Lon, TanHalf

### Community 14 - "Application"
Cohesion: 0.13
Nodes (11): Application, b, knob, PART_ContentHost, PART_Track, track, App, Border (+3 more)

### Community 16 - "RoutedEventArgs"
Cohesion: 0.18
Nodes (3): LiveButton, Speed1, Button

### Community 17 - "RadioButton"
Cohesion: 0.20
Nodes (9): LangEn, LangSk, Q0, Q1, Q2, SeasonAuto, SeasonSummer, SeasonWinter (+1 more)

### Community 18 - "RoutedPropertyChangedEventArgs"
Cohesion: 0.23
Nodes (6): AtmoStrengthSlider, CloudOpacitySlider, MilkyWayOpacitySlider, NightDarkSlider, TimeSlider, Slider

### Community 19 - "MainWindow.Layer_Changed"
Cohesion: 0.36
Nodes (9): ChkAtmo, ChkClouds, ChkGrid, ChkHome, ChkLights, ChkMilkyWay, ChkNightDark, ChkStars (+1 more)

### Community 20 - "Favorite"
Cohesion: 0.25
Nodes (5): Favorite, Distance, Lat, Lon, Name

### Community 22 - "Grid"
Cohesion: 0.29
Nodes (5): HomeMarker, MainArea, MiniMapHost, RootGrid, Grid

### Community 23 - "Border"
Cohesion: 0.29
Nodes (7): b, BottomPanel, ErrorPanel, GlobeOnlyHint, LoadingPanel, Sidebar, Border

### Community 24 - "MainWindow.MenuLayer_Click"
Cohesion: 0.38
Nodes (5): MenuClouds, MenuGlobeOnly, MenuGrid, MenuLights, MenuItem

### Community 25 - "FavoriteItem"
Cohesion: 0.33
Nodes (5): FavoriteItem, Coords, Fav, Foreground, Name

### Community 26 - "EarthView.csproj"
Cohesion: 0.40
Nodes (4): OpenTK (4.9.4), OpenTK.GLWpfControl (4.3.6), net8.0-windows, Microsoft.NET.Sdk

### Community 28 - "StackPanel"
Cohesion: 0.50
Nodes (4): AtmoOptions, Hud, ZoomButtons, StackPanel

### Community 29 - "DockPanel"
Cohesion: 0.50
Nodes (4): CloudOptions, MilkyWayOptions, NightDarkOptions, DockPanel

### Community 30 - "Ellipse"
Cohesion: 0.50
Nodes (4): MiniCenter, MiniHome, MiniSun, Ellipse

### Community 31 - "FavoritesList"
Cohesion: 0.67
Nodes (3): FavoritesList, SearchResults, ItemsControl

### Community 32 - "MiniMapOverlay"
Cohesion: 0.67
Nodes (3): MiniMapOverlay, Overlay, Canvas

## Knowledge Gaps
- **121 isolated node(s):** `Ellipse`, `Track`, `Name`, `Lat`, `Lon` (+116 more)
  These have ≤1 connection - possible missing edges or undocumented components. (Counts symbols only; 203 node(s) total have ≤1 connection when file, concept and rationale nodes are included.)
- **12 thin communities (<3 nodes) omitted from report** — run `graphify query` to explore isolated nodes.

## Suggested Questions
_Questions this graph is uniquely positioned to answer:_

- **Why does `MainWindow` connect `MainWindow` to `AdvancedSettingsDialog`, `MainWindow.xaml.cs`, `MainWindow.EnterWallpaper`, `AppSettings`, `GlobeRenderer`, `CloudService`, `Places`, `Window`, `ViewCamera`, `Loc.T`, `MainWindow.SaveViewSoon`, `RoutedEventArgs`, `RadioButton`, `RoutedPropertyChangedEventArgs`, `MainWindow.Layer_Changed`, `Grid`, `MainWindow.MenuLayer_Click`?**
  _High betweenness centrality (0.510) - this node is a cross-community bridge._
- **What connects `Ellipse`, `Track`, `Name` to the rest of the system?**
  _121 weakly-connected nodes found - possible documentation gaps or missing edges._
- **Should `AdvancedSettingsDialog` be split into smaller, more focused modules?**
  _Cohesion score 0.06120218579234973 - nodes in this community are weakly interconnected._
- **Why does `Window` connect `Window` to `AdvancedSettingsDialog`, `MainWindow`, `Places`, `MainWindow.SaveViewSoon`, `RoutedEventArgs`, `RadioButton`, `RoutedPropertyChangedEventArgs`, `MainWindow.Layer_Changed`, `Grid`, `Border`, `MainWindow.MenuLayer_Click`, `StackPanel`, `DockPanel`, `Ellipse`, `FavoritesList`, `MiniMapOverlay`, `AtmoSwatches`, `BottomRow`, `Gl`, `LoadingBar`, `MiniFootprint`, `MiniMap`, `SearchPopup`?**
  _High betweenness centrality (0.234) - this node is a cross-community bridge._
- **Should `MainWindow.xaml.cs` be split into smaller, more focused modules?**
  _Cohesion score 0.08821548821548822 - nodes in this community are weakly interconnected._
- **Why does `AppSettings` connect `AppSettings` to `AdvancedSettingsDialog`, `MainWindow.xaml.cs`, `MainWindow`, `CloudService`, `Places`, `Favorite`?**
  _High betweenness centrality (0.148) - this node is a cross-community bridge._
- **Should `MainWindow.EnterWallpaper` be split into smaller, more focused modules?**
  _Cohesion score 0.06547619047619048 - nodes in this community are weakly interconnected._