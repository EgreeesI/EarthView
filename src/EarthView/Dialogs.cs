using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using EarthView.Core;
using EarthView.Services;

namespace EarthView;

/// <summary>Základ tmavých dialógov (vytvárané v kóde – bez XAML).</summary>
public abstract class DarkDialog : Window
{
    protected readonly StackPanel Body = new() { Margin = new Thickness(22) };

    protected DarkDialog(string title)
    {
        Title = title;
        SizeToContent = SizeToContent.Height;
        Width = 380;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;
        Background = (Brush)Application.Current.FindResource("Panel");
        FontFamily = (FontFamily)Application.Current.FindResource("UiFont");
        Content = Body;
        SourceInitialized += (_, _) => DarkTitleBar.Apply(new WindowInteropHelper(this).Handle);
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) { DialogResult = false; } };
    }

    protected TextBlock Label(string text) => new()
    {
        Text = text, FontSize = 12, Margin = new Thickness(0, 0, 0, 6),
        Foreground = (Brush)Application.Current.FindResource("Muted")
    };

    protected TextBox Input(string text) => new()
    {
        Text = text, Style = (Style)Application.Current.FindResource("DarkTextBox"), Margin = new Thickness(0, 0, 0, 14)
    };

    protected Button Btn(string text, bool accent, RoutedEventHandler click)
    {
        var b = new Button
        {
            Content = text, Style = (Style)Application.Current.FindResource(accent ? "AccentButton" : "OutlineButton"),
            HorizontalContentAlignment = HorizontalAlignment.Center, MinWidth = 100, Margin = new Thickness(8, 0, 0, 0), IsDefault = accent
        };
        b.Click += click;
        return b;
    }

    protected StackPanel Buttons(params Button[] buttons)
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 6, 0, 0) };
        foreach (var b in buttons) p.Children.Add(b);
        return p;
    }
}

public sealed class TextPrompt : DarkDialog
{
    readonly TextBox _box;
    public string Value => _box.Text;

    public TextPrompt(string title, string label, string initial) : base(title)
    {
        Body.Children.Add(Label(label));
        _box = Input(initial);
        Body.Children.Add(_box);
        Body.Children.Add(Buttons(Btn(Loc.T("dlg.cancel"), false, (_, _) => DialogResult = false), Btn(Loc.T("dlg.save"), true, (_, _) => DialogResult = true)));
        Loaded += (_, _) => { _box.Focus(); _box.SelectAll(); };
    }
}

/// <summary>Ručné zadanie mojej polohy (názov + súradnice, alebo vyhľadanie mesta).</summary>
public sealed class HomeDialog : DarkDialog
{
    readonly TextBox _name, _lat, _lon;
    readonly TextBlock _msg;
    public string PlaceName { get; private set; } = "";
    public double Lat { get; private set; }
    public double Lon { get; private set; }

    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public HomeDialog(string name, double lat, double lon, double viewLat, double viewLon) : base(Loc.T("home.title"))
    {
        Body.Children.Add(Label(Loc.T("home.nameLabel")));
        var row = new DockPanel { Margin = new Thickness(0, 0, 0, 14) };
        _name = Input(name); _name.Margin = new Thickness(0);
        var find = Btn(Loc.T("home.find"), false, (_, _) => Find());
        find.MinWidth = 70; DockPanel.SetDock(find, Dock.Right);
        row.Children.Add(find); row.Children.Add(_name);
        Body.Children.Add(row);

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        var c1 = new StackPanel(); c1.Children.Add(Label(Loc.T("home.lat"))); _lat = Input(lat.ToString("0.0000", Inv)); c1.Children.Add(_lat);
        var c2 = new StackPanel(); c2.Children.Add(Label(Loc.T("home.lon"))); _lon = Input(lon.ToString("0.0000", Inv)); c2.Children.Add(_lon);
        Grid.SetColumn(c2, 2);
        grid.Children.Add(c1); grid.Children.Add(c2);
        Body.Children.Add(grid);

        var useView = Btn(Loc.T("home.useView"), false, (_, _) =>
        {
            _lat.Text = viewLat.ToString("0.0000", Inv); _lon.Text = viewLon.ToString("0.0000", Inv);
        });
        useView.Margin = new Thickness(0, 0, 0, 10); useView.HorizontalAlignment = HorizontalAlignment.Left;
        Body.Children.Add(useView);

        _msg = new TextBlock { Foreground = new SolidColorBrush(Color.FromRgb(0xFC, 0xA5, 0xA5)), FontSize = 12, TextWrapping = TextWrapping.Wrap };
        Body.Children.Add(_msg);
        Body.Children.Add(Buttons(Btn(Loc.T("dlg.cancel"), false, (_, _) => DialogResult = false), Btn(Loc.T("dlg.save"), true, (_, _) => Save())));
    }

