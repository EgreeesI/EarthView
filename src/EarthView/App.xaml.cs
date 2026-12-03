using System;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Threading;

namespace EarthView;

public partial class App : Application
{
    Mutex? _single;
    EventWaitHandle? _showSignal;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // len jedna inštancia – druhé spustenie len zobrazí existujúce okno
        _single = new Mutex(true, "EarthView_SingleInstance_8F2C", out bool first);
        _showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, "EarthView_Show_8F2C");
        // po zmene jazyka: počkať, kým sa stará inštancia ukončí
        if (!first && e.Args.Any(a => a.Equals("--restart", StringComparison.OrdinalIgnoreCase)))
        {
            try { first = _single.WaitOne(TimeSpan.FromSeconds(15)); }
            catch (AbandonedMutexException) { first = true; }
        }
        if (!first)
        {
            _showSignal.Set();
            Shutdown();
            return;
        }

        DispatcherUnhandledException += (_, ex) =>
        {
            MessageBox.Show(EarthView.Core.Loc.T("err.unexpected", ex.Exception.Message), "EarthView", MessageBoxButton.OK, MessageBoxImage.Error);
            ex.Handled = true;
        };

        var win = new MainWindow { StartAsWallpaper = e.Args.Any(a => a.Equals("--wallpaper", StringComparison.OrdinalIgnoreCase)) };
        MainWindow = win;
        if (e.Args.Any(a => a.Equals("--minimized", StringComparison.OrdinalIgnoreCase))) win.WindowState = WindowState.Minimized;
        win.Show();

        var t = new Thread(() =>
        {
            while (_showSignal.WaitOne())
                win.Dispatcher.BeginInvoke(() =>
                {
                    if (win.IsWallpaper) win.ExitWallpaper();
                    if (win.WindowState == WindowState.Minimized) win.WindowState = WindowState.Normal;
                    win.Show(); win.Activate();
                });
        }) { IsBackground = true, Name = "SingleInstanceListener" };
        t.Start();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        try { _single?.ReleaseMutex(); } catch { }
        base.OnExit(e);
    }
}
