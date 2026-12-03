using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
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
        Body.Children.Add(Buttons(Btn("Zrušiť", false, (_, _) => DialogResult = false), Btn("Uložiť", true, (_, _) => DialogResult = true)));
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

    public HomeDialog(string name, double lat, double lon, double viewLat, double viewLon) : base("Moja poloha")
    {
        Body.Children.Add(Label("Názov (mesto) – stlač „Nájsť“ pre doplnenie súradníc"));
        var row = new DockPanel { Margin = new Thickness(0, 0, 0, 14) };
        _name = Input(name); _name.Margin = new Thickness(0);
        var find = Btn("Nájsť", false, (_, _) => Find());
        find.MinWidth = 70; DockPanel.SetDock(find, Dock.Right);
        row.Children.Add(find); row.Children.Add(_name);
        Body.Children.Add(row);

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        var c1 = new StackPanel(); c1.Children.Add(Label("Zemepisná šírka (° , + sever)")); _lat = Input(lat.ToString("0.0000", Inv)); c1.Children.Add(_lat);
        var c2 = new StackPanel(); c2.Children.Add(Label("Zemepisná dĺžka (° , + východ)")); _lon = Input(lon.ToString("0.0000", Inv)); c2.Children.Add(_lon);
        Grid.SetColumn(c2, 2);
        grid.Children.Add(c1); grid.Children.Add(c2);
        Body.Children.Add(grid);

        var useView = Btn("Použiť stred aktuálneho pohľadu", false, (_, _) =>
        {
            _lat.Text = viewLat.ToString("0.0000", Inv); _lon.Text = viewLon.ToString("0.0000", Inv);
        });
        useView.Margin = new Thickness(0, 0, 0, 10); useView.HorizontalAlignment = HorizontalAlignment.Left;
        Body.Children.Add(useView);

        _msg = new TextBlock { Foreground = new SolidColorBrush(Color.FromRgb(0xFC, 0xA5, 0xA5)), FontSize = 12, TextWrapping = TextWrapping.Wrap };
        Body.Children.Add(_msg);
        Body.Children.Add(Buttons(Btn("Zrušiť", false, (_, _) => DialogResult = false), Btn("Uložiť", true, (_, _) => Save())));
    }

    void Find()
    {
        var p = Places.Search(_name.Text, 1).FirstOrDefault();
        if (p == null) { _msg.Text = "Mesto sa v offline zozname nenašlo – zadaj súradnice ručne."; return; }
        _name.Text = p.Name;
        _lat.Text = p.Lat.ToString("0.0000", Inv); _lon.Text = p.Lon.ToString("0.0000", Inv);
        _msg.Text = "";
    }

    static bool TryNum(string s, out double v) =>
        double.TryParse(s.Trim().Replace(',', '.'), NumberStyles.Float, Inv, out v);

    void Save()
    {
        if (!TryNum(_lat.Text, out double la) || la < -90 || la > 90) { _msg.Text = "Šírka musí byť číslo od −90 do 90."; return; }
        if (!TryNum(_lon.Text, out double lo) || lo < -180 || lo > 180) { _msg.Text = "Dĺžka musí byť číslo od −180 do 180."; return; }
        PlaceName = string.IsNullOrWhiteSpace(_name.Text) ? "Moja poloha" : _name.Text.Trim();
        Lat = la; Lon = lo;
        DialogResult = true;
    }
}
