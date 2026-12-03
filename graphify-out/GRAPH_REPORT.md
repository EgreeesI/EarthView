# Graph Report - EarthView  (2026-12-03)

## Corpus Check
- 26 files · ~23,045 words
- Verdict: corpus is large enough that graph structure adds value.
- Unclassified: 4 file(s) not represented in the graph (top: .ico 1, .frag 1, .vert 1)

## Summary
- 666 nodes · 1428 edges · 47 communities (27 shown, 20 thin omitted)
- Extraction: 95% EXTRACTED · 5% INFERRED · 0% AMBIGUOUS · INFERRED: 68 edges (avg confidence: 0.85)
- Token cost: 0 input · 0 output

## Community Hubs (Navigation)
- MainWindow.xaml.cs
- IDesktopWallpaper
- CloudService
- WallpaperHost
- AppSettings
- Loc.T
- GlobeRenderer
- EvtBuilder.Build
- Window
- MainWindow
- Places
- FavoriteItem
- Application
- AppSettings.Save
- Slider
- MainWindow.Layer_Changed
- LiveButton
- Favorite
- Border
- IDesktopWallpaper
- GlobeHost
- Grid
- EarthView.csproj
- StackPanel
- MainWindow.MenuLayer_Click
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
- RefreshGroup
- SearchPopup
- WallpaperExpander
- TExtension
- DockPanel

## God Nodes (most connected - your core abstractions)
1. `MainWindow` - 128 edges
2. `Window` - 109 edges
3. `AppSettings` - 50 edges
4. `GlobeRenderer` - 38 edges
5. `CloudService` - 28 edges
6. `WallpaperHost` - 27 edges
7. `TextBlock` - 23 edges
8. `IDesktopWallpaper` - 18 edges
9. `ViewCamera` - 16 edges
10. `EarthView.Core` - 14 edges

## Surprising Connections (you probably didn't know these)
- `Notes` --references--> `IDesktopWallpaper`  [INFERRED]
  README.md → src/EarthView/Services/DesktopWallpaper.cs
- `FavoriteItem` --references--> `Favorite`  [EXTRACTED]
  src/EarthView/MainWindow.xaml.cs → src/EarthView/Core/AppSettings.cs
- `MainWindow` --references--> `AppSettings`  [EXTRACTED]
  src/EarthView/MainWindow.xaml.cs → src/EarthView/Core/AppSettings.cs
- `MainWindow` --references--> `ViewCamera`  [EXTRACTED]
  src/EarthView/MainWindow.xaml.cs → src/EarthView/Core/ViewCamera.cs
- `DarkDialog` --inherits--> `Window`  [EXTRACTED]
  src/EarthView/Dialogs.cs → src/EarthView/MainWindow.xaml

## Import Cycles
- None detected.

## Communities (47 total, 20 thin omitted)

### Community 0 - "MainWindow.xaml.cs"
Cohesion: 0.08
Nodes (6): EarthView.Services, EarthView, EarthView.Rendering, TexTool, EarthView.Core, AutoStart

### Community 1 - "IDesktopWallpaper"
Cohesion: 0.08
Nodes (9): DesktopWallpaper, DesktopWallpaperClass, Monitor, RECT, Height, Width, Log, PathName (+1 more)

### Community 2 - "CloudService"
Cohesion: 0.11
Nodes (7): SunMath, CloudMap, CloudService, CachePath, GeoImage, LastSuccessUtc, MixPath

### Community 3 - "WallpaperHost"
Cohesion: 0.11
Nodes (11): DarkTitleBar, WallpaperHost, EnumProc, IsActive, MonitorEnumProc, MonitorInfo, MONITORINFOEX, RECT (+3 more)

### Community 4 - "AppSettings"
Cohesion: 0.05
Nodes (42): AppSettings, AtmoColor, Atmosphere, AtmoStrength, CityLights, CloudOpacity, CloudResolution, Clouds (+34 more)

### Community 5 - "Loc.T"
Cohesion: 0.15
Nodes (9): DarkDialog, HomeDialog, Lat, Lon, PlaceName, TextPrompt, Value, SidebarColumn (+1 more)

### Community 6 - "GlobeRenderer"
Cohesion: 0.06
Nodes (19): ViewCamera, AltitudeKm, Distance, HorizonDeg, Lat, Lon, TanHalf, FrameParams (+11 more)

### Community 7 - "EvtBuilder.Build"
Cohesion: 0.11
Nodes (7): EvtBuilder, Bc1Encoder, EvtHeader, HeaderSize, Layers, ImageOps, Program

### Community 8 - "Window"
Cohesion: 0.13
Nodes (27): Coords, Foreground, Name, AtmoStrengthLabel, ClockText, CloudOpacityLabel, CloudStatus, DateText (+19 more)

### Community 9 - "MainWindow"
Cohesion: 0.10
Nodes (8): MainWindow, AppTitle, AppVersion, CloudsOn, IsWallpaper, SimUtc, StartAsWallpaper, WallpaperDir

### Community 10 - "Places"
Cohesion: 0.11
Nodes (10): Loc, Culture, IsEnglish, Lang, Place, DisplayCountry, DisplayName, Places (+2 more)

### Community 11 - "FavoriteItem"
Cohesion: 0.33
Nodes (5): FavoriteItem, Coords, Fav, Foreground, Name

### Community 13 - "Application"
Cohesion: 0.13
Nodes (11): Application, b, knob, PART_ContentHost, PART_Track, track, App, Border (+3 more)