    void Find()
    {
        var p = Places.Search(_name.Text, 1).FirstOrDefault();
        if (p == null) { _msg.Text = Loc.T("home.notFound"); return; }
        _name.Text = p.DisplayName;
        _lat.Text = p.Lat.ToString("0.0000", Inv); _lon.Text = p.Lon.ToString("0.0000", Inv);
        _msg.Text = "";
    }

    static bool TryNum(string s, out double v) =>
        double.TryParse(s.Trim().Replace(',', '.'), NumberStyles.Float, Inv, out v);

    void Save()
    {
        if (!TryNum(_lat.Text, out double la) || la < -90 || la > 90) { _msg.Text = Loc.T("home.badLat"); return; }
        if (!TryNum(_lon.Text, out double lo) || lo < -180 || lo > 180) { _msg.Text = Loc.T("home.badLon"); return; }
        PlaceName = string.IsNullOrWhiteSpace(_name.Text) ? Loc.T("home.default") : _name.Text.Trim();
        Lat = la; Lon = lo;
        DialogResult = true;
    }
}

/// <summary>
/// Pokročilé nastavenia: zdroje dát oblačnosti (API), interval sťahovania, rozlíšenie,
/// doplnenie z NASA GIBS, expozícia a cesty k súborom aplikácie.
/// </summary>
public sealed class AdvancedSettingsDialog : DarkDialog
{
    readonly AppSettings _s;
    readonly CheckBox _online, _gibs;
    readonly TextBox _source, _gibsUrl;
    readonly RadioButton _r2048, _r4096, _r8192;
    readonly Slider _refresh, _exposure;
    readonly TextBlock _refreshLabel, _exposureLabel, _msg;
    readonly StackPanel _onlinePart;
    readonly Action _downloadNow;

