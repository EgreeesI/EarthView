using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using EarthView.Core;
using EarthView.Rendering;
using EarthView.Services;
using SkiaSharp;
using Point = Avalonia.Point;
using Vector3 = System.Numerics.Vector3;

namespace EarthView;

/// <summary>
/// Hlavné okno – Avalonia port rozhrania „Riadiace centrum“ z WPF verzie (src/EarthView/MainWindow.xaml.cs).
/// Vykresľovanie, výpočty a dáta sú zdieľané; tu je len používateľské rozhranie.
/// </summary>
public partial class MainWindow : Window
{
    readonly AppSettings _s;
    readonly ViewCamera _cam = new();
    readonly FrameParams _frame = new();
    readonly CloudService _clouds;
    readonly DispatcherTimer _tick = new() { Interval = TimeSpan.FromSeconds(1) };
    readonly string _dataDir = Path.Combine(AppContext.BaseDirectory, "data");
    GlobeRenderer Renderer => Gl.Renderer;
    CancellationTokenSource? _loadCts;
    bool _ui;          // true = práve sa nastavuje rozhranie z kódu (nereagovať na udalosti)
    bool _glReady;

    // čas
    TimeSpan _offset = TimeSpan.Zero;
    double _speed = 1;
    DateTime _lastFrameReal = DateTime.UtcNow;

    // režimy
    bool _globeOnly, _fullscreen;
    WindowState _prevState;

    // interakcia
    Point? _dragStart; Point _lastMouse;
    bool _animating;
    Vector3 _animFrom, _animTo; double _animDistFrom, _animDistTo; DateTime _animStart; double _animDuration;

    // denné textúry (mesiace)
    readonly List<(int month, string path)> _dayFiles = new();
    (int a, int b) _loadedPair = (-1, -1);
    int _loadTotal, _loadIndex;

    // minimapa
    const int MapW = 720, MapH = 360;
    byte[]? _mapDay, _mapNight;   // BGRA
    byte[]? _mapClouds;           // 1 B/px
    Vector3[]? _mapVecs;
    WriteableBitmap? _mapBitmap;
    DateTime _lastMapUpdate = DateTime.MinValue;
    bool _mapDirty = true;

    public static string AppVersion
    {
        get
        {
            var v = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version;
            return v == null ? "" : $"{v.Major}.{v.Minor}.{v.Build}";
        }
    }
    static string AppTitle => $"EarthView {AppVersion}";

    public MainWindow()
    {
        _s = AppSettings.Load();
        Loc.Init(_s.Language);           // jazyk musí byť nastavený pred načítaním XAML
        InitializeComponent();
        Title = AppTitle;

        _cam.Lat = _s.ViewLat; _cam.Lon = _s.ViewLon;
        _cam.Distance = Math.Clamp(_s.ViewDistance, ViewCamera.MinDistance, ViewCamera.MaxDistance);
        Width = Math.Max(MinWidth, _s.WinWidth); Height = Math.Max(MinHeight, _s.WinHeight);
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        var args = Environment.GetCommandLineArgs();
        if (_s.WinMaximized || args.Contains("--maximized")) WindowState = WindowState.Maximized;

        WireEvents();
        ApplySettingsToUi();

        Gl.GlReady += err => Dispatcher.UIThread.Post(() =>
        {
            _glReady = err == null && Renderer.Initialized;
            if (!_glReady) ShowError(Loc.T("err.opengl", err ?? Loc.T("err.unknown")));
            else LoadTextures();
        });
        Gl.RenderFrame += OnRenderFrame;
        Renderer.LoadProgress += (label, p) => Dispatcher.UIThread.Post(() => OnLoadProgress(label, p));
        Renderer.RedrawRequested += RequestRender;
        Renderer.ShaderReloaded += err => Dispatcher.UIThread.Post(() =>
        {
            if (err == null) ErrorPanel.IsVisible = false;
            else ShowError(Loc.T("err.shader", err));
        });

        _clouds = new CloudService(_dataDir, _s.CloudResolution, EarthView.Core.CloudOptions.From(_s));
        _clouds.CloudsUpdated += map =>
        {
            Renderer.SetClouds(map, RequestRender);
            _mapClouds = DownsampleClouds(map);
            _mapDirty = true;
            Dispatcher.UIThread.Post(() =>
            {
                CloudStatus.Text = map.IsLive
                    ? Loc.T("clouds.state", map.TimestampUtc.ToLocalTime().ToString("g", Loc.Culture))
                    : Loc.T("clouds.fallback");
            });
        };
        _clouds.Status += msg => Dispatcher.UIThread.Post(() => { if (msg != null) CloudStatus.Text = msg; });

        _tick.Tick += (_, _) => OnTick();
        Opened += OnOpened;
        Closing += OnClosing;
        AddHandler(KeyDownEvent, OnKey, RoutingStrategies.Tunnel);
    }

    // ---------------------------------------------------------------- udalosti ovládacích prvkov

