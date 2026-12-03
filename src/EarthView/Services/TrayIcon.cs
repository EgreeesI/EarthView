using System;
using System.Windows;
using WinForms = System.Windows.Forms;
using EarthView.Core;

namespace EarthView.Services;

/// <summary>Ikona v oblasti oznámení – ovládanie hlavne v režime živej tapety.</summary>
public sealed class TrayIcon : IDisposable
{
    readonly MainWindow _win;
    readonly WinForms.NotifyIcon _icon;
    readonly WinForms.ToolStripMenuItem _miWallpaper, _miClouds, _miOpen;
    bool _balloonShown;

    public TrayIcon(MainWindow win)
    {
        _win = win;
        var menu = new WinForms.ContextMenuStrip();
        _miOpen = new WinForms.ToolStripMenuItem(Loc.T("tray.open"), null, (_, _) => Open());
        _miOpen.Font = new System.Drawing.Font(_miOpen.Font, System.Drawing.FontStyle.Bold);
        _miWallpaper = new WinForms.ToolStripMenuItem(Loc.T("tray.wallpaper"), null, (_, _) => ToggleWallpaper()) { CheckOnClick = false };
        _miClouds = new WinForms.ToolStripMenuItem(Loc.T("tray.clouds"), null, (_, _) => _win.Dispatcher.Invoke(() => { _win.SetClouds(!_win.CloudsOn); Update(); }));
        menu.Items.Add(_miOpen);
        menu.Items.Add(new WinForms.ToolStripSeparator());
        menu.Items.Add(_miWallpaper);
        menu.Items.Add(_miClouds);
        menu.Items.Add(new WinForms.ToolStripSeparator());
        menu.Items.Add(new WinForms.ToolStripMenuItem(Loc.T("tray.exit"), null, (_, _) => _win.Dispatcher.Invoke(_win.ExitApp)));
        menu.Opening += (_, _) => Update();

        _icon = new WinForms.NotifyIcon
        {
            Text = Loc.T("tray.tooltip"),
            ContextMenuStrip = menu,
            Visible = true,
            Icon = LoadIcon()
        };
        _icon.DoubleClick += (_, _) => Open();
        Update();
    }

    static System.Drawing.Icon LoadIcon()
    {
        try
        {
            var info = Application.GetResourceStream(new Uri("pack://application:,,,/Assets/earthview.ico"));
            if (info != null) return new System.Drawing.Icon(info.Stream, 32, 32);
        }
        catch { }
        return System.Drawing.SystemIcons.Application;
    }

    void Open() => _win.Dispatcher.Invoke(() =>
    {
        if (_win.IsWallpaper) _win.ExitWallpaper();
        if (_win.WindowState == WindowState.Minimized) _win.WindowState = WindowState.Normal;
        _win.Show(); _win.Activate();
    });

    void ToggleWallpaper() => _win.Dispatcher.Invoke(() =>
    {
        if (_win.IsWallpaper) _win.ExitWallpaper(); else _win.EnterWallpaper();
        Update();
    });

    public void Update()
    {
        _miWallpaper.Checked = _win.IsWallpaper;
        _miClouds.Checked = _win.CloudsOn;
        _miOpen.Text = _win.IsWallpaper ? Loc.T("tray.openExit") : Loc.T("tray.open");
    }

    public void ShowBalloonOnce(string title, string text)
    {
        if (_balloonShown) return;
        _balloonShown = true;
        _icon.ShowBalloonTip(5000, title, text, WinForms.ToolTipIcon.Info);
    }

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
    }
}