    public AdvancedSettingsDialog(AppSettings s, Action downloadNow) : base(Loc.T("adv.title"))
    {
        _s = s; _downloadNow = downloadNow;
        Width = 560;
        Body.Margin = new Thickness(0);
        var inner = new StackPanel { Margin = new Thickness(22, 20, 22, 8) };
        var scroll = new ScrollViewer { Content = inner, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = 620 };
        Body.Children.Add(scroll);

        // ---- dáta oblačnosti
        inner.Children.Add(Header(Loc.T("adv.cloudsHeader")));
        _online = Switch(Loc.T("adv.online"), Loc.T("adv.onlineTip"));
        inner.Children.Add(_online);
        _onlinePart = new StackPanel { Margin = new Thickness(0, 4, 0, 0) };
        inner.Children.Add(_onlinePart);

        _onlinePart.Children.Add(Label(Loc.T("adv.source")));
        _source = Input(""); _source.Margin = new Thickness(0, 0, 0, 4);
        _onlinePart.Children.Add(_source);
        _onlinePart.Children.Add(Hint(Loc.T("adv.sourceHint")));

        _onlinePart.Children.Add(Label(Loc.T("adv.resolution")));
        var seg = new UniformGrid { Columns = 3 };
        _r2048 = Seg("2048", "res"); _r4096 = Seg("4096", "res"); _r8192 = Seg("8192", "res");
        seg.Children.Add(_r2048); seg.Children.Add(_r4096); seg.Children.Add(_r8192);
        _onlinePart.Children.Add(new Border
        {
            Background = (Brush)Application.Current.FindResource("Input"), CornerRadius = new CornerRadius(8),
            Padding = new Thickness(3), Margin = new Thickness(0, 0, 0, 14), Child = seg
        });

        _onlinePart.Children.Add(Label(Loc.T("adv.refresh")));
        (_refresh, _refreshLabel) = SliderRow(_onlinePart, 1, 24, 1, v => $"{v:0} h");
        _onlinePart.Children.Add(Hint(Loc.T("adv.refreshHint")));

        _gibs = Switch(Loc.T("adv.gibs"), null);
        _onlinePart.Children.Add(_gibs);
        _onlinePart.Children.Add(Label(Loc.T("adv.gibsUrl")));
        _gibsUrl = Input(""); _gibsUrl.Margin = new Thickness(0, 0, 0, 4); _gibsUrl.FontSize = 11;
        _onlinePart.Children.Add(_gibsUrl);
        _onlinePart.Children.Add(Hint(Loc.T("adv.gibsHint")));

        var dl = Btn(Loc.T("adv.downloadNow"), false, (_, _) => DownloadNow());
        dl.HorizontalAlignment = HorizontalAlignment.Left; dl.Margin = new Thickness(0, 0, 0, 18);
        _onlinePart.Children.Add(dl);

        // ---- obraz
        inner.Children.Add(Header(Loc.T("adv.imageHeader")));
        inner.Children.Add(Label(Loc.T("adv.exposure")));
        (_exposure, _exposureLabel) = SliderRow(inner, 50, 200, 5, v => $"{v:0} %");

        // ---- súbory
        inner.Children.Add(Header(Loc.T("adv.filesHeader")));
        inner.Children.Add(PathRow(Loc.T("adv.cache"), Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EarthView", "clouds")));
        inner.Children.Add(PathRow(Loc.T("adv.settingsFile"), AppSettings.Dir));
        inner.Children.Add(PathRow(Loc.T("adv.log"), Log.FilePath));

        _msg = new TextBlock { Foreground = new SolidColorBrush(Color.FromRgb(0xFC, 0xA5, 0xA5)), FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(22, 0, 22, 0) };
        Body.Children.Add(_msg);

        var footer = new DockPanel { Margin = new Thickness(22, 10, 22, 20), LastChildFill = false };
        var def = Btn(Loc.T("adv.defaults"), false, (_, _) => Fill(defaults: true));
        def.Margin = new Thickness(0);
        DockPanel.SetDock(def, Dock.Left);
        footer.Children.Add(def);
        var right = Buttons(Btn(Loc.T("dlg.cancel"), false, (_, _) => DialogResult = false), Btn(Loc.T("dlg.save"), true, (_, _) => Save()));
        right.Margin = new Thickness(0);
        DockPanel.SetDock(right, Dock.Right);
        footer.Children.Add(right);
        Body.Children.Add(footer);

        _online.Checked += (_, _) => UpdateEnabled(); _online.Unchecked += (_, _) => UpdateEnabled();
        _gibs.Checked += (_, _) => UpdateEnabled(); _gibs.Unchecked += (_, _) => UpdateEnabled();
        Fill(defaults: false);

        TextBlock Header(string t) => new()
        {
            Text = t, Style = (Style)Application.Current.FindResource("SectionHeader"), Margin = new Thickness(0, 6, 0, 10)
        };
        TextBlock Hint(string t) => new()
        {
            Text = t, FontSize = 11, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 14),
            Foreground = (Brush)Application.Current.FindResource("Muted")
        };
        CheckBox Switch(string t, string? tip) => new()
        {
            Content = new TextBlock { Text = t, TextWrapping = TextWrapping.Wrap, MaxWidth = 440 },
            Style = (Style)Application.Current.FindResource("Switch"), Margin = new Thickness(0, 0, 0, 10), ToolTip = tip
        };
        RadioButton Seg(string t, string group) => new()
        {
            Content = t, GroupName = group, Tag = t, Style = (Style)Application.Current.FindResource("Segment")
        };
        (Slider, TextBlock) SliderRow(Panel parent, double min, double max, double step, Func<double, string> fmt)
        {
            var lbl = new TextBlock
            {
                Width = 48, TextAlignment = TextAlignment.Right, FontSize = 11, VerticalAlignment = VerticalAlignment.Center,
                FontFamily = (FontFamily)Application.Current.FindResource("MonoFont"), Foreground = (Brush)Application.Current.FindResource("Muted")
            };
            var sl = new Slider
            {
                Minimum = min, Maximum = max, SmallChange = step, LargeChange = step, TickFrequency = step,
                IsSnapToTickEnabled = true, IsMoveToPointEnabled = true, VerticalAlignment = VerticalAlignment.Center
            };
            sl.ValueChanged += (_, e) => lbl.Text = fmt(e.NewValue);
            var row = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
            DockPanel.SetDock(lbl, Dock.Right);
            row.Children.Add(lbl); row.Children.Add(sl);
            parent.Children.Add(row);
            return (sl, lbl);
        }
        FrameworkElement PathRow(string title, string path)
        {
            var row = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            var open = Btn(Loc.T("adv.open"), false, (_, _) => OpenPath(path));
            open.MinWidth = 80; open.Margin = new Thickness(10, 0, 0, 0); open.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(open, Dock.Right);
            row.Children.Add(open);
            var txt = new StackPanel();
            txt.Children.Add(new TextBlock { Text = title, FontSize = 12, Foreground = (Brush)Application.Current.FindResource("TextSoft") });
            txt.Children.Add(new TextBox
            {
                Text = path, IsReadOnly = true, BorderThickness = new Thickness(0), Background = Brushes.Transparent, Padding = new Thickness(0),
                FontSize = 11, FontFamily = (FontFamily)Application.Current.FindResource("MonoFont"),
                Foreground = (Brush)Application.Current.FindResource("Muted"), TextWrapping = TextWrapping.Wrap
            });
            row.Children.Add(txt);
            return row;
        }
    }

    void Fill(bool defaults)
    {
        _online.IsChecked = defaults || _s.CloudsOnline;
        _source.Text = defaults || string.IsNullOrWhiteSpace(_s.CloudSourceUrl) ? CloudOptions.DefaultSourceUrl : _s.CloudSourceUrl;
        int res = defaults ? CloudOptions.DefaultResolution : _s.CloudResolution;
        (res >= 8192 ? _r8192 : res >= 4096 ? _r4096 : _r2048).IsChecked = true;
        _refresh.Value = defaults ? CloudOptions.DefaultRefreshHours : CloudOptions.ClampHours(_s.CloudRefreshHours);
        _gibs.IsChecked = defaults || _s.UseGibs;
        _gibsUrl.Text = defaults || string.IsNullOrWhiteSpace(_s.GibsUrl) ? CloudOptions.DefaultGibsUrl : _s.GibsUrl;
        _exposure.Value = Math.Round(Math.Clamp(defaults ? 1.0 : _s.Exposure, 0.5, 2.0) * 100);
        _refreshLabel.Text = $"{_refresh.Value:0} h"; _exposureLabel.Text = $"{_exposure.Value:0} %";
        _msg.Text = "";
        UpdateEnabled();
    }

    void UpdateEnabled()
    {
        bool on = _online.IsChecked == true;
        _onlinePart.IsEnabled = on; _onlinePart.Opacity = on ? 1 : 0.4;
        bool g = on && _gibs.IsChecked == true;
        _gibsUrl.IsEnabled = g; _gibsUrl.Opacity = g ? 1 : 0.5;
    }

    bool Validate()
    {
        _msg.Foreground = new SolidColorBrush(Color.FromRgb(0xFC, 0xA5, 0xA5));
        if (_online.IsChecked != true) { _msg.Text = ""; return true; }
        if (!CloudOptions.IsValidUrl(_source.Text)) { _msg.Text = Loc.T("adv.badUrl", Loc.T("adv.source")); _source.Focus(); return false; }
        if (_gibs.IsChecked == true && !CloudOptions.IsValidUrl(_gibsUrl.Text)) { _msg.Text = Loc.T("adv.badUrl", Loc.T("adv.gibsUrl")); _gibsUrl.Focus(); return false; }
        _msg.Text = "";
        return true;
    }

    void WriteTo(AppSettings s)
    {
        s.CloudsOnline = _online.IsChecked == true;
        if (CloudOptions.IsValidUrl(_source.Text)) s.CloudSourceUrl = _source.Text.Trim();
        s.CloudResolution = _r8192.IsChecked == true ? 8192 : _r4096.IsChecked == true ? 4096 : 2048;
        s.CloudRefreshHours = _refresh.Value;
        s.UseGibs = _gibs.IsChecked == true;
        if (CloudOptions.IsValidUrl(_gibsUrl.Text)) s.GibsUrl = _gibsUrl.Text.Trim();
        s.Exposure = _exposure.Value / 100.0;
    }

    void Save()
    {
        if (!Validate()) return;
        WriteTo(_s);
        DialogResult = true;
    }

    void DownloadNow()
    {
        if (!Validate()) return;
        WriteTo(_s);            // stiahne sa s práve zadanými hodnotami
        _downloadNow();
        _msg.Foreground = (Brush)Application.Current.FindResource("Live");
        _msg.Text = Loc.T("adv.downloadStarted");
    }

    void OpenPath(string path)
    {
        try
        {
            // priečinok (vytvorí sa, ak ešte neexistuje) alebo súbor; inak jeho priečinok
            string target = File.Exists(path) ? path
                : Path.HasExtension(path) ? Path.GetDirectoryName(path)! : path;
            if (!File.Exists(target)) Directory.CreateDirectory(target);
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(target) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Log.Write("Open path: " + ex.Message);
            _msg.Text = Loc.T("adv.cantOpen", path);
        }
    }
}

/// <summary>
/// Nastavenia živej tapety (monitor, obnovovanie, veľkosť zemegule, spustenie s Windows).
/// Zmeny sa uplatnia hneď – hlavné okno dostane oznámenie cez callbacky.
/// </summary>
public sealed class WallpaperSettingsDialog : DarkDialog
{
    readonly AppSettings _s;
    readonly CheckBox _autostart, _autostartWp;
    readonly TextBlock _sizeLabel;