    void WireEvents()
    {
        SearchBox.TextChanged += (_, _) => SearchChanged();
        SearchBox.KeyDown += SearchBox_KeyDown;
        AddFavoriteButton.Click += async (_, _) => await AddFavorite();

        foreach (var t in new[] { ChkClouds, ChkLights, ChkNightDark, ChkAtmo, ChkStars, ChkMilkyWay, ChkGrid, ChkHome })
            t.IsCheckedChanged += (_, _) => { if (!_ui) Layer_Changed(); };

        CloudOpacitySlider.ValueChanged += (_, e) => SliderChanged(CloudOpacityLabel, e.NewValue, v => { _s.CloudOpacity = v / 100; _mapDirty = true; });
        NightDarkSlider.ValueChanged += (_, e) => SliderChanged(NightDarkLabel, e.NewValue, v => _s.NightDarkness = v / 100);
        AtmoStrengthSlider.ValueChanged += (_, e) => SliderChanged(AtmoStrengthLabel, e.NewValue, v => _s.AtmoStrength = v / 100);
        MilkyWayOpacitySlider.ValueChanged += (_, e) => SliderChanged(MilkyWayOpacityLabel, e.NewValue, v => _s.MilkyWayOpacity = v / 100);

        GoHomeButton.Click += (_, _) => FlyTo(_s.HomeLat, _s.HomeLon);
        ChangeHomeButton.Click += async (_, _) => await ChangeHome();

        foreach (var rb in new[] { Q0, Q1, Q2 }) rb.Click += (s, _) => Quality_Click((RadioButton)s!);
        foreach (var rb in new[] { SeasonAuto, SeasonSummer, SeasonWinter }) rb.Click += (s, _) => Season_Click((RadioButton)s!);
        foreach (var rb in new[] { LangSk, LangEn }) rb.Click += async (s, _) => await Language_Click((RadioButton)s!);
        foreach (var rb in new[] { Speed1, Speed60, Speed600, Speed3600 }) rb.Click += (s, _) => Speed_Click((RadioButton)s!);

        GlobeOnlyButton.Click += (_, _) => ToggleGlobeOnly();
        MapGlobeOnlyButton.Click += (_, _) => ToggleGlobeOnly();
        FullscreenButton.Click += (_, _) => ToggleFullscreen();
        MapFullscreenButton.Click += (_, _) => ToggleFullscreen();
        ZoomInButton.Click += (_, _) => { _cam.Zoom(0.7); ViewChanged(); SaveViewSoon(); };
        ZoomOutButton.Click += (_, _) => { _cam.Zoom(1.4); ViewChanged(); SaveViewSoon(); };
        ResetZoomButton.Click += (_, _) => FlyTo(_cam.Lat, _cam.Lon, ViewCamera.GeoDistance);

        AdvancedButton.Click += async (_, _) => await ShowAdvanced();
        MenuAdvanced.Click += async (_, _) => await ShowAdvanced();
        MenuGlobeOnly.Click += (_, _) => ToggleGlobeOnly();
        MenuFullscreen.Click += (_, _) => ToggleFullscreen();
        MenuCenterHome.Click += (_, _) => FlyTo(_s.HomeLat, _s.HomeLon);
        MenuGeo.Click += (_, _) => FlyTo(_cam.Lat, _cam.Lon, ViewCamera.GeoDistance);
        MenuLive.Click += (_, _) => GoLive();
        MenuClouds.Click += (_, _) => { _s.Clouds = MenuClouds.IsChecked; SyncLayerSwitches(); LayersChanged(); };
        MenuLights.Click += (_, _) => { _s.CityLights = MenuLights.IsChecked; SyncLayerSwitches(); LayersChanged(); };
        MenuGrid.Click += (_, _) => { _s.Grid = MenuGrid.IsChecked; SyncLayerSwitches(); LayersChanged(); };

        GlobeHost.PointerPressed += Globe_PointerPressed;
        GlobeHost.PointerMoved += Globe_PointerMoved;
        GlobeHost.PointerReleased += Globe_PointerReleased;
        GlobeHost.PointerWheelChanged += Globe_PointerWheel;
        GlobeHost.SizeChanged += (_, _) => { UpdateOverlays(); RequestRender(); };
        MiniMapHost.PointerPressed += MiniMap_PointerPressed;

        LiveButton.Click += (_, _) => GoLive();
        TimeSlider.ValueChanged += (_, e) =>
        {
            if (_ui || !IsLoaded) return;
            _offset = TimeSpan.FromHours(Math.Round(e.NewValue * 12) / 12);   // krok 5 minút
            _mapDirty = true;
            OnTick();
        };
    }

    void SliderChanged(TextBlock label, double value, Action<double> apply)
    {
        label.Text = $"{value:0} %";
        if (_ui) return;
        apply(value);
        RequestRender();
        SaveViewSoon();
    }

    // ---------------------------------------------------------------- inicializácia

    void ApplySettingsToUi()
    {
        _ui = true;
        try
        {
            SyncLayerSwitches();
            CloudOpacitySlider.Value = Math.Round(Math.Clamp(_s.CloudOpacity, 0, 1) * 100);
            AtmoStrengthSlider.Value = Math.Round(Math.Clamp(_s.AtmoStrength, 0, 1.5) * 100);
            NightDarkSlider.Value = Math.Round(Math.Clamp(_s.NightDarkness, 0, 1) * 100);
            MilkyWayOpacitySlider.Value = Math.Round(Math.Clamp(_s.MilkyWayOpacity, 0, 1) * 100);
            CloudOpacityLabel.Text = $"{CloudOpacitySlider.Value:0} %";
            AtmoStrengthLabel.Text = $"{AtmoStrengthSlider.Value:0} %";
            NightDarkLabel.Text = $"{NightDarkSlider.Value:0} %";
            MilkyWayOpacityLabel.Text = $"{MilkyWayOpacitySlider.Value:0} %";
            BuildAtmoSwatches();
            (_s.TextureQuality switch { 1 => Q1, 2 => Q2, _ => Q0 }).IsChecked = true;
            (_s.SeasonMode switch { 1 => SeasonSummer, 2 => SeasonWinter, _ => SeasonAuto }).IsChecked = true;
            (Loc.IsEnglish ? LangEn : LangSk).IsChecked = true;
            Speed1.IsChecked = true;
            UpdateHomeUi();
            RefreshFavorites();
            UpdateLayerOptions();
        }
        finally { _ui = false; }
    }

    void SyncLayerSwitches()
    {
        bool prev = _ui; _ui = true;
        ChkClouds.IsChecked = _s.Clouds; ChkLights.IsChecked = _s.CityLights; ChkAtmo.IsChecked = _s.Atmosphere;
        ChkGrid.IsChecked = _s.Grid; ChkStars.IsChecked = _s.Stars; ChkHome.IsChecked = _s.ShowHomeMarker;
        ChkMilkyWay.IsChecked = _s.MilkyWay; ChkNightDark.IsChecked = _s.NightDark;
        MenuClouds.IsChecked = _s.Clouds; MenuLights.IsChecked = _s.CityLights; MenuGrid.IsChecked = _s.Grid;
        _ui = prev;
    }

    void OnOpened(object? sender, EventArgs e)
    {
        LoadMiniMapBase();
        DiscoverTextures();
        UpdateTextureInfo();
        _clouds.Start();
        _tick.Start();
        OnTick();
    }

    void DiscoverTextures()
    {
        _dayFiles.Clear();
        if (!Directory.Exists(_dataDir)) return;
        foreach (var f in Directory.GetFiles(_dataDir, "day_*.evt"))
        {
            var name = Path.GetFileNameWithoutExtension(f);
            if (int.TryParse(name.AsSpan(4), out int m) && m >= 1 && m <= 12) _dayFiles.Add((m, f));
        }
        _dayFiles.Sort((x, y) => x.month.CompareTo(y.month));
    }

