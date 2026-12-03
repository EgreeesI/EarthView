using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using EarthView.Core;
using EarthView.Rendering;
using EarthView.Services;
using OpenTK.Wpf;

namespace EarthView;

public sealed class FavoriteItem
{
    public Favorite Fav { get; init; } = new();
    public string Name => Fav.Name;
    public string Coords => $"{Math.Abs(Fav.Lat):0}° {(Fav.Lat >= 0 ? Loc.T("coord.N") : Loc.T("coord.S"))} {Math.Abs(Fav.Lon):0}° {(Fav.Lon >= 0 ? Loc.T("coord.E") : Loc.T("coord.W"))}";
    public Brush Foreground { get; init; } = Brushes.White;
}

public partial class MainWindow : Window
{
    readonly AppSettings _s;
    readonly ViewCamera _cam = new();
    readonly GlobeRenderer _renderer = new();
    readonly FrameParams _frame = new();
    readonly CloudService _clouds;
    readonly DispatcherTimer _tick = new();
    readonly string _dataDir = Path.Combine(AppContext.BaseDirectory, "data");
    CancellationTokenSource? _loadCts;

    // čas
    TimeSpan _offset = TimeSpan.Zero;
    double _speed = 1;
    DateTime _lastFrameReal = DateTime.UtcNow;
    bool _suppressSlider;

    // režimy
    bool _globeOnly, _fullscreen, _wallpaper;
    WindowState _prevState; WindowStyle _prevStyle; ResizeMode _prevResize;
    Rect _prevBounds;
    double _prevDistance;

    // interakcia
    Point? _dragStart; Point _lastMouse;
    int _renderQueued;
    bool _animating;
    Vector3 _animFrom, _animTo; double _animDistFrom, _animDistTo; DateTime _animStart; double _animDuration;

    // denné textúry (mesiace)
    readonly List<(int month, string path)> _dayFiles = new();
    (int a, int b) _loadedPair = (-1, -1);

    // minimapa
    const int MapW = 720, MapH = 360;
    byte[]? _mapDay, _mapNight;   // BGR32
    byte[]? _mapClouds;           // 1 B/px
    Vector3[]? _mapVecs;
    WriteableBitmap? _mapBitmap;
    DateTime _lastMapUpdate = DateTime.MinValue;
    bool _mapDirty = true;

    TrayIcon? _tray;
    public bool StartAsWallpaper { get; set; }

    public MainWindow()
    {
        _s = AppSettings.Load();   // nastaví aj jazyk (Loc) – musí byť pred InitializeComponent
        Loc.Init(_s.Language);
        InitializeComponent();
        Title = AppTitle;
        _cam.Lat = _s.ViewLat; _cam.Lon = _s.ViewLon; _cam.Distance = Math.Clamp(_s.ViewDistance, ViewCamera.MinDistance, ViewCamera.MaxDistance);

        if (!double.IsNaN(_s.WinLeft) && IsOnScreen(_s.WinLeft, _s.WinTop))
        {
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = _s.WinLeft; Top = _s.WinTop;
        }
        else WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Width = Math.Max(MinWidth, _s.WinWidth); Height = Math.Max(MinHeight, _s.WinHeight);
        if (_s.WinMaximized) WindowState = WindowState.Maximized;

        ApplySettingsToUi();

        Gl.Start(new GLWpfControlSettings { MajorVersion = 3, MinorVersion = 3, RenderContinuously = false });
        _renderer.Initialize();
        if (!_renderer.Initialized || _renderer.InitError != null)
            ShowError(Loc.T("err.opengl", _renderer.InitError ?? Loc.T("err.unknown")));
        _renderer.LoadProgress += (label, p) => Dispatcher.BeginInvoke(() => OnLoadProgress(label, p));
        _renderer.RedrawRequested += RequestRender;
        _renderer.ShaderReloaded += err => Dispatcher.BeginInvoke(() =>
        {
            if (err == null) ErrorPanel.Visibility = Visibility.Collapsed;
            else ShowError(Loc.T("err.shader", err));
        });

        _clouds = new CloudService(_dataDir, _s.CloudResolution);
        _clouds.CloudsUpdated += map =>
        {
            _renderer.SetClouds(map, RequestRender);
            _mapClouds = DownsampleClouds(map);
            _mapDirty = true;
            Dispatcher.BeginInvoke(() =>
            {
                CloudStatus.Text = map.IsLive
                    ? Loc.T("clouds.state", map.TimestampUtc.ToLocalTime().ToString("g", Loc.Culture))
                    : Loc.T("clouds.fallback");
            });
        };
        _clouds.Status += msg => Dispatcher.BeginInvoke(() => { if (msg != null) CloudStatus.Text = msg; });

        _tick.Interval = TimeSpan.FromSeconds(1);
        _tick.Tick += (_, _) => OnTick();

        Loaded += OnLoaded;
        Closing += OnClosing;
        PreviewKeyDown += OnKey;
        SourceInitialized += OnSourceInitialized;
        Activated += (_, _) => RequestRender();
    }

    static bool IsOnScreen(double left, double top) =>
        left > SystemParameters.VirtualScreenLeft - 50 && top > SystemParameters.VirtualScreenTop - 50 &&
        left < SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth - 100 &&
        top < SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight - 100;

    // ---------------------------------------------------------------- inicializácia

    /// <summary>Verzia aplikácie (z EarthView.csproj, napr. 1.4.0).</summary>
    public static string AppVersion
    {
        get
        {
            var v = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version;
            return v == null ? "" : $"{v.Major}.{v.Minor}.{v.Build}";
        }
    }
    static string AppTitle => $"EarthView {AppVersion}";

