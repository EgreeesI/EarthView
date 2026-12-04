using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using EarthView.Core;

namespace EarthView;

/// <summary>Základ tmavých dialógov (vytvárané v kóde).</summary>
public abstract class DarkDialog : Window
{
    protected readonly StackPanel Body = new() { Margin = new Thickness(22) };
    public bool Ok { get; protected set; }

    protected DarkDialog(string title)
    {
        Title = title;
        SizeToContent = SizeToContent.Height;
        Width = 400;
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;
        Background = Res("Panel");
        Content = Body;
        KeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };
    }

    protected static IBrush Res(string key) =>
        Application.Current!.TryGetResource(key, null, out var v) && v is IBrush b ? b : Brushes.Gray;

    protected TextBlock Label(string text) => new()
    {
        Text = text, FontSize = 12, Margin = new Thickness(0, 0, 0, 6), Foreground = Res("Muted"), TextWrapping = TextWrapping.Wrap
    };

    protected TextBox Input(string text)
    {
        var t = new TextBox { Text = text, Margin = new Thickness(0, 0, 0, 14) };
        t.Classes.Add("dark");
        return t;
    }

    protected Button Btn(string text, bool accent, Action click)
    {
        var b = new Button { Content = text, MinWidth = 100, Margin = new Thickness(8, 0, 0, 0), HorizontalContentAlignment = HorizontalAlignment.Center };
        b.Classes.Add(accent ? "accent" : "outline");
        if (accent) b.IsDefault = true;
        b.Click += (_, _) => click();
        return b;
    }

    protected StackPanel Buttons(params Button[] buttons)
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 6, 0, 0) };
        foreach (var b in buttons) p.Children.Add(b);
        return p;
    }

    public async Task<bool> ShowFor(Window owner)
    {
        await ShowDialog(owner);
        return Ok;
    }
}

public sealed class TextPrompt : DarkDialog
{
    readonly TextBox _box;
    public string Value => _box.Text ?? "";

    public TextPrompt(string title, string label, string initial) : base(title)
    {
        Body.Children.Add(Label(label));
        _box = Input(initial);
        Body.Children.Add(_box);
        Body.Children.Add(Buttons(Btn(Loc.T("dlg.cancel"), false, Close), Btn(Loc.T("dlg.save"), true, () => { Ok = true; Close(); })));
        Opened += (_, _) => { _box.Focus(); _box.SelectAll(); };
    }
}

/// <summary>Otázka Áno / Nie.</summary>
public sealed class ConfirmDialog : DarkDialog
{
    public ConfirmDialog(string title, string text, string yes, string no) : base(title)
    {
        Body.Children.Add(new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 16) });
        Body.Children.Add(Buttons(Btn(no, false, Close), Btn(yes, true, () => { Ok = true; Close(); })));
    }
}

/// <summary>Vlastná farba atmosféry.</summary>
public sealed class ColorDialog : DarkDialog
{
    readonly ColorView _picker;
    public Color Value => _picker.Color;