    /// <summary>Vyberie dva mesiace Blue Marble okolo dátumu a váhu prelínania.</summary>
    (int a, int b, float mix) SeasonPair(DateTime utc)
    {
        if (_dayFiles.Count == 0) return (-1, -1, 0);
        if (_dayFiles.Count == 1) return (0, 0, 0);
        if (_s.SeasonMode is 1 or 2)
        {
            int target = _s.SeasonMode == 1 ? 7 : 1;
            int best = 0, bestD = 99;
            for (int i = 0; i < _dayFiles.Count; i++)
            {
                int d = Math.Abs(_dayFiles[i].month - target); d = Math.Min(d, 12 - d);
                if (d < bestD) { bestD = d; best = i; }
            }
            return (best, best, 0f);
        }
        double t = utc.Month - 1 + (utc.Day - 1) / (double)DateTime.DaysInMonth(utc.Year, utc.Month);
        var centers = _dayFiles.Select(d => d.month - 0.5).ToList();
        for (int i = 0; i < centers.Count; i++)
        {
            int j = (i + 1) % centers.Count;
            double ca = centers[i], cb = centers[j];
            if (j == 0) cb += 12;
            double tt = t < ca ? t + 12 : t;
            if (tt >= ca && tt <= cb) return (i, j, Math.Clamp((float)((tt - ca) / (cb - ca)), 0f, 1f));
        }
        return (0, 0, 0);
    }

    void LoadTextures()
    {
        if (!_glReady) return;
        _loadCts?.Cancel();
        _loadCts = new CancellationTokenSource();
        var ct = _loadCts.Token;

        string nightPath = Path.Combine(_dataDir, "night.evt");
        if (_dayFiles.Count == 0 && !File.Exists(nightPath))
        {
            ShowError(Loc.T("err.noData"));
            LoadingPanel.IsVisible = false;
            return;
        }
        var (a, b, _) = SeasonPair(SimUtc);
        _loadedPair = (a, b);
        var jobs = new List<(GlobeRenderer.Slot slot, string path)>();
        if (a >= 0) jobs.Add((GlobeRenderer.Slot.DayA, _dayFiles[a].path));
        if (File.Exists(nightPath)) jobs.Add((GlobeRenderer.Slot.Night, nightPath));
        if (b >= 0 && b != a) jobs.Add((GlobeRenderer.Slot.DayB, _dayFiles[b].path));

        int quality = _s.TextureQuality;
        LoadingPanel.IsVisible = true;
        LoadingBar.Value = 0;
        _loadTotal = jobs.Count; _loadIndex = 0;
        UpdateTextureInfo();
        _ = Task.Run(async () =>
        {
            try
            {
                foreach (var (slot, path) in jobs)
                {
                    await Renderer.LoadEvtAsync(slot, path, quality, RequestRender, ct);
                    Interlocked.Increment(ref _loadIndex);
                }
                Dispatcher.UIThread.Post(() => { LoadingPanel.IsVisible = false; RequestRender(); });
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) { Dispatcher.UIThread.Post(() => ShowError(Loc.T("err.load", ex.Message))); }
        });
    }

    void OnLoadProgress(string label, double p)
    {
        string what = label.StartsWith("night") ? Loc.T("load.night") : Loc.T("load.surface", MonthName(label));
        LoadingText.Text = Loc.T("load.progress", what, (p * 100).ToString("0"));
        LoadingBar.Value = (_loadIndex + p) / Math.Max(1, _loadTotal);
    }

    static string MonthName(string label)
    {
        if (label.Length >= 6 && int.TryParse(label.AsSpan(4, 2), out int m) && m is >= 1 and <= 12)
            return Loc.Culture.DateTimeFormat.MonthNames[m - 1];
        return label;
    }

    void UpdateTextureInfo()
    {
        int size = 21600 >> Math.Clamp(_s.TextureQuality, 0, 2);
        string months = _dayFiles.Count switch
        {
            0 => Loc.T("tex.missingDay"),
            1 => Loc.T("tex.oneMonth"),
            _ => _s.SeasonMode switch
            {
                1 => Loc.T("tex.alwaysSummer"),
                2 => Loc.T("tex.alwaysWinter"),
                _ => Loc.T("tex.months", _dayFiles.Count)
            }
        };
        TextureInfo.Text = $"{size} × {size / 2} px · {months}";
    }

    void ShowError(string text)
    {
        ErrorText.Text = text;
        ErrorPanel.IsVisible = true;
    }

    // ---------------------------------------------------------------- vykresľovanie

    DateTime SimUtc => DateTime.UtcNow + _offset;

    public void RequestRender() => Gl.Request();

    void OnRenderFrame(int width, int height)
    {
        var now = DateTime.UtcNow;
        double dt = (now - _lastFrameReal).TotalSeconds;
        _lastFrameReal = now;
        if (_speed > 1) AdvanceTimelapse(dt);
        if (_animating) StepAnimation();

        var sim = SimUtc;
        _frame.Camera = _cam;
        _frame.TimeUtc = sim;
        _frame.Clouds = _s.Clouds; _frame.Lights = _s.CityLights; _frame.Atmosphere = _s.Atmosphere;
        _frame.CloudOpacity = (float)Math.Clamp(_s.CloudOpacity, 0, 1);
        _frame.AtmoColor = AtmoVector(_s.AtmoColor); _frame.AtmoStrength = (float)Math.Clamp(_s.AtmoStrength, 0, 1.5);
        _frame.NightDark = _s.NightDark; _frame.NightDarkness = (float)Math.Clamp(_s.NightDarkness, 0, 1);
        _frame.MilkyWay = _s.MilkyWay; _frame.MilkyWayOpacity = (float)Math.Clamp(_s.MilkyWayOpacity, 0, 1);
        _frame.Grid = _s.Grid; _frame.Stars = _s.Stars; _frame.Exposure = (float)_s.Exposure;
        _frame.DayMix = SeasonPair(sim).mix;

        Renderer.Render(width, height, _frame);

        if (Renderer.HasPendingWork || _animating || _speed > 1) RequestRender();
    }