    void ApplySettingsToUi()
    {
        ChkClouds.IsChecked = _s.Clouds; ChkLights.IsChecked = _s.CityLights; ChkAtmo.IsChecked = _s.Atmosphere;
        CloudOpacitySlider.Value = Math.Round(Math.Clamp(_s.CloudOpacity, 0, 1) * 100);
        AtmoStrengthSlider.Value = Math.Round(Math.Clamp(_s.AtmoStrength, 0, 1.5) * 100);
        BuildAtmoSwatches();
        ChkGrid.IsChecked = _s.Grid; ChkStars.IsChecked = _s.Stars; ChkHome.IsChecked = _s.ShowHomeMarker;
        ChkMilkyWay.IsChecked = _s.MilkyWay;
        ChkNightDark.IsChecked = _s.NightDark;
        NightDarkSlider.Value = Math.Round(Math.Clamp(_s.NightDarkness, 0, 1) * 100);
        MilkyWayOpacitySlider.Value = Math.Round(Math.Clamp(_s.MilkyWayOpacity, 0, 1) * 100);
        UpdateLayerOptions();
        (_s.TextureQuality switch { 1 => Q1, 2 => Q2, _ => Q0 }).IsChecked = true;
        (_s.SeasonMode switch { 1 => SeasonSummer, 2 => SeasonWinter, _ => SeasonAuto }).IsChecked = true;
        (Loc.IsEnglish ? LangEn : LangSk).IsChecked = true;
        if (_s.WallpaperRefreshSeconds < 30) _s.WallpaperRefreshSeconds = 60;
        foreach (RadioButton rb in RefreshGroup.Children)
            rb.IsChecked = int.Parse((string)rb.Tag) == _s.WallpaperRefreshSeconds;
        GlobeSize.Value = Math.Round(_s.WallpaperGlobeScale * 100);
        ChkAutostart.IsChecked = _s.StartWithWindows; ChkAutostartWallpaper.IsChecked = _s.StartAsWallpaper;
        ChkAutostartWallpaper.IsEnabled = _s.StartWithWindows;
        Speed1.IsChecked = true;
        UpdateHomeUi();
        RefreshFavorites();
        BuildMonitorList();
        SyncMenuChecks();
    }