    public WallpaperSettingsDialog(AppSettings s, Action monitorChanged, Action refreshChanged, Action sizeChanged) : base(Loc.T("wp.settings"))
    {
        _s = s;
        Width = 400;

        // monitor
        Body.Children.Add(Label(Loc.T("wp.monitor")));
        var monitors = new StackPanel { Margin = new Thickness(0, 0, 0, 14) };
        var items = new System.Collections.Generic.List<(int idx, string label)> { (-1, Loc.T("wp.allMonitors")) };
        try { foreach (var m in DesktopWallpaper.GetMonitors()) items.Add((m.Index, m.ToString())); }
        catch (Exception ex) { Log.Write("Monitors: " + ex.Message); }
        foreach (var (idx, label) in items)
        {
            var rb = new RadioButton
            {
                Content = label, Tag = idx, GroupName = "mon", Style = (Style)Application.Current.FindResource("SpeedToggle"),
                IsChecked = idx == _s.WallpaperMonitor, Margin = new Thickness(0, 0, 0, 4), HorizontalContentAlignment = HorizontalAlignment.Left
            };
            rb.Click += (o, _) => { _s.WallpaperMonitor = (int)((FrameworkElement)o!).Tag; _s.Save(); monitorChanged(); };
            monitors.Children.Add(rb);
        }
        Body.Children.Add(monitors);

        // obnovovanie
        Body.Children.Add(Label(Loc.T("wp.refresh")));
        var grid = new UniformGrid { Columns = 4 };
        foreach (var (sec, text) in new[] { (30, "30 s"), (60, "1 min"), (120, "2 min"), (300, "5 min") })
        {
            var rb = new RadioButton
            {
                Content = text, Tag = sec, GroupName = "r", Style = (Style)Application.Current.FindResource("Segment"),
                IsChecked = sec == _s.WallpaperRefreshSeconds
            };
            rb.Click += (o, _) => { _s.WallpaperRefreshSeconds = (int)((FrameworkElement)o!).Tag; _s.Save(); refreshChanged(); };
            grid.Children.Add(rb);
        }
        Body.Children.Add(new Border
        {
            Background = (Brush)Application.Current.FindResource("Input"), CornerRadius = new CornerRadius(8),
            Padding = new Thickness(3), Margin = new Thickness(0, 0, 0, 14), Child = grid
        });

        // veľkosť zemegule
        _sizeLabel = Label(Loc.T("wp.size", Math.Round(_s.WallpaperGlobeScale * 100).ToString("0")));
        Body.Children.Add(_sizeLabel);
        var size = new Slider
        {
            Minimum = 40, Maximum = 100, TickFrequency = 5, IsSnapToTickEnabled = true, IsMoveToPointEnabled = true,
            Value = Math.Round(_s.WallpaperGlobeScale * 100), Style = (Style)Application.Current.FindResource("DarkSlider"),
            Margin = new Thickness(0, 0, 0, 14)
        };
        size.ValueChanged += (_, e) =>
        {
            _sizeLabel.Text = Loc.T("wp.size", e.NewValue.ToString("0"));
            _s.WallpaperGlobeScale = e.NewValue / 100.0; _s.Save(); sizeChanged();
        };
        Body.Children.Add(size);

        // spustenie s Windows
        _autostart = new CheckBox { Content = Loc.T("wp.autostart"), Style = (Style)Application.Current.FindResource("Switch"), IsChecked = _s.StartWithWindows, Margin = new Thickness(0, 0, 0, 6) };
        _autostartWp = new CheckBox { Content = Loc.T("wp.autostartWp"), Style = (Style)Application.Current.FindResource("Switch"), IsChecked = _s.StartAsWallpaper, IsEnabled = _s.StartWithWindows, Margin = new Thickness(0, 0, 0, 10) };
        _autostart.Click += (_, _) => Autostart();
        _autostartWp.Click += (_, _) => Autostart();
        Body.Children.Add(_autostart);
        Body.Children.Add(_autostartWp);

        Body.Children.Add(Buttons(Btn(Loc.T("dlg.close"), true, (_, _) => DialogResult = true)));
    }

    void Autostart()
    {
        _s.StartWithWindows = _autostart.IsChecked == true;
        _s.StartAsWallpaper = _autostartWp.IsChecked == true;
        _autostartWp.IsEnabled = _s.StartWithWindows;
        AutoStart.Set(_s.StartWithWindows, _s.StartAsWallpaper);
        _s.Save();
    }
}