    void AdvanceTimelapse(double dt)
    {
        dt = Math.Min(dt, 0.25);
        _offset += TimeSpan.FromSeconds(dt * (_speed - 1));
        if (_offset > TimeSpan.FromHours(24)) _offset -= TimeSpan.FromHours(48);
        _ui = true; TimeSlider.Value = _offset.TotalHours; _ui = false;
        _mapDirty = true;
    }

    void OnTick()
    {
        var sim = SimUtc;
        var local = sim.ToLocalTime();
        ClockText.Text = local.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
        var tzName = TimeZoneInfo.Local.IsDaylightSavingTime(local) ? Loc.T("time.dst") : Loc.T("time.std");
        DateText.Text = local.ToString(Loc.T("time.dateFormat"), Loc.Culture) + " · " + tzName;

        bool live = _offset == TimeSpan.Zero && _speed == 1;
        LiveText.Text = live ? Loc.T("time.live") : Loc.T("time.backToLive");
        LiveText.Foreground = live ? Res("Live") : Res("TextSoft");
        LiveButton.BorderBrush = live ? new SolidColorBrush(Color.FromRgb(0x16, 0xA3, 0x4A)) : Res("InputBorder");
        LiveButton.Background = live ? new SolidColorBrush(Color.FromArgb(0x26, 0x16, 0xA3, 0x4A)) : Brushes.Transparent;
        if (!live)
        {
            double h = _offset.TotalHours;
            OffsetText.Text = _speed > 1
                ? Loc.T("time.timelapse", _speed.ToString("0"), h.ToString("+0.0;-0.0", Loc.Culture))
                : Loc.T("time.offset", h.ToString("+0.0;-0.0;0", Loc.Culture));
        }
        else OffsetText.Text = Loc.T("time.hint");

        UpdateHud();
        if (_mapDirty || (DateTime.UtcNow - _lastMapUpdate).TotalSeconds > 30) UpdateMiniMap();
        UpdateOverlays();

        var (a, b, _) = SeasonPair(sim);
        if (_dayFiles.Count > 2 && (a, b) != _loadedPair && !LoadingPanel.IsVisible) LoadTextures();

        RequestRender();
    }

    void UpdateHud()
    {
        HudCenter.Text = $"{Loc.T("hud.center")}  {Places.Format(_cam.Lat, _cam.Lon)}";
        HudAlt.Text = $"{Loc.T("hud.alt")}  {_cam.AltitudeKm.ToString("N0", Loc.Culture)} km" +
                      (Math.Abs(_cam.Distance - ViewCamera.GeoDistance) < 0.01 ? Loc.T("hud.geo") : "");
        var (sl, so) = SunMath.Subsolar(SimUtc);
        HudSun.Text = $"{Loc.T("hud.sun")}  {Places.Format(sl, so)}";
        var tz = TimeZoneInfo.Local;
        var local = TimeZoneInfo.ConvertTimeFromUtc(SimUtc, tz);
        var (rise, set) = SunMath.SunriseSunset(local, _s.HomeLat, _s.HomeLon, tz);
        string fmt(DateTime? d) => d.HasValue ? TimeZoneInfo.ConvertTimeFromUtc(d.Value, tz).ToString("HH:mm") : "—";
        HudHome.Text = rise == null && set == null
            ? $"{_s.HomeName.ToUpper(Loc.Culture)}  {Loc.T("hud.polar")}"
            : $"{_s.HomeName.ToUpper(Loc.Culture)}  ☀↑ {fmt(rise)}  ☀↓ {fmt(set)}";
    }

    void UpdateOverlays()
    {
        double w = GlobeHost.Bounds.Width, h = GlobeHost.Bounds.Height;
        if (_s.ShowHomeMarker && w > 0)
        {
            var p = _cam.Project(_s.HomeLat, _s.HomeLon, w, h);
            if (p.HasValue)
            {
                HomeMarker.IsVisible = true;
                Canvas.SetLeft(HomeMarker, p.Value.x - 7);
                Canvas.SetTop(HomeMarker, p.Value.y - 7);
                HomeMarkerLabel.Text = _s.HomeName;
            }
            else HomeMarker.IsVisible = false;
        }
        else HomeMarker.IsVisible = false;
        UpdateMiniMapMarkers();
    }

    // ---------------------------------------------------------------- minimapa

    void LoadMiniMapBase()
    {
        _mapDay = LoadSmall(Path.Combine(_dataDir, "day_small.jpg"));
        _mapNight = LoadSmall(Path.Combine(_dataDir, "night_small.jpg"));
        _mapVecs = new Vector3[MapW * MapH];
        for (int y = 0; y < MapH; y++)
            for (int x = 0; x < MapW; x++)
                _mapVecs[y * MapW + x] = SunMath.ToVec(90.0 - (y + 0.5) * 180.0 / MapH, (x + 0.5) * 360.0 / MapW - 180.0);
        _mapBitmap = new WriteableBitmap(new PixelSize(MapW, MapH), new Avalonia.Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Opaque);
        MiniMap.Source = _mapBitmap;
    }

    static byte[]? LoadSmall(string path)
    {
        if (!File.Exists(path)) return null;
        try
        {
            using var src = SKBitmap.Decode(path);
            if (src == null) return null;
            using var scaled = src.Resize(new SKImageInfo(MapW, MapH, SKColorType.Bgra8888, SKAlphaType.Opaque), SKFilterQuality.High);
            return scaled?.Bytes;
        }
        catch { return null; }
    }

    static byte[] DownsampleClouds(CloudMap map)
    {
        var dst = new byte[MapW * MapH];
        int sx = Math.Max(1, map.Width / MapW), sy = Math.Max(1, map.Height / MapH);
        Parallel.For(0, MapH, y =>
        {
            for (int x = 0; x < MapW; x++)
            {
                int x0 = x * map.Width / MapW, y0 = y * map.Height / MapH, sum = 0, n = 0;
                for (int j = 0; j < sy; j += 2)
                    for (int i = 0; i < sx; i += 2) { sum += map.Data[Math.Min(map.Height - 1, y0 + j) * map.Width + Math.Min(map.Width - 1, x0 + i)]; n++; }
                dst[y * MapW + x] = (byte)(sum / Math.Max(1, n));
            }
        });
        return dst;
    }