    public ColorDialog(string title, Color initial) : base(title)
    {
        Width = 520;
        _picker = new ColorView
        {
            Color = initial, IsAlphaEnabled = false, IsAlphaVisible = false,
            IsColorPaletteVisible = false, Margin = new Thickness(0, 0, 0, 12)
        };
        Body.Children.Add(_picker);
        Body.Children.Add(Buttons(Btn(Loc.T("dlg.cancel"), false, Close), Btn(Loc.T("dlg.save"), true, () => { Ok = true; Close(); })));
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
        var find = Btn(Loc.T("home.find"), false, Find);
        find.MinWidth = 70; DockPanel.SetDock(find, Dock.Right);
        row.Children.Add(find); row.Children.Add(_name);
        Body.Children.Add(row);

        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,12,*") };
        var c1 = new StackPanel(); c1.Children.Add(Label(Loc.T("home.lat"))); _lat = Input(lat.ToString("0.0000", Inv)); c1.Children.Add(_lat);
        var c2 = new StackPanel(); c2.Children.Add(Label(Loc.T("home.lon"))); _lon = Input(lon.ToString("0.0000", Inv)); c2.Children.Add(_lon);
        Grid.SetColumn(c2, 2);
        grid.Children.Add(c1); grid.Children.Add(c2);
        Body.Children.Add(grid);

        var useView = Btn(Loc.T("home.useView"), false, () =>
        {
            _lat.Text = viewLat.ToString("0.0000", Inv); _lon.Text = viewLon.ToString("0.0000", Inv);
        });
        useView.Margin = new Thickness(0, 0, 0, 10); useView.HorizontalAlignment = HorizontalAlignment.Left;
        Body.Children.Add(useView);

        _msg = new TextBlock { Foreground = new SolidColorBrush(Color.FromRgb(0xFC, 0xA5, 0xA5)), FontSize = 12, TextWrapping = TextWrapping.Wrap };
        Body.Children.Add(_msg);
        Body.Children.Add(Buttons(Btn(Loc.T("dlg.cancel"), false, Close), Btn(Loc.T("dlg.save"), true, Save)));
    }

    void Find()
    {
        var p = Places.Search(_name.Text ?? "", 1).FirstOrDefault();
        if (p == null) { _msg.Text = Loc.T("home.notFound"); return; }
        _name.Text = p.DisplayName;
        _lat.Text = p.Lat.ToString("0.0000", Inv); _lon.Text = p.Lon.ToString("0.0000", Inv);
        _msg.Text = "";
    }

    static bool TryNum(string? s, out double v) =>
        double.TryParse((s ?? "").Trim().Replace(',', '.'), NumberStyles.Float, Inv, out v);

    void Save()
    {
        if (!TryNum(_lat.Text, out double la) || la < -90 || la > 90) { _msg.Text = Loc.T("home.badLat"); return; }
        if (!TryNum(_lon.Text, out double lo) || lo < -180 || lo > 180) { _msg.Text = Loc.T("home.badLon"); return; }
        PlaceName = string.IsNullOrWhiteSpace(_name.Text) ? Loc.T("home.default") : _name.Text!.Trim();
        Lat = la; Lon = lo;
        Ok = true;
        Close();
    }
}