### Community 14 - "AppSettings.Save"
Cohesion: 0.23
Nodes (10): LangEn, LangSk, Q0, Q1, Q2, SeasonAuto, SeasonSummer, SeasonWinter (+2 more)

### Community 16 - "Slider"
Cohesion: 0.29
Nodes (7): AtmoStrengthSlider, CloudOpacitySlider, GlobeSize, MilkyWayOpacitySlider, NightDarkSlider, TimeSlider, Slider

### Community 18 - "MainWindow.Layer_Changed"
Cohesion: 0.26
Nodes (11): ChkAtmo, ChkAutostart, ChkAutostartWallpaper, ChkClouds, ChkGrid, ChkHome, ChkLights, ChkMilkyWay (+3 more)

### Community 21 - "Favorite"
Cohesion: 0.22
Nodes (5): Favorite, Distance, Lat, Lon, Name

### Community 22 - "Border"
Cohesion: 0.29
Nodes (7): b, BottomPanel, ErrorPanel, GlobeOnlyHint, LoadingPanel, Sidebar, Border

### Community 24 - "IDesktopWallpaper"
Cohesion: 0.08
Nodes (10): Building, Data sources and licenses, Download, EarthView, Features, Keyboard shortcuts, License, Notes (+2 more)

### Community 26 - "Grid"
Cohesion: 0.40
Nodes (5): HomeMarker, MainArea, MiniMapHost, RootGrid, Grid

### Community 27 - "EarthView.csproj"
Cohesion: 0.40
Nodes (4): OpenTK (4.9.4), OpenTK.GLWpfControl (4.3.6), net8.0-windows, Microsoft.NET.Sdk

### Community 28 - "StackPanel"
Cohesion: 0.40
Nodes (5): AtmoOptions, Hud, MonitorList, ZoomButtons, StackPanel

### Community 29 - "MainWindow.MenuLayer_Click"
Cohesion: 0.47
Nodes (5): MenuClouds, MenuGlobeOnly, MenuGrid, MenuLights, MenuItem

### Community 30 - "Ellipse"
Cohesion: 0.50
Nodes (4): MiniCenter, MiniHome, MiniSun, Ellipse

### Community 32 - "FavoritesList"
Cohesion: 0.67
Nodes (3): FavoritesList, SearchResults, ItemsControl

### Community 33 - "MiniMapOverlay"
Cohesion: 0.67
Nodes (3): MiniMapOverlay, Overlay, Canvas

### Community 45 - "DockPanel"
Cohesion: 0.50
Nodes (4): CloudOptions, MilkyWayOptions, NightDarkOptions, DockPanel

## Knowledge Gaps
- **111 isolated node(s):** `Ellipse`, `ScrollViewer`, `Track`, `Name`, `Lat` (+106 more)
  These have ≤1 connection - possible missing edges or undocumented components. (Counts symbols only; 191 node(s) total have ≤1 connection when file, concept and rationale nodes are included.)
- **20 thin communities (<3 nodes) omitted from report** — run `graphify query` to explore isolated nodes.

## Suggested Questions
_Questions this graph is uniquely positioned to answer:_

- **Why does `MainWindow` connect `MainWindow` to `MainWindow.xaml.cs`, `IDesktopWallpaper`, `CloudService`, `WallpaperHost`, `AppSettings`, `GlobeRenderer`, `Window`, `Places`, `AppSettings.Save`, `AppSettings.Save`, `MainWindow.RequestRender`, `RoutedEventArgs`, `MainWindow.Layer_Changed`, `Loc.T`, `Favorite`, `MainWindow.BuildAtmoSwatches`, `GlobeHost`, `MainWindow.MenuLayer_Click`, `MainWindow.Gl_Render`?**
  _High betweenness centrality (0.554) - this node is a cross-community bridge._
- **What connects `Ellipse`, `ScrollViewer`, `Track` to the rest of the system?**
  _111 weakly-connected nodes found - possible documentation gaps or missing edges._
- **Should `MainWindow.xaml.cs` be split into smaller, more focused modules?**
  _Cohesion score 0.08311688311688312 - nodes in this community are weakly interconnected._
- **Why does `Window` connect `Window` to `Loc.T`, `MainWindow`, `Places`, `AppSettings.Save`, `AppSettings.Save`, `MainWindow.RequestRender`, `Slider`, `RoutedEventArgs`, `MainWindow.Layer_Changed`, `LiveButton`, `Border`, `GlobeHost`, `Grid`, `StackPanel`, `MainWindow.MenuLayer_Click`, `Ellipse`, `FavoritesList`, `MiniMapOverlay`, `AtmoSwatches`, `BottomRow`, `Gl`, `LoadingBar`, `MiniFootprint`, `MiniMap`, `RefreshGroup`, `SearchPopup`, `WallpaperExpander`, `DockPanel`?**
  _High betweenness centrality (0.261) - this node is a cross-community bridge._
- **Should `IDesktopWallpaper` be split into smaller, more focused modules?**
  _Cohesion score 0.07862679955703211 - nodes in this community are weakly interconnected._
- **Why does `AppSettings` connect `AppSettings` to `MainWindow.xaml.cs`, `MainWindow`, `Places`, `AppSettings.Save`, `Favorite`?**
  _High betweenness centrality (0.131) - this node is a cross-community bridge._
- **Should `CloudService` be split into smaller, more focused modules?**
  _Cohesion score 0.10796221322537113 - nodes in this community are weakly interconnected._