    void OnSourceInitialized(object? sender, EventArgs e)
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        DarkTitleBar.Apply(hwnd);
        HwndSource.FromHwnd(hwnd)?.AddHook(WndProc);
    }

    static readonly int WM_TASKBARCREATED = RegisterWindowMessage("TaskbarCreated");
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int RegisterWindowMessage(string msg);

    IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        // Explorer sa reštartoval – tapetu treba vložiť znova
        if (msg == WM_TASKBARCREATED && _wallpaper)
            Dispatcher.BeginInvoke(async () => { await Task.Delay(1500); UpdateWallpaper(); });
        return IntPtr.Zero;
    }

    void OnLoaded(object sender, RoutedEventArgs e)
    {
        _tray = new TrayIcon(this);
        LoadMiniMapBase();
        DiscoverTextures();
        LoadTextures();
        _clouds.Start();
        _tick.Start();
        OnTick();
        if (StartAsWallpaper) Dispatcher.BeginInvoke(EnterWallpaper, DispatcherPriority.ApplicationIdle);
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
            // pevné ročné obdobie: mesiac najbližší k júlu (leto) alebo januáru (zima)
            int target = _s.SeasonMode == 1 ? 7 : 1;
            int best = 0, bestD = 99;
            for (int i = 0; i < _dayFiles.Count; i++)
            {
                int d = Math.Abs(_dayFiles[i].month - target); d = Math.Min(d, 12 - d);
                if (d < bestD) { bestD = d; best = i; }
            }
            return (best, best, 0f);
        }
        double t = utc.Month - 1 + (utc.Day - 1) / (double)DateTime.DaysInMonth(utc.Year, utc.Month); // 0..12
        var centers = _dayFiles.Select(d => d.month - 0.5).ToList();
        for (int i = 0; i < centers.Count; i++)
        {
            int j = (i + 1) % centers.Count;
            double ca = centers[i], cb = centers[j];
            if (j == 0) cb += 12;
            double tt = t < ca ? t + 12 : t;
            if (tt >= ca && tt <= cb)
            {
                float mix = (float)((tt - ca) / (cb - ca));
                return (i, j, Math.Clamp(mix, 0f, 1f));
            }
        }
        return (0, 0, 0);
    }

    void LoadTextures()
    {
        _loadCts?.Cancel();
        _loadCts = new CancellationTokenSource();
        var ct = _loadCts.Token;

        string nightPath = Path.Combine(_dataDir, "night.evt");
        if (_dayFiles.Count == 0 && !File.Exists(nightPath))
        {
            ShowError(Loc.T("err.noData"));
            LoadingPanel.Visibility = Visibility.Collapsed;
            return;
        }
        var (a, b, _) = SeasonPair(SimUtc);
        _loadedPair = (a, b);
        var jobs = new List<(GlobeRenderer.Slot slot, string path)>();
        if (a >= 0) jobs.Add((GlobeRenderer.Slot.DayA, _dayFiles[a].path));
        if (File.Exists(nightPath)) jobs.Add((GlobeRenderer.Slot.Night, nightPath));
        if (b >= 0 && b != a) jobs.Add((GlobeRenderer.Slot.DayB, _dayFiles[b].path));

        int quality = _s.TextureQuality;
        LoadingPanel.Visibility = Visibility.Visible;
        LoadingBar.Value = 0;
        _loadTotal = jobs.Count; _loadIndex = 0;
        UpdateTextureInfo();
        _ = Task.Run(async () =>
        {
            try
            {
                foreach (var (slot, path) in jobs)
                {
                    await _renderer.LoadEvtAsync(slot, path, quality, RequestRender, ct);
                    Interlocked.Increment(ref _loadIndex);
                }
                await Dispatcher.InvokeAsync(() => { LoadingPanel.Visibility = Visibility.Collapsed; RequestRender(); });
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                await Dispatcher.InvokeAsync(() => ShowError(Loc.T("err.load", ex.Message)));
            }
        });
    }

    int _loadTotal, _loadIndex;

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
        ErrorPanel.Visibility = Visibility.Visible;
    }

    // ---------------------------------------------------------------- vykresľovanie

    DateTime SimUtc => DateTime.UtcNow + _offset;

    public void RequestRender()
    {
        if (Interlocked.Exchange(ref _renderQueued, 1) == 1) return;
        Dispatcher.BeginInvoke(() =>
        {
            Interlocked.Exchange(ref _renderQueued, 0);
            Gl.InvalidateVisual();
        }, DispatcherPriority.Render);
    }

    void Gl_Render(TimeSpan delta)
    {
        var now = DateTime.UtcNow;
        double dt = (now - _lastFrameReal).TotalSeconds;
        _lastFrameReal = now;
        if (_speed > 1 && !_wallpaper) AdvanceTimelapse(dt);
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
        var (_, _, mix) = SeasonPair(sim);
        _frame.DayMix = mix;

        _renderer.Render(Gl.FrameBufferWidth, Gl.FrameBufferHeight, _frame);

        if (_renderer.HasPendingWork || _animating || (_speed > 1 && !_wallpaper))
            RequestRender();
    }

    void AdvanceTimelapse(double dt)
    {
        dt = Math.Min(dt, 0.25);
        _offset += TimeSpan.FromSeconds(dt * (_speed - 1));
        if (_offset > TimeSpan.FromHours(24)) _offset -= TimeSpan.FromHours(48);
        _suppressSlider = true;
        TimeSlider.Value = _offset.TotalHours;
        _suppressSlider = false;
        _mapDirty = true;
    }

    void OnTick()
    {
        if (_wallpaper) { UpdateWallpaper(); return; }
        var sim = SimUtc;
        var local = sim.ToLocalTime();
        ClockText.Text = local.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
        var tzName = TimeZoneInfo.Local.IsDaylightSavingTime(local) ? Loc.T("time.dst") : Loc.T("time.std");
        DateText.Text = local.ToString(Loc.T("time.dateFormat"), Loc.Culture) + " · " + tzName;

        bool live = _offset == TimeSpan.Zero && _speed == 1;
        LiveText.Text = live ? Loc.T("time.live") : Loc.T("time.backToLive");
        LiveText.Foreground = live ? (Brush)FindResource("Live") : (Brush)FindResource("TextSoft");
        LiveButton.BorderBrush = live ? new SolidColorBrush(Color.FromRgb(0x16, 0xA3, 0x4A)) : (Brush)FindResource("InputBorder");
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

        // výmena sezónnych textúr pri zmene mesiaca
        var (a, b, _) = SeasonPair(sim);
        if (_dayFiles.Count > 2 && (a, b) != _loadedPair && LoadingPanel.Visibility != Visibility.Visible) LoadTextures();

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
        double w = GlobeHost.ActualWidth, h = GlobeHost.ActualHeight;
        if (_s.ShowHomeMarker && w > 0)
        {
            var p = _cam.Project(_s.HomeLat, _s.HomeLon, w, h);
            if (p.HasValue)
            {
                HomeMarker.Visibility = Visibility.Visible;
                Canvas.SetLeft(HomeMarker, p.Value.x - 7);
                Canvas.SetTop(HomeMarker, p.Value.y - 7);
                HomeMarkerLabel.Text = _wallpaper ? "" : _s.HomeName;
            }
            else HomeMarker.Visibility = Visibility.Collapsed;
        }
        else HomeMarker.Visibility = Visibility.Collapsed;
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
        _mapBitmap = new WriteableBitmap(MapW, MapH, 96, 96, PixelFormats.Bgr32, null);
        MiniMap.Source = _mapBitmap;
    }

    static byte[]? LoadSmall(string path)
    {
        if (!File.Exists(path)) return null;
        try
        {
            var img = new BitmapImage();
            img.BeginInit();
            img.UriSource = new Uri(path);
            img.CacheOption = BitmapCacheOption.OnLoad;
            img.DecodePixelWidth = MapW;
            img.EndInit();
            BitmapSource src = new FormatConvertedBitmap(img, PixelFormats.Bgr32, null, 0);
            if (src.PixelWidth != MapW || src.PixelHeight != MapH)
                src = new TransformedBitmap(src, new ScaleTransform((double)MapW / src.PixelWidth, (double)MapH / src.PixelHeight));
            var buf = new byte[MapW * MapH * 4];
            src.CopyPixels(buf, MapW * 4, 0);
            return buf;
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
        _mapBitmap.WritePixels(new Int32Rect(0, 0, MapW, MapH), outBuf, MapW * 4, 0);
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
                fig = new PathFigure { StartPoint = p, IsClosed = false };
                geo.Figures.Add(fig);
            }
            else fig.Segments.Add(new LineSegment(p, true));
            prev = p;
        }
        MiniFootprint.Data = geo;
    }

    void MiniMap_Click(object sender, MouseButtonEventArgs e)
    {
        var p = e.GetPosition(MiniMapHost);
        double lon = p.X / MiniMapHost.Width * 360 - 180, lat = 90 - p.Y / MiniMapHost.Height * 180;
        FlyTo(Math.Clamp(lat, -89, 89), lon);
    }

    // ---------------------------------------------------------------- myš a klávesnica

    void Globe_MouseDown(object sender, MouseButtonEventArgs e)
    {
        var p = e.GetPosition(GlobeHost);
        if (e.ClickCount == 2)
        {
            var ll = _cam.Unproject(p.X, p.Y, GlobeHost.ActualWidth, GlobeHost.ActualHeight);
            if (ll.HasValue) FlyTo(ll.Value.lat, ll.Value.lon, Math.Max(ViewCamera.MinDistance, 1 + (_cam.Distance - 1) * 0.5));
            return;
        }
        _dragStart = p; _lastMouse = p;
        _animating = false;
        GlobeHost.CaptureMouse();
        GlobeHost.Cursor = Cursors.SizeAll;
    }

    void Globe_MouseUp(object sender, MouseButtonEventArgs e)
    {
        _dragStart = null;
        GlobeHost.ReleaseMouseCapture();
        GlobeHost.Cursor = null;
        SaveViewSoon();
    }

    void Globe_MouseMove(object sender, MouseEventArgs e)
    {
        if (_dragStart == null || e.LeftButton != MouseButtonState.Pressed) return;
        var p = e.GetPosition(GlobeHost);
        _cam.Drag(p.X - _lastMouse.X, p.Y - _lastMouse.Y, GlobeHost.ActualHeight);
        _lastMouse = p;
        ViewChanged();
    }

    void Globe_MouseWheel(object sender, MouseWheelEventArgs e)
    {
        _animating = false;
        _cam.Zoom(Math.Pow(0.85, e.Delta / 120.0));
        ViewChanged();
        SaveViewSoon();
    }

    void Globe_SizeChanged(object sender, SizeChangedEventArgs e) { UpdateOverlays(); RequestRender(); }

    void ViewChanged()
    {
        UpdateHud();
        UpdateOverlays();
        RequestRender();
    }

    void OnKey(object sender, KeyEventArgs e)
    {
        if (e.OriginalSource is TextBox && e.Key != Key.Escape) return;
        if (_wallpaper) return;
        switch (e.Key)
        {
            case Key.H: ToggleGlobeOnly(); break;
            case Key.Escape:
                if (_fullscreen) ToggleFullscreen();
                if (_globeOnly) ToggleGlobeOnly();
                break;
            case Key.F11: ToggleFullscreen(); break;
            case Key.F9:
                _renderer.DebugMode = (_renderer.DebugMode + 1) % 5;
                Title = _renderer.DebugMode == 0 ? AppTitle
                    : Loc.T("debug.title", new[] { "", Loc.T("debug.day"), Loc.T("debug.clouds"), Loc.T("debug.night"), Loc.T("debug.nan") }[_renderer.DebugMode]);
                RequestRender();
                break;
            case Key.W: EnterWallpaper(); break;
            case Key.L: GoLive(); break;
            case Key.C: _s.Clouds = !_s.Clouds; ChkClouds.IsChecked = _s.Clouds; LayersChanged(); break;
            case Key.G: _s.Grid = !_s.Grid; ChkGrid.IsChecked = _s.Grid; LayersChanged(); break;
            case Key.Add: case Key.OemPlus: _cam.Zoom(0.8); ViewChanged(); break;
            case Key.Subtract: case Key.OemMinus: _cam.Zoom(1.25); ViewChanged(); break;
            case Key.Left: _cam.Drag(40, 0, GlobeHost.ActualHeight); ViewChanged(); break;
            case Key.Right: _cam.Drag(-40, 0, GlobeHost.ActualHeight); ViewChanged(); break;
            case Key.Up: _cam.Drag(0, 40, GlobeHost.ActualHeight); ViewChanged(); break;
            case Key.Down: _cam.Drag(0, -40, GlobeHost.ActualHeight); ViewChanged(); break;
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
        Dispatcher.BeginInvoke(() => { UpdateHud(); UpdateOverlays(); });
    }

    static Vector3 Slerp(Vector3 a, Vector3 b, float t)
    {
        float dot = Math.Clamp(Vector3.Dot(a, b), -1f, 1f);
        float om = MathF.Acos(dot);
        if (om < 1e-4f) return Vector3.Normalize(Vector3.Lerp(a, b, t));
        if (MathF.PI - om < 1e-3f) // protiľahlé body – cez rovník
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
        _saveTimer ??= new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _saveTimer.Stop();
        _saveTimer.Tick -= SaveTick; _saveTimer.Tick += SaveTick;
        _saveTimer.Start();
    }
    void SaveTick(object? s, EventArgs e) { _saveTimer!.Stop(); SaveSettings(); }

    void SaveSettings()
    {
        if (!_wallpaper) { _s.ViewLat = _cam.Lat; _s.ViewLon = _cam.Lon; _s.ViewDistance = _cam.Distance; }
        if (!_wallpaper && !_fullscreen)
        {
            _s.WinMaximized = WindowState == WindowState.Maximized;
            var r = WindowState == WindowState.Normal ? new Rect(Left, Top, Width, Height) : RestoreBounds;
            if (!r.IsEmpty && r.Width > 100) { _s.WinLeft = r.Left; _s.WinTop = r.Top; _s.WinWidth = r.Width; _s.WinHeight = r.Height; }
        }
        _s.Save();
    }

    // ---------------------------------------------------------------- bočný panel

    void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        SearchPlaceholder.Visibility = string.IsNullOrEmpty(SearchBox.Text) ? Visibility.Visible : Visibility.Collapsed;
        var text = SearchBox.Text;
        var items = new List<object>();
        if (Places.TryParseCoordinates(text, out double la, out double lo))
            items.Add(new Place(Loc.T("search.coords", Places.Format(la, lo)), "", la, lo));
        items.AddRange(Places.Search(text));
        SearchResults.ItemsSource = items;
        SearchPopup.IsOpen = items.Count > 0 && SearchBox.IsKeyboardFocused;
    }

    void SearchBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            if (SearchResults.ItemsSource is List<object> l && l.FirstOrDefault() is Place p) GoToPlace(p);
            e.Handled = true;
        }
        else if (e.Key == Key.Escape) { SearchPopup.IsOpen = false; Keyboard.ClearFocus(); }
    }

    void SearchResult_Click(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).Tag is Place p) GoToPlace(p);
    }

    void GoToPlace(Place p)
    {
        SearchPopup.IsOpen = false;
        SearchBox.Text = "";
        Keyboard.ClearFocus();
        FlyTo(p.Lat, p.Lon);
    }

    void RefreshFavorites()
    {
        var soft = (Brush)FindResource("TextSoft");
        FavoritesList.ItemsSource = _s.Favorites.Select(f => new FavoriteItem { Fav = f, Foreground = soft }).ToList();
    }

    void Favorite_Click(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).Tag is FavoriteItem fi) FlyTo(fi.Fav.Lat, fi.Fav.Lon, fi.Fav.Distance);
    }

    void FavoriteRemove_Click(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).Tag is FavoriteItem fi) { _s.Favorites.Remove(fi.Fav); RefreshFavorites(); _s.Save(); }
    }

    void AddFavorite_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new TextPrompt(Loc.T("fav.dlgTitle"), Loc.T("fav.dlgLabel"), NearestPlaceName(_cam.Lat, _cam.Lon)) { Owner = this };
        if (dlg.ShowDialog() == true && !string.IsNullOrWhiteSpace(dlg.Value))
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

    /// <summary>Posuvniky a volby vrstvy su sede a neaktivne, ked je vrstva vypnuta.</summary>
    void UpdateLayerOptions()
    {
        static void Set(FrameworkElement el, bool on) { el.IsEnabled = on; el.Opacity = on ? 1.0 : 0.35; }
        Set(CloudOptions, ChkClouds.IsChecked == true);
        Set(AtmoOptions, ChkAtmo.IsChecked == true);
        Set(NightDarkOptions, ChkNightDark.IsChecked == true);
        Set(MilkyWayOptions, ChkMilkyWay.IsChecked == true);
    }

    void Layer_Changed(object sender, RoutedEventArgs e)
    {
        _s.Clouds = ChkClouds.IsChecked == true; _s.CityLights = ChkLights.IsChecked == true;
        _s.Atmosphere = ChkAtmo.IsChecked == true; _s.Grid = ChkGrid.IsChecked == true;
        _s.NightDark = ChkNightDark.IsChecked == true;
        _s.MilkyWay = ChkMilkyWay.IsChecked == true;
        _s.Stars = ChkStars.IsChecked == true; _s.ShowHomeMarker = ChkHome.IsChecked == true;
        LayersChanged();
    }

    void MenuLayer_Click(object sender, RoutedEventArgs e)
    {
        _s.Clouds = MenuClouds.IsChecked; _s.CityLights = MenuLights.IsChecked; _s.Grid = MenuGrid.IsChecked;
        ChkClouds.IsChecked = _s.Clouds; ChkLights.IsChecked = _s.CityLights; ChkGrid.IsChecked = _s.Grid;
        LayersChanged();
    }

    // ---------------- farba a viditeľnosť atmosféry
    static readonly (string hex, string name)[] AtmoPresets =
    {
        ("#2B6BFF", Loc.T("atmo.blue")), ("#4DA6FF", Loc.T("atmo.lightBlue")), ("#1E3FFF", Loc.T("atmo.deepBlue")),
        ("#33CCE6", Loc.T("atmo.turquoise")), ("#8C66FF", Loc.T("atmo.violet")), ("#E6EEFF", Loc.T("atmo.white")),
    };

    static Color ParseHex(string hex)
    {
        try { return (Color)ColorConverter.ConvertFromString(hex); } catch { return Color.FromRgb(0x2B, 0x6B, 0xFF); }
    }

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
        foreach (var (hex, name) in AtmoPresets)
            AtmoSwatches.Children.Add(MakeSwatch(ParseHex(hex), name, string.Equals(hex, _s.AtmoColor, StringComparison.OrdinalIgnoreCase), () => SetAtmoColor(hex)));
        // vlastná farba
        var b = MakeSwatch(custom ? ParseHex(_s.AtmoColor) : Colors.Transparent, Loc.T("atmo.custom"), custom, PickAtmoColor);
        if (!custom) b.Content = new TextBlock { Text = "…", Foreground = (Brush)FindResource("TextSoft"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        AtmoSwatches.Children.Add(b);
    }

    Button MakeSwatch(Color c, string name, bool selected, Action onClick)
    {
        var b = new Button
        {
            Width = 30, Height = 30, Margin = new Thickness(0, 0, 6, 6), Cursor = Cursors.Hand, ToolTip = name,
            Background = new SolidColorBrush(c), BorderThickness = new Thickness(selected ? 2 : 1),
            BorderBrush = selected ? Brushes.White : (Brush)FindResource("InputBorder"), FocusVisualStyle = null
        };
        System.Windows.Automation.AutomationProperties.SetName(b, name);
        var tpl = new ControlTemplate(typeof(Button));
        var bd = new FrameworkElementFactory(typeof(Border));
        bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(15));
        bd.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        bd.SetBinding(Border.BorderBrushProperty, new System.Windows.Data.Binding("BorderBrush") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        bd.SetBinding(Border.BorderThicknessProperty, new System.Windows.Data.Binding("BorderThickness") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        bd.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter)));
        tpl.VisualTree = bd;
        b.Template = tpl;
        b.Click += (_, _) => onClick();
        return b;
    }

    void SetAtmoColor(string hex)
    {
        _s.AtmoColor = hex.ToUpperInvariant();
        if (!_s.Atmosphere) { _s.Atmosphere = true; ChkAtmo.IsChecked = true; }
        BuildAtmoSwatches();
        RequestRender();
        _s.Save();
        if (_wallpaper) UpdateWallpaper();
    }

    void PickAtmoColor()
    {
        var c = ParseHex(_s.AtmoColor);
        using var dlg = new System.Windows.Forms.ColorDialog { FullOpen = true, Color = System.Drawing.Color.FromArgb(c.R, c.G, c.B) };
        if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK)
            SetAtmoColor($"#{dlg.Color.R:X2}{dlg.Color.G:X2}{dlg.Color.B:X2}");
    }

    void AtmoStrength_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        AtmoStrengthLabel.Text = $"{e.NewValue:0} %";
        if (!IsLoaded) return;
        _s.AtmoStrength = e.NewValue / 100.0;
        RequestRender();
        SaveViewSoon();
    }

    void NightDark_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        NightDarkLabel.Text = $"{e.NewValue:0} %";
        if (!IsLoaded) return;
        _s.NightDarkness = e.NewValue / 100.0;
        RequestRender();
        SaveViewSoon();
    }

    void MilkyWayOpacity_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        MilkyWayOpacityLabel.Text = $"{e.NewValue:0} %";
        if (!IsLoaded) return;
        _s.MilkyWayOpacity = e.NewValue / 100.0;
        RequestRender();
        SaveViewSoon();
    }

    void CloudOpacity_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        CloudOpacityLabel.Text = $"{e.NewValue:0} %";
        if (!IsLoaded) return;
        _s.CloudOpacity = e.NewValue / 100.0;
        _mapDirty = true;
        RequestRender();
        SaveViewSoon();
    }

    public void SetClouds(bool on) { _s.Clouds = on; ChkClouds.IsChecked = on; LayersChanged(); }
    public bool CloudsOn => _s.Clouds;

    void LayersChanged()
    {
        SyncMenuChecks();
        UpdateLayerOptions();
        _mapDirty = true;
        UpdateMiniMap();
        UpdateOverlays();
        RequestRender();
        _s.Save();
    }

    void SyncMenuChecks()
    {
        MenuClouds.IsChecked = _s.Clouds; MenuLights.IsChecked = _s.CityLights; MenuGrid.IsChecked = _s.Grid;
    }

    void UpdateHomeUi()
    {
        HomeName.Text = _s.HomeName;
        HomeCoords.Text = Places.Format(_s.HomeLat, _s.HomeLon);
    }

    void GoHome_Click(object sender, RoutedEventArgs e) => FlyTo(_s.HomeLat, _s.HomeLon);

    void ChangeHome_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new HomeDialog(_s.HomeName, _s.HomeLat, _s.HomeLon, _cam.Lat, _cam.Lon) { Owner = this };
        if (dlg.ShowDialog() == true)
        {
            _s.HomeName = dlg.PlaceName; _s.HomeLat = dlg.Lat; _s.HomeLon = dlg.Lon;
            _s.Save();
            UpdateHomeUi(); UpdateHud(); UpdateOverlays(); RequestRender();
        }
    }

    void Language_Click(object sender, RoutedEventArgs e)
    {
        string lang = (string)((FrameworkElement)sender).Tag;
        if (lang == Loc.Lang) return;
        _s.Language = lang;
        _s.Save();
        // otázka v novom jazyku
        string prev = Loc.Lang; Loc.Init(lang);
        string title = Loc.T("lang.restartTitle"), text = Loc.T("lang.restartText");
        Loc.Init(prev);
        if (MessageBox.Show(this, text, title, MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
            RestartApp();
    }

    /// <summary>Spustí aplikáciu znova (s rovnakým režimom tapety) a túto ukončí.</summary>
    void RestartApp()
    {
        string exe = Environment.ProcessPath ?? System.Diagnostics.Process.GetCurrentProcess().MainModule!.FileName;
        string args = "--restart" + (_wallpaper ? " --wallpaper" : "");
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe, args) { UseShellExecute = false }); }
        catch (Exception ex) { Log.Write("Restart: " + ex.Message); return; }
        ExitApp();
    }

    void Season_Click(object sender, RoutedEventArgs e)
    {
        int m = int.Parse((string)((FrameworkElement)sender).Tag);
        if (m == _s.SeasonMode) return;
        _s.SeasonMode = m; _s.Save();
        LoadTextures();
    }

    void Quality_Click(object sender, RoutedEventArgs e)
    {
        int q = int.Parse((string)((FrameworkElement)sender).Tag);
        if (q == _s.TextureQuality) return;
        _s.TextureQuality = q; _s.Save();
        LoadTextures();
    }

    void ZoomIn_Click(object sender, RoutedEventArgs e) { _cam.Zoom(0.7); ViewChanged(); SaveViewSoon(); }
    void ZoomOut_Click(object sender, RoutedEventArgs e) { _cam.Zoom(1.4); ViewChanged(); SaveViewSoon(); }
    void ResetZoom_Click(object sender, RoutedEventArgs e) => FlyTo(_cam.Lat, _cam.Lon, ViewCamera.GeoDistance);

    // ---------------------------------------------------------------- čas

    void TimeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_suppressSlider || !IsLoaded) return;
        _offset = TimeSpan.FromHours(Math.Round(e.NewValue * 12) / 12); // krok 5 minút
        _mapDirty = true;
        OnTick();
    }

    void Live_Click(object sender, RoutedEventArgs e) => GoLive();

    void GoLive()
    {
        _offset = TimeSpan.Zero; _speed = 1; Speed1.IsChecked = true;
        _suppressSlider = true; TimeSlider.Value = 0; _suppressSlider = false;
        _mapDirty = true;
        OnTick();
    }

    void Speed_Click(object sender, RoutedEventArgs e)
    {
        _speed = double.Parse((string)((FrameworkElement)sender).Tag, CultureInfo.InvariantCulture);
        _lastFrameReal = DateTime.UtcNow;
        OnTick();
    }

    // ---------------------------------------------------------------- režim "len zemeguľa" a celá obrazovka

    void GlobeOnly_Click(object sender, RoutedEventArgs e) => ToggleGlobeOnly();
    void Fullscreen_Click(object sender, RoutedEventArgs e) => ToggleFullscreen();

    public void ToggleGlobeOnly() => SetGlobeOnly(!_globeOnly, showHint: true);

    void SetGlobeOnly(bool on, bool showHint)
    {
        _globeOnly = on;
        var vis = on ? Visibility.Collapsed : Visibility.Visible;
        Sidebar.Visibility = vis;
        SidebarColumn.Width = on ? new GridLength(0) : new GridLength(300);
        BottomPanel.Visibility = vis;
        ZoomButtons.Visibility = vis;
        Hud.Visibility = vis;
        MenuGlobeOnly.Header = on ? Loc.T("menu.showControls") : Loc.T("menu.globeOnly");
        if (on && showHint)
        {
            GlobeOnlyHint.Visibility = Visibility.Visible;
            var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3.5) };
            t.Tick += (_, _) => { t.Stop(); GlobeOnlyHint.Visibility = Visibility.Collapsed; };
            t.Start();
        }
        else GlobeOnlyHint.Visibility = Visibility.Collapsed;
        UpdateOverlays();
        RequestRender();
    }

    void ToggleFullscreen()
    {
        if (_wallpaper) return;
        if (!_fullscreen)
        {
            _prevState = WindowState; _prevStyle = WindowStyle; _prevResize = ResizeMode;
            WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize;
            if (WindowState == WindowState.Maximized) WindowState = WindowState.Normal;
            WindowState = WindowState.Maximized;
            _fullscreen = true;
        }
        else
        {
            WindowStyle = _prevStyle; ResizeMode = _prevResize;
            WindowState = _prevState;
            _fullscreen = false;
        }
        FullscreenIcon.Text = _fullscreen ? "\uE73F" : "\uE740";   // BackToWindow / FullScreen
        RequestRender();
    }

    // ---------------------------------------------------------------- živá tapeta

    void Wallpaper_Click(object sender, RoutedEventArgs e) => EnterWallpaper();

    public bool IsWallpaper => _wallpaper;

    // Tapeta = obrázok vykreslený v rozlíšení monitora a nastavený cez IDesktopWallpaper.
    // Funguje na všetkých verziách Windows (aj 24H2+) a pre každý monitor zvlášť.
    static string WallpaperDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EarthView", "wallpaper");
    int _wallFlip;
    DispatcherTimer? _pumpTimer;

    public void EnterWallpaper()
    {
        if (_wallpaper) return;
        if (_fullscreen) ToggleFullscreen();
        SaveSettings();
        var monitors = DesktopWallpaper.GetMonitors();
        if (monitors.Count == 0)
        {
            MessageBox.Show(this, Loc.T("err.monitors"), "EarthView", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        // zapamätať pôvodné tapety (ak to nie sú naše vlastné obrázky)
        foreach (var m in monitors)
        {
            var cur = DesktopWallpaper.Get(m.Id);
            if (!string.IsNullOrEmpty(cur) && !cur.StartsWith(WallpaperDir, StringComparison.OrdinalIgnoreCase))
                _s.OriginalWallpapers[m.Id] = cur;
        }
        var pos = DesktopWallpaper.GetPosition();
        if (pos.HasValue && !_s.WasWallpaperActive) _s.OriginalWallpaperPosition = pos;
        DesktopWallpaper.SetPosition(DesktopWallpaper.PositionFill);

        _wallpaper = true;
        _speed = 1; Speed1.IsChecked = true;
        _s.WasWallpaperActive = true; _s.Save();
        Hide();
        _tick.Interval = TimeSpan.FromSeconds(Math.Max(30, _s.WallpaperRefreshSeconds));
        _tray?.Update();
        _tray?.ShowBalloonOnce(Loc.T("wp.balloonTitle"), Loc.T("wp.balloonText", RefreshLabel()));
        UpdateWallpaperSoon();
    }

    string RefreshLabel() => _s.WallpaperRefreshSeconds >= 60 ? $"{_s.WallpaperRefreshSeconds / 60} min" : $"{_s.WallpaperRefreshSeconds} s";

    /// <summary>Počká na načítanie textúr (okno je skryté, frontu treba pumpovať ručne) a vykreslí tapetu.</summary>
    void UpdateWallpaperSoon()
    {
        _pumpTimer ??= new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        _pumpTimer.Tick -= PumpTick; _pumpTimer.Tick += PumpTick;
        _pumpTimer.Start();
    }

    void PumpTick(object? sender, EventArgs e)
    {
        if (!_wallpaper) { _pumpTimer!.Stop(); return; }
        try { Gl.Context?.MakeCurrent(); _renderer.PumpJobs(); } catch { }
        bool loading = LoadingPanel.Visibility == Visibility.Visible || _renderer.HasPendingWork;
        if (loading) return;
        _pumpTimer!.Stop();
        UpdateWallpaper();
    }

    void UpdateWallpaper()
    {
        if (!_wallpaper || !_renderer.Initialized) return;
        try
        {
            Gl.Context?.MakeCurrent();
            Directory.CreateDirectory(WallpaperDir);
            var monitors = DesktopWallpaper.GetMonitors();
            _wallFlip ^= 1;
            var sim = SimUtc;
            var (_, _, mix) = SeasonPair(sim);
            foreach (var m in monitors)
            {
                if (_s.WallpaperMonitor >= 0 && m.Index != _s.WallpaperMonitor) continue;
                int w = Math.Clamp(m.Rect.Width, 320, 7680), h = Math.Clamp(m.Rect.Height, 240, 4320);
                var cam = new ViewCamera { Lat = _cam.Lat, Lon = _cam.Lon };
                // vzdialenosť tak, aby zemeguľa zaberala požadovanú časť výšky obrazovky
                double scale = Math.Clamp(_s.WallpaperGlobeScale, 0.3, 1.0);
                cam.Distance = Math.Clamp(1.0 / Math.Sin(Math.Atan(scale * cam.TanHalf)), ViewCamera.MinDistance, ViewCamera.MaxDistance);
                var f = new FrameParams
                {
                    Camera = cam, TimeUtc = sim, Clouds = _s.Clouds, CloudOpacity = (float)Math.Clamp(_s.CloudOpacity, 0, 1), AtmoColor = AtmoVector(_s.AtmoColor), AtmoStrength = (float)Math.Clamp(_s.AtmoStrength, 0, 1.5), Lights = _s.CityLights, Atmosphere = _s.Atmosphere,
                    Grid = _s.Grid, Stars = _s.Stars, NightDark = _s.NightDark, NightDarkness = (float)Math.Clamp(_s.NightDarkness, 0, 1), MilkyWay = _s.MilkyWay, MilkyWayOpacity = (float)Math.Clamp(_s.MilkyWayOpacity, 0, 1), Exposure = (float)_s.Exposure, DayMix = mix
                };
                byte[] px = _renderer.RenderOffscreen(w, h, f);
                var bmp = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgr32, null, px, w * 4);
                var enc = new JpegBitmapEncoder { QualityLevel = 95 };
                enc.Frames.Add(BitmapFrame.Create(bmp));
                // striedame dva názvy – Windows by rovnaký súbor nemusel znova načítať
                string file = Path.Combine(WallpaperDir, $"earth_{m.Index}_{_wallFlip}.jpg");
                using (var fs = File.Create(file)) enc.Save(fs);
                bool ok = DesktopWallpaper.Set(m.Id, file);
                Log.Write($"Tapeta monitor {m.Index + 1} {w}x{h} -> {(ok ? "OK" : "CHYBA")}");
            }
        }
        catch (Exception ex) { Log.Write("UpdateWallpaper: " + ex); }
    }

    public void ExitWallpaper() => ExitWallpaper(true);

    void ExitWallpaper(bool restoreWindow)
    {
        if (!_wallpaper) return;
        _wallpaper = false;
        _pumpTimer?.Stop();
        RestoreOriginalWallpapers();
        _tick.Interval = TimeSpan.FromSeconds(1);
        _s.WasWallpaperActive = false; _s.Save();
        _tray?.Update();
        if (!restoreWindow) return;
        Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
        RequestRender();
    }

    void RestoreOriginalWallpapers()
    {
        foreach (var m in DesktopWallpaper.GetMonitors())
        {
            if (_s.OriginalWallpapers.TryGetValue(m.Id, out var orig) && File.Exists(orig)) DesktopWallpaper.Set(m.Id, orig);
        }
        if (_s.OriginalWallpaperPosition.HasValue) DesktopWallpaper.SetPosition(_s.OriginalWallpaperPosition.Value);
    }

    void BuildMonitorList()
    {
        MonitorList.Children.Clear();
        var items = new List<(int idx, string label)> { (-1, Loc.T("wp.allMonitors")) };
        foreach (var m in DesktopWallpaper.GetMonitors()) items.Add((m.Index, m.ToString()));
        foreach (var (idx, label) in items)
        {
            var rb = new RadioButton
            {
                Content = label, Tag = idx, GroupName = "mon", Style = (Style)FindResource("SpeedToggle"),
                IsChecked = idx == _s.WallpaperMonitor, Margin = new Thickness(0, 0, 0, 4),
                HorizontalContentAlignment = HorizontalAlignment.Left
            };
            rb.Click += (s, _) =>
            {
                _s.WallpaperMonitor = (int)((FrameworkElement)s!).Tag; _s.Save();
                if (_wallpaper) { RestoreOriginalWallpapers(); UpdateWallpaper(); }
            };
            MonitorList.Children.Add(rb);
        }
    }

    void Refresh_Click(object sender, RoutedEventArgs e)
    {
        _s.WallpaperRefreshSeconds = int.Parse((string)((FrameworkElement)sender).Tag);
        _s.Save();
        if (_wallpaper) _tick.Interval = TimeSpan.FromSeconds(Math.Max(30, _s.WallpaperRefreshSeconds));
    }

    void GlobeSize_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        GlobeSizeLabel.Text = Loc.T("wp.size", e.NewValue.ToString("0"));
        if (!IsLoaded) return;
        _s.WallpaperGlobeScale = e.NewValue / 100.0;
        _s.Save();
        if (_wallpaper) UpdateWallpaper();
    }

    void Autostart_Click(object sender, RoutedEventArgs e)
    {
        _s.StartWithWindows = ChkAutostart.IsChecked == true;
        _s.StartAsWallpaper = ChkAutostartWallpaper.IsChecked == true;
        ChkAutostartWallpaper.IsEnabled = _s.StartWithWindows;
        AutoStart.Set(_s.StartWithWindows, _s.StartAsWallpaper);
        _s.Save();
    }

    // ---------------------------------------------------------------- zatvorenie

    public void ExitApp() => Close();

    void OnClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (_wallpaper) ExitWallpaper(false);
        SaveSettings();
        _tick.Stop();
        _loadCts?.Cancel();
        _clouds.Dispose();
        _tray?.Dispose();
        try { _renderer.Dispose(); } catch { }
        Application.Current.Shutdown();
    }
}