/// <summary>
/// Pokročilé nastavenia (rovnaké ako vo WPF verzii): zdroje dát oblačnosti (API), interval,
/// rozlíšenie, doplnenie z NASA GIBS, expozícia a cesty k súborom aplikácie.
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
    static readonly IBrush ErrorBrush = new SolidColorBrush(Color.FromRgb(0xFC, 0xA5, 0xA5));

    public AdvancedSettingsDialog(AppSettings s, Action downloadNow) : base(Loc.T("adv.title"))
    {
        _s = s; _downloadNow = downloadNow;
        Width = 580;
        Body.Margin = new Thickness(0);
        var inner = new StackPanel { Margin = new Thickness(22, 20, 22, 8) };
        Body.Children.Add(new ScrollViewer { Content = inner, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = 620 });

        inner.Children.Add(Header(Loc.T("adv.cloudsHeader")));
        _online = Check(Loc.T("adv.online"), Loc.T("adv.onlineTip"));
        inner.Children.Add(_online);
        _onlinePart = new StackPanel { Margin = new Thickness(0, 4, 0, 0) };
        inner.Children.Add(_onlinePart);

        _onlinePart.Children.Add(Label(Loc.T("adv.source")));
        _source = Input(""); _source.Margin = new Thickness(0, 0, 0, 4);
        _onlinePart.Children.Add(_source);
        _onlinePart.Children.Add(Hint(Loc.T("adv.sourceHint")));

        _onlinePart.Children.Add(Label(Loc.T("adv.resolution")));
        var seg = new UniformGrid { Columns = 3 };
        _r2048 = Seg("2048"); _r4096 = Seg("4096"); _r8192 = Seg("8192");
        seg.Children.Add(_r2048); seg.Children.Add(_r4096); seg.Children.Add(_r8192);
        _onlinePart.Children.Add(new Border { Background = Res("Input"), CornerRadius = new CornerRadius(8), Padding = new Thickness(3), Margin = new Thickness(0, 0, 0, 14), Child = seg });

        _onlinePart.Children.Add(Label(Loc.T("adv.refresh")));
        (_refresh, _refreshLabel) = SliderRow(_onlinePart, 1, 24, 1, v => $"{v:0} h");
        _onlinePart.Children.Add(Hint(Loc.T("adv.refreshHint")));

        _gibs = Check(Loc.T("adv.gibs"), null);
        _onlinePart.Children.Add(_gibs);
        _onlinePart.Children.Add(Label(Loc.T("adv.gibsUrl")));
        _gibsUrl = Input(""); _gibsUrl.Margin = new Thickness(0, 0, 0, 4); _gibsUrl.FontSize = 11; _gibsUrl.TextWrapping = TextWrapping.Wrap;
        _onlinePart.Children.Add(_gibsUrl);
        _onlinePart.Children.Add(Hint(Loc.T("adv.gibsHint")));

        var dl = Btn(Loc.T("adv.downloadNow"), false, DownloadNow);
        dl.HorizontalAlignment = HorizontalAlignment.Left; dl.Margin = new Thickness(0, 0, 0, 18);
        _onlinePart.Children.Add(dl);

        inner.Children.Add(Header(Loc.T("adv.imageHeader")));
        inner.Children.Add(Label(Loc.T("adv.exposure")));
        (_exposure, _exposureLabel) = SliderRow(inner, 50, 200, 5, v => $"{v:0} %");

        inner.Children.Add(Header(Loc.T("adv.filesHeader")));
        inner.Children.Add(PathRow(Loc.T("adv.cache"), Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EarthView", "clouds")));
        inner.Children.Add(PathRow(Loc.T("adv.settingsFile"), AppSettings.Dir));
        inner.Children.Add(PathRow(Loc.T("adv.log"), EarthView.Services.Log.FilePath));

        _msg = new TextBlock { Foreground = ErrorBrush, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(22, 0, 22, 0) };
        Body.Children.Add(_msg);

        var footer = new DockPanel { Margin = new Thickness(22, 10, 22, 20), LastChildFill = false };
        var def = Btn(Loc.T("adv.defaults"), false, () => Fill(true));
        def.Margin = new Thickness(0);
        DockPanel.SetDock(def, Dock.Left);
        footer.Children.Add(def);
        var right = Buttons(Btn(Loc.T("dlg.cancel"), false, Close), Btn(Loc.T("dlg.save"), true, Save));
        right.Margin = new Thickness(0);
        DockPanel.SetDock(right, Dock.Right);
        footer.Children.Add(right);
        Body.Children.Add(footer);

        _online.IsCheckedChanged += (_, _) => UpdateEnabled();
        _gibs.IsCheckedChanged += (_, _) => UpdateEnabled();
        Fill(false);
    }

    TextBlock Header(string t)
    {
        var tb = new TextBlock { Text = t, Margin = new Thickness(0, 6, 0, 10) };
        tb.Classes.Add("section");
        return tb;
    }

    TextBlock Hint(string t) => new() { Text = t, FontSize = 11, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 14), Foreground = Res("Muted") };

    CheckBox Check(string t, string? tip)
    {
        var c = new CheckBox { Content = new TextBlock { Text = t, TextWrapping = TextWrapping.Wrap }, Margin = new Thickness(0, 0, 0, 10) };
        if (tip != null) ToolTip.SetTip(c, tip);
        return c;
    }

    static RadioButton Seg(string t)
    {
        var r = new RadioButton { Content = t, GroupName = "advres", Tag = t };
        r.Classes.Add("segment");
        return r;
    }

    (Slider, TextBlock) SliderRow(Panel parent, double min, double max, double step, Func<double, string> fmt)
    {
        var lbl = new TextBlock { Width = 48, TextAlignment = TextAlignment.Right, FontSize = 11, VerticalAlignment = VerticalAlignment.Center, Foreground = Res("Muted") };
        lbl.Classes.Add("pct");
        var sl = new Slider { Minimum = min, Maximum = max, SmallChange = step, LargeChange = step, TickFrequency = step, IsSnapToTickEnabled = true };
        sl.ValueChanged += (_, e) => lbl.Text = fmt(e.NewValue);
        var row = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
        DockPanel.SetDock(lbl, Dock.Right);
        row.Children.Add(lbl); row.Children.Add(sl);
        parent.Children.Add(row);
        return (sl, lbl);
    }

    Control PathRow(string title, string path)
    {
        var row = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
        var open = Btn(Loc.T("adv.open"), false, () => OpenPath(path));
        open.MinWidth = 80; open.Margin = new Thickness(10, 0, 0, 0); open.VerticalAlignment = VerticalAlignment.Center;
        DockPanel.SetDock(open, Dock.Right);
        row.Children.Add(open);
        var txt = new StackPanel();
        txt.Children.Add(new TextBlock { Text = title, FontSize = 12, Foreground = Res("TextSoft") });
        var sel = new SelectableTextBlock { Text = path, FontSize = 11, Foreground = Res("Muted"), TextWrapping = TextWrapping.Wrap };
        sel.Classes.Add("mono");
        txt.Children.Add(sel);
        row.Children.Add(txt);
        return row;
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
        _msg.Foreground = ErrorBrush;
        if (_online.IsChecked != true) { _msg.Text = ""; return true; }
        if (!CloudOptions.IsValidUrl(_source.Text)) { _msg.Text = Loc.T("adv.badUrl", Loc.T("adv.source")); _source.Focus(); return false; }
        if (_gibs.IsChecked == true && !CloudOptions.IsValidUrl(_gibsUrl.Text)) { _msg.Text = Loc.T("adv.badUrl", Loc.T("adv.gibsUrl")); _gibsUrl.Focus(); return false; }
        _msg.Text = "";
        return true;
    }

    void WriteTo(AppSettings s)
    {
        s.CloudsOnline = _online.IsChecked == true;
        if (CloudOptions.IsValidUrl(_source.Text)) s.CloudSourceUrl = _source.Text!.Trim();
        s.CloudResolution = _r8192.IsChecked == true ? 8192 : _r4096.IsChecked == true ? 4096 : 2048;
        s.CloudRefreshHours = _refresh.Value;
        s.UseGibs = _gibs.IsChecked == true;
        if (CloudOptions.IsValidUrl(_gibsUrl.Text)) s.GibsUrl = _gibsUrl.Text!.Trim();
        s.Exposure = _exposure.Value / 100.0;
    }

    void Save()
    {
        if (!Validate()) return;
        WriteTo(_s);
        Ok = true;
        Close();
    }

    void DownloadNow()
    {
        if (!Validate()) return;
        WriteTo(_s);
        _downloadNow();
        _msg.Foreground = Res("Live");
        _msg.Text = Loc.T("adv.downloadStarted");
    }

    void OpenPath(string path)
    {
        try
        {
            string target = File.Exists(path) ? path : Path.HasExtension(path) ? Path.GetDirectoryName(path)! : path;
            if (!File.Exists(target)) Directory.CreateDirectory(target);
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(target) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            EarthView.Services.Log.Write("Open path: " + ex.Message);
            _msg.Foreground = ErrorBrush;
            _msg.Text = Loc.T("adv.cantOpen", path);
        }
    }
}