    void UpdateMiniMap()
    {
        if (_mapBitmap == null || _mapVecs == null) return;
        _lastMapUpdate = DateTime.UtcNow; _mapDirty = false;
        var (sl, so) = SunMath.Subsolar(SimUtc);
        var sun = SunMath.ToVec(sl, so);
        var day = _mapDay; var night = _mapNight; var clouds = _s.Clouds ? _mapClouds : null; var vecs = _mapVecs;
        float opacity = (float)Math.Clamp(_s.CloudOpacity, 0, 1);
        var outBuf = new byte[MapW * MapH * 4];
        Parallel.For(0, MapH, y =>
        {
            for (int x = 0; x < MapW; x++)
            {
                int i = y * MapW + x, o = i * 4;
                float cz = Vector3.Dot(vecs[i], sun);
                float dw = SmoothStep(-0.10f, 0.08f, cz);
                float light = 0.35f + 0.65f * MathF.Sqrt(MathF.Max(cz, 0f));
                float cl = clouds != null ? clouds[i] / 255f : 0f;
                cl = SmoothStep(0.1f, 0.95f, cl) * 0.85f * opacity;
                for (int k = 0; k < 3; k++)
                {
                    float d = day != null ? day[o + k] : (k == 0 ? 60 : k == 1 ? 40 : 20);
                    d = d * (1 - cl) + 235f * cl;
                    float n = night != null ? night[o + k] * 0.9f : 0f;
                    n = n * (1 - cl * 0.7f) + (day != null ? day[o + k] * 0.08f : 0);
                    outBuf[o + k] = (byte)Math.Clamp(d * light * dw + n * (1 - dw), 0, 255);
                }
                outBuf[o + 3] = 255;
            }
        });
        using (var fb = _mapBitmap.Lock())
        {
            for (int y = 0; y < MapH; y++)
                Marshal.Copy(outBuf, y * MapW * 4, fb.Address + y * fb.RowBytes, MapW * 4);
        }
        MiniMap.InvalidateVisual();
        UpdateMiniMapMarkers();
    }

    static float SmoothStep(float a, float b, float x) { float t = Math.Clamp((x - a) / (b - a), 0f, 1f); return t * t * (3 - 2 * t); }

    static Point MapPoint(double lat, double lon, double w, double h) => new((lon + 180) / 360 * w, (90 - lat) / 180 * h);

    void UpdateMiniMapMarkers()
    {
        double w = MiniMapHost.Width, h = MiniMapHost.Height;
        var c = MapPoint(_cam.Lat, _cam.Lon, w, h);
        Canvas.SetLeft(MiniCenter, c.X - 3); Canvas.SetTop(MiniCenter, c.Y - 3);
        var (sl, so) = SunMath.Subsolar(SimUtc);
        var s = MapPoint(sl, so, w, h);
        Canvas.SetLeft(MiniSun, s.X - 5.5); Canvas.SetTop(MiniSun, s.Y - 5.5);
        var hm = MapPoint(_s.HomeLat, _s.HomeLon, w, h);
        Canvas.SetLeft(MiniHome, hm.X - 3.5); Canvas.SetTop(MiniHome, hm.Y - 3.5);

        // obrys viditeľnej oblasti (horizont kamery)
        double theta = Math.Acos(1.0 / _cam.Distance);
        var cv = SunMath.ToVec(_cam.Lat, _cam.Lon);
        double lo = _cam.Lon * Math.PI / 180;
        var east = new Vector3((float)-Math.Sin(lo), (float)Math.Cos(lo), 0);
        var north = Vector3.Normalize(Vector3.Cross(cv, east));
        var geo = new PathGeometry();
        PathFigure? fig = null; Point? prev = null;
        for (int k = 0; k <= 96; k++)
        {
            double a = k / 96.0 * 2 * Math.PI;
            var v = cv * (float)Math.Cos(theta) + (east * (float)Math.Cos(a) + north * (float)Math.Sin(a)) * (float)Math.Sin(theta);
            var (la, ln) = SunMath.FromVec(v);
            var p = MapPoint(la, ln, w, h);
            if (fig == null || (prev.HasValue && Math.Abs(p.X - prev.Value.X) > w / 2))
            {
                fig = new PathFigure { StartPoint = p, IsClosed = false, IsFilled = false, Segments = new PathSegments() };
                geo.Figures!.Add(fig);
            }
            else fig.Segments!.Add(new LineSegment { Point = p });
            prev = p;
        }
        MiniFootprint.Data = geo;
    }

    void MiniMap_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        var p = e.GetPosition(MiniMapHost);
        double lon = p.X / MiniMapHost.Width * 360 - 180, lat = 90 - p.Y / MiniMapHost.Height * 180;
        FlyTo(Math.Clamp(lat, -89, 89), lon);
    }

    // ---------------------------------------------------------------- myš a klávesnica

    void Globe_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        var pt = e.GetCurrentPoint(GlobeHost);
        if (!pt.Properties.IsLeftButtonPressed) return;
        var p = pt.Position;
        if (e.ClickCount == 2)
        {
            var ll = _cam.Unproject(p.X, p.Y, GlobeHost.Bounds.Width, GlobeHost.Bounds.Height);
            if (ll.HasValue) FlyTo(ll.Value.lat, ll.Value.lon, Math.Max(ViewCamera.MinDistance, 1 + (_cam.Distance - 1) * 0.5));
            return;
        }
        _dragStart = p; _lastMouse = p;
        _animating = false;
        e.Pointer.Capture(GlobeHost);
        GlobeHost.Cursor = new Cursor(StandardCursorType.SizeAll);
    }

    void Globe_PointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (_dragStart == null) return;
        _dragStart = null;
        e.Pointer.Capture(null);
        GlobeHost.Cursor = Cursor.Default;
        SaveViewSoon();
    }

    void Globe_PointerMoved(object? sender, PointerEventArgs e)
    {
        if (_dragStart == null) return;
        var p = e.GetPosition(GlobeHost);
        _cam.Drag(p.X - _lastMouse.X, p.Y - _lastMouse.Y, GlobeHost.Bounds.Height);
        _lastMouse = p;
        ViewChanged();
    }

    void Globe_PointerWheel(object? sender, PointerWheelEventArgs e)
    {
        _animating = false;
        _cam.Zoom(Math.Pow(0.85, e.Delta.Y));
        ViewChanged();
        SaveViewSoon();
        e.Handled = true;
    }

    void ViewChanged()
    {
        UpdateHud();
        UpdateOverlays();
        RequestRender();
    }

    void OnKey(object? sender, KeyEventArgs e)
    {
        if (e.Source is TextBox && e.Key != Key.Escape) return;
        switch (e.Key)
        {
            case Key.H: ToggleGlobeOnly(); break;
            case Key.Escape:
                if (_fullscreen) ToggleFullscreen();
                if (_globeOnly) ToggleGlobeOnly();
                break;
            case Key.F11: ToggleFullscreen(); break;
            case Key.F9:
                Renderer.DebugMode = (Renderer.DebugMode + 1) % 5;
                Title = Renderer.DebugMode == 0 ? AppTitle
                    : Loc.T("debug.title", new[] { "", Loc.T("debug.day"), Loc.T("debug.clouds"), Loc.T("debug.night"), Loc.T("debug.nan") }[Renderer.DebugMode]);
                RequestRender();
                break;
            case Key.L: GoLive(); break;
            case Key.C: _s.Clouds = !_s.Clouds; SyncLayerSwitches(); LayersChanged(); break;
            case Key.G: _s.Grid = !_s.Grid; SyncLayerSwitches(); LayersChanged(); break;
            case Key.Add: case Key.OemPlus: _cam.Zoom(0.8); ViewChanged(); break;
            case Key.Subtract: case Key.OemMinus: _cam.Zoom(1.25); ViewChanged(); break;
            case Key.Left: _cam.Drag(40, 0, GlobeHost.Bounds.Height); ViewChanged(); break;
            case Key.Right: _cam.Drag(-40, 0, GlobeHost.Bounds.Height); ViewChanged(); break;
            case Key.Up: _cam.Drag(0, 40, GlobeHost.Bounds.Height); ViewChanged(); break;
            case Key.Down: _cam.Drag(0, -40, GlobeHost.Bounds.Height); ViewChanged(); break;
            default: return;
        }
        e.Handled = true;
    }

    // ---------------------------------------------------------------- animácia pohľadu

    public void FlyTo(double lat, double lon, double? distance = null)
    {
        _animFrom = SunMath.ToVec(_cam.Lat, _cam.Lon);
        _animTo = SunMath.ToVec(lat, lon);
        _animDistFrom = _cam.Distance;
        _animDistTo = distance ?? _cam.Distance;
        double angle = Math.Acos(Math.Clamp(Vector3.Dot(_animFrom, _animTo), -1f, 1f));
        _animDuration = 0.6 + angle / Math.PI * 1.2;
        _animStart = DateTime.UtcNow;
        _animating = true;
        RequestRender();
    }

    void StepAnimation()
    {
        double t = Math.Clamp((DateTime.UtcNow - _animStart).TotalSeconds / _animDuration, 0, 1);
        double e = t < 0.5 ? 4 * t * t * t : 1 - Math.Pow(-2 * t + 2, 3) / 2;
        var v = Slerp(_animFrom, _animTo, (float)e);
        var (la, lo) = SunMath.FromVec(v);
        _cam.Lat = Math.Clamp(la, -89, 89); _cam.Lon = lo;
        _cam.Distance = _animDistFrom + (_animDistTo - _animDistFrom) * e;
        if (t >= 1) { _animating = false; SaveViewSoon(); }
        Dispatcher.UIThread.Post(() => { UpdateHud(); UpdateOverlays(); });
    }

    static Vector3 Slerp(Vector3 a, Vector3 b, float t)
    {
        float dot = Math.Clamp(Vector3.Dot(a, b), -1f, 1f);
        float om = MathF.Acos(dot);
        if (om < 1e-4f) return Vector3.Normalize(Vector3.Lerp(a, b, t));
        if (MathF.PI - om < 1e-3f)
        {
            var mid = Vector3.Normalize(Vector3.Cross(a, Vector3.UnitZ) + new Vector3(0, 0, 1e-3f));
            return t < 0.5f ? Slerp(a, mid, t * 2) : Slerp(mid, b, (t - 0.5f) * 2);
        }
        float s = MathF.Sin(om);
        return Vector3.Normalize(a * (MathF.Sin((1 - t) * om) / s) + b * (MathF.Sin(t * om) / s));
    }

    DispatcherTimer? _saveTimer;
    void SaveViewSoon()
    {
        if (_saveTimer == null)
        {
            _saveTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            _saveTimer.Tick += (_, _) => { _saveTimer.Stop(); SaveSettings(); };
        }
        _saveTimer.Stop();
        _saveTimer.Start();
    }

    void SaveSettings()
    {
        _s.ViewLat = _cam.Lat; _s.ViewLon = _cam.Lon; _s.ViewDistance = _cam.Distance;
        if (!_fullscreen)
        {
            _s.WinMaximized = WindowState == WindowState.Maximized;
            if (WindowState == WindowState.Normal && Width > 100) { _s.WinWidth = Width; _s.WinHeight = Height; }
        }
        _s.Save();
    }

    // ---------------------------------------------------------------- bočný panel

    static IBrush Res(string key) =>
        Application.Current!.TryGetResource(key, null, out var v) && v is IBrush b ? b : Brushes.Gray;

    void SearchChanged()
    {
        var text = SearchBox.Text ?? "";
        var items = new List<Place>();
        if (Places.TryParseCoordinates(text, out double la, out double lo))
            items.Add(new Place(Loc.T("search.coords", Places.Format(la, lo)), "", la, lo));
        items.AddRange(Places.Search(text));
        SearchResults.Children.Clear();
        foreach (var p in items)
        {
            var b = new Button { Content = new TextBlock { Text = p.ToString(), TextTrimming = TextTrimming.CharacterEllipsis }, MinHeight = 30 };
            b.Classes.Add("flat");
            b.Click += (_, _) => GoToPlace(p);
            SearchResults.Children.Add(b);
        }
        SearchPopup.IsOpen = items.Count > 0 && SearchBox.IsFocused;
    }

    void SearchBox_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            var text = SearchBox.Text ?? "";
            Place? p = Places.TryParseCoordinates(text, out double la, out double lo)
                ? new Place(text, "", la, lo)
                : Places.Search(text, 1).FirstOrDefault();
            if (p != null) GoToPlace(p);
            e.Handled = true;
        }
        else if (e.Key == Key.Escape) { SearchPopup.IsOpen = false; GlobeHost.Focus(); }
    }

    void GoToPlace(Place p)
    {
        SearchPopup.IsOpen = false;
        SearchBox.Text = "";
        GlobeHost.Focus();
        FlyTo(p.Lat, p.Lon);
    }

    string FavCoords(Favorite f) =>
        $"{Math.Abs(f.Lat):0}° {(f.Lat >= 0 ? Loc.T("coord.N") : Loc.T("coord.S"))} {Math.Abs(f.Lon):0}° {(f.Lon >= 0 ? Loc.T("coord.E") : Loc.T("coord.W"))}";

    void RefreshFavorites()
    {
        FavoritesList.Children.Clear();
        foreach (var f in _s.Favorites.ToList())
        {
            var dock = new DockPanel();
            var coords = new TextBlock { Text = FavCoords(f), FontSize = 11, Foreground = Res("Muted"), VerticalAlignment = VerticalAlignment.Center };
            coords.Classes.Add("mono");
            DockPanel.SetDock(coords, Dock.Right);
            dock.Children.Add(coords);
            dock.Children.Add(new TextBlock { Text = f.Name, Foreground = Res("TextSoft"), TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center });
            var b = new Button { Content = dock, Margin = new Thickness(0, 1) };
            b.Classes.Add("flat");
            b.Click += (_, _) => FlyTo(f.Lat, f.Lon, f.Distance);
            var remove = new MenuItem { Header = Loc.T("fav.remove") };
            remove.Click += (_, _) => { _s.Favorites.Remove(f); RefreshFavorites(); _s.Save(); };
            b.ContextMenu = new ContextMenu { ItemsSource = new[] { remove } };
            FavoritesList.Children.Add(b);
        }
    }

    async Task AddFavorite()
    {
        var dlg = new TextPrompt(Loc.T("fav.dlgTitle"), Loc.T("fav.dlgLabel"), NearestPlaceName(_cam.Lat, _cam.Lon));
        if (await dlg.ShowFor(this) && !string.IsNullOrWhiteSpace(dlg.Value))
        {
            _s.Favorites.Add(new Favorite { Name = dlg.Value.Trim(), Lat = Math.Round(_cam.Lat, 3), Lon = Math.Round(_cam.Lon, 3), Distance = _cam.Distance });
            RefreshFavorites(); _s.Save();
        }
    }

    static string NearestPlaceName(double lat, double lon)
    {
        var v = SunMath.ToVec(lat, lon);
        var best = Places.All.OrderByDescending(p => Vector3.Dot(SunMath.ToVec(p.Lat, p.Lon), v)).First();
        return Vector3.Dot(SunMath.ToVec(best.Lat, best.Lon), v) > 0.995 ? best.DisplayName : Loc.T("fav.defaultName");
    }

    /// <summary>Posuvníky a voľby vrstvy sú sivé a neaktívne, keď je vrstva vypnutá.</summary>
    void UpdateLayerOptions()
    {
        static void Set(Control el, bool on) { el.IsEnabled = on; el.Opacity = on ? 1.0 : 0.35; }
        Set(CloudOptions, _s.Clouds);
        Set(AtmoOptions, _s.Atmosphere);
        Set(NightDarkOptions, _s.NightDark);
        Set(MilkyWayOptions, _s.MilkyWay);
    }

    void Layer_Changed()
    {
        _s.Clouds = ChkClouds.IsChecked == true; _s.CityLights = ChkLights.IsChecked == true;
        _s.Atmosphere = ChkAtmo.IsChecked == true; _s.Grid = ChkGrid.IsChecked == true;
        _s.NightDark = ChkNightDark.IsChecked == true; _s.MilkyWay = ChkMilkyWay.IsChecked == true;
        _s.Stars = ChkStars.IsChecked == true; _s.ShowHomeMarker = ChkHome.IsChecked == true;
        LayersChanged();
    }

    void LayersChanged()
    {
        SyncLayerSwitches();
        UpdateLayerOptions();
        _mapDirty = true;
        UpdateMiniMap();
        UpdateOverlays();
        RequestRender();
        _s.Save();
    }

    // ---------------- farba a viditeľnosť atmosféry
    static readonly (string hex, string key)[] AtmoPresets =
    {
        ("#2B6BFF", "atmo.blue"), ("#4DA6FF", "atmo.lightBlue"), ("#1E3FFF", "atmo.deepBlue"),
        ("#33CCE6", "atmo.turquoise"), ("#8C66FF", "atmo.violet"), ("#E6EEFF", "atmo.white"),
    };

    static Color ParseHex(string hex) => Color.TryParse(hex, out var c) ? c : Color.FromRgb(0x2B, 0x6B, 0xFF);

    /// <summary>Farba pre shader: zachová odtieň, najsilnejšia zložka = 1.</summary>
    static Vector3 AtmoVector(string hex)
    {
        var c = ParseHex(hex);
        var v = new Vector3(c.R / 255f, c.G / 255f, c.B / 255f);
        float m = Math.Max(v.X, Math.Max(v.Y, v.Z));
        return m < 0.02f ? new Vector3(0.17f, 0.42f, 1f) : v / m;
    }

    void BuildAtmoSwatches()
    {
        AtmoSwatches.Children.Clear();
        bool custom = !AtmoPresets.Any(p => string.Equals(p.hex, _s.AtmoColor, StringComparison.OrdinalIgnoreCase));
        foreach (var (hex, key) in AtmoPresets)
            AtmoSwatches.Children.Add(MakeSwatch(ParseHex(hex), Loc.T(key), string.Equals(hex, _s.AtmoColor, StringComparison.OrdinalIgnoreCase), () => SetAtmoColor(hex)));
        var b = MakeSwatch(custom ? ParseHex(_s.AtmoColor) : Colors.Transparent, Loc.T("atmo.custom"), custom, async () => await PickAtmoColor());
        if (!custom) b.Content = new TextBlock { Text = "…", Foreground = Res("TextSoft"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        AtmoSwatches.Children.Add(b);
    }

    Button MakeSwatch(Color c, string name, bool selected, Action onClick)
    {
        var b = new Button
        {
            Width = 30, Height = 30, Margin = new Thickness(0, 0, 6, 6), Padding = new Thickness(0),
            Background = new SolidColorBrush(c), BorderThickness = new Thickness(selected ? 2 : 1),
            BorderBrush = selected ? Brushes.White : Res("InputBorder"), CornerRadius = new CornerRadius(15),
            HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center,
            Cursor = new Cursor(StandardCursorType.Hand)
        };
        ToolTip.SetTip(b, name);
        b.Click += (_, _) => onClick();
        return b;
    }

    void SetAtmoColor(string hex)
    {
        _s.AtmoColor = hex.ToUpperInvariant();
        if (!_s.Atmosphere) { _s.Atmosphere = true; SyncLayerSwitches(); UpdateLayerOptions(); }
        BuildAtmoSwatches();
        RequestRender();
        _s.Save();
    }

    async Task PickAtmoColor()
    {
        var dlg = new ColorDialog(Loc.T("atmo.custom"), ParseHex(_s.AtmoColor));
        if (await dlg.ShowFor(this))
        {
            var c = dlg.Value;
            SetAtmoColor($"#{c.R:X2}{c.G:X2}{c.B:X2}");
        }
    }

    void UpdateHomeUi()
    {
        HomeName.Text = _s.HomeName;
        HomeCoords.Text = Places.Format(_s.HomeLat, _s.HomeLon);
    }

    async Task ChangeHome()
    {
        var dlg = new HomeDialog(_s.HomeName, _s.HomeLat, _s.HomeLon, _cam.Lat, _cam.Lon);
        if (await dlg.ShowFor(this))
        {
            _s.HomeName = dlg.PlaceName; _s.HomeLat = dlg.Lat; _s.HomeLon = dlg.Lon;
            _s.Save();
            UpdateHomeUi(); UpdateHud(); UpdateOverlays(); RequestRender();
        }
    }

    async Task Language_Click(RadioButton rb)
    {
        string lang = (string)rb.Tag!;
        if (lang == Loc.Lang) return;
        _s.Language = lang;
        _s.Save();
        string prev = Loc.Lang; Loc.Init(lang);
        var dlg = new ConfirmDialog(Loc.T("lang.restartTitle"), Loc.T("lang.restartText"), Loc.IsEnglish ? "Yes" : "Áno", Loc.IsEnglish ? "No" : "Nie");
        Loc.Init(prev);
        if (await dlg.ShowFor(this)) RestartApp();
    }

    void RestartApp()
    {
        // v Dockeri aplikáciu znova spúšťa skript kontajnera – stačí zavrieť okno
        if (Environment.GetEnvironmentVariable("EARTHVIEW_SUPERVISED") == "1") { Close(); return; }
        string? exe = Environment.ProcessPath;
        if (exe == null) return;
        try
        {
            var psi = new System.Diagnostics.ProcessStartInfo(exe) { UseShellExecute = false };
            // pri spustení cez "dotnet EarthView.dll" treba odovzdať aj cestu k DLL
            if (Path.GetFileNameWithoutExtension(exe).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
                psi.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "EarthView.dll"));
            psi.ArgumentList.Add("--restart");
            System.Diagnostics.Process.Start(psi);
        }
        catch (Exception ex) { Log.Write("Restart: " + ex.Message); return; }
        Close();
    }

    void Season_Click(RadioButton rb)
    {
        int m = int.Parse((string)rb.Tag!);
        if (m == _s.SeasonMode) return;
        _s.SeasonMode = m; _s.Save();
        LoadTextures();
    }

    void Quality_Click(RadioButton rb)
    {
        int q = int.Parse((string)rb.Tag!);
        if (q == _s.TextureQuality) return;
        _s.TextureQuality = q; _s.Save();
        LoadTextures();
    }

    // ---------------------------------------------------------------- pokročilé nastavenia

    async Task ShowAdvanced()
    {
        var dlg = new AdvancedSettingsDialog(_s, () => { ApplyCloudOptions(); _clouds.DownloadNow(); });
        if (await dlg.ShowFor(this))
        {
            ApplyCloudOptions();
            RequestRender();                      // expozícia
        }
    }

    void ApplyCloudOptions()
    {
        _s.Save();
        _clouds.Configure(EarthView.Core.CloudOptions.From(_s), _s.CloudResolution);
        _mapDirty = true;
    }

    // ---------------------------------------------------------------- čas

    void GoLive()
    {
        _offset = TimeSpan.Zero; _speed = 1;
        _ui = true; Speed1.IsChecked = true; TimeSlider.Value = 0; _ui = false;
        _mapDirty = true;
        OnTick();
    }

    void Speed_Click(RadioButton rb)
    {
        _speed = double.Parse((string)rb.Tag!, CultureInfo.InvariantCulture);
        _lastFrameReal = DateTime.UtcNow;
        OnTick();
    }

    // ---------------------------------------------------------------- režim "len zemeguľa" a celá obrazovka

    public void ToggleGlobeOnly() => SetGlobeOnly(!_globeOnly, showHint: true);

    void SetGlobeOnly(bool on, bool showHint)
    {
        _globeOnly = on;
        Sidebar.IsVisible = !on;
        RootGrid.ColumnDefinitions[0].Width = on ? new GridLength(0) : new GridLength(300);
        BottomPanel.IsVisible = !on;
        ZoomButtons.IsVisible = !on;
        Hud.IsVisible = !on;
        MenuGlobeOnly.Header = on ? Loc.T("menu.showControls") : Loc.T("menu.globeOnly");
        if (on && showHint)
        {
            GlobeOnlyHint.IsVisible = true;
            DispatcherTimer.RunOnce(() => GlobeOnlyHint.IsVisible = false, TimeSpan.FromSeconds(3.5));
        }
        else GlobeOnlyHint.IsVisible = false;
        UpdateOverlays();
        RequestRender();
    }

    void ToggleFullscreen()
    {
        if (!_fullscreen)
        {
            _prevState = WindowState;
            WindowState = WindowState.FullScreen;
            _fullscreen = true;
        }
        else
        {
            WindowState = _prevState == WindowState.FullScreen ? WindowState.Normal : _prevState;
            _fullscreen = false;
        }
        RequestRender();
    }

    // ---------------------------------------------------------------- zatvorenie

    void OnClosing(object? sender, WindowClosingEventArgs e)
    {
        SaveSettings();
        _tick.Stop();
        _loadCts?.Cancel();
        _clouds.Dispose();
    }
}
