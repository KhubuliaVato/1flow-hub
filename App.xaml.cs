using System.Threading;
using System.Windows;
using System.Windows.Threading;
using OneFlowHub.Core;
using OneFlowHub.ViewModels;

namespace OneFlowHub;

public partial class App : Application
{
    /// <summary>true for snapshot runs and tray starts: no intro animation.</summary>
    public static bool SkipIntro { get; private set; }

    private Mutex? _single;
    private EventWaitHandle? _showSignal;
    private Tray? _tray;
    private MainWindow? _window;
    private MainVM? _vm;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        Paths.EnsureAll();
        Motion.InstallSmoothScroll();

        // one instance only — a second launch just brings the first one forward
        _single = new Mutex(true, "1FlowHub.SingleInstance", out bool first);
        _showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, "1FlowHub.Show");
        bool snapshotRun = e.Args.Any(a => a.StartsWith("--snapshot="));
        if (!first && !snapshotRun)
        {
            _showSignal.Set();
            Shutdown();
            return;
        }

        DispatcherUnhandledException += (_, args) => { Log.Error(args.Exception); args.Handled = true; };
        TaskScheduler.UnobservedTaskException += (_, args) => { Log.Error(args.Exception); args.SetObserved(); };

        var settings = AppSettings.Load();
        // dev switch: --catalog=<local file or url> (not saved)
        var catArg = e.Args.FirstOrDefault(a => a.StartsWith("--catalog="));
        if (catArg != null) settings.CatalogUrl = catArg[10..];
        SkipIntro = e.Args.Any(a => a.StartsWith("--snapshot=") || a == "--tray") && !e.Args.Contains("--intro");
        _vm = new MainVM(settings);
        _window = new MainWindow(_vm);

        _tray = new Tray(ShowWindow, () => _ = _vm.CheckHubAsync(force: true), ExitApp);

        var th = new Thread(() =>
        {
            while (_showSignal.WaitOne()) Dispatcher.Invoke(ShowWindow);
        }) { IsBackground = true };
        th.Start();

        string? snapshot = e.Args.FirstOrDefault(a => a.StartsWith("--snapshot="))?[11..];
        if (snapshot != null)
        {
            _window.WindowStartupLocation = WindowStartupLocation.Manual;
            _window.Left = -6000; _window.Top = 0;
            _window.ShowInTaskbar = false;
        }

        bool startHidden = e.Args.Contains("--tray") && settings.CloseToTray;
        if (!startHidden || snapshot != null) _window.Show();

        // ფანჯარაზე დაბრუნებისას ვამოწმებთ, თუ ბოლო შემოწმებიდან 15 წუთი გავიდა
        _window.Activated += async (_, _) => await _vm.CheckQuietlyAsync(TimeSpan.FromMinutes(15));
        _vm.NewUpdates += text =>
        {
            if (_window.IsVisible && _window.WindowState != WindowState.Minimized) _vm.Toast(text);
            else _tray?.Balloon("1Flow HUB", text);
        };

        await _vm.LoadAsync();
        if (snapshot == null) _vm.StartAutoCheck();

        // developer/test switches: --page=1  --details=<app id>
        foreach (var a in e.Args)
        {
            if (a.StartsWith("--page=") && int.TryParse(a[7..], out var pg)) _vm.Page = pg;
            if (a.StartsWith("--hero=")) _vm.SetHero(_vm.Apps.FirstOrDefault(x => x.Id == a[7..]));
            if (a.StartsWith("--details="))
            {
                var app = _vm.Apps.FirstOrDefault(x => x.Id == a[10..]);
                if (app != null) _vm.OpenDetails(app);
            }
        }

        if (snapshot != null)
        {
            int wait = int.TryParse(e.Args.FirstOrDefault(a => a.StartsWith("--snapdelay="))?[12..], out var w) ? w : 3500;
            await Task.Delay(wait);   // let icons load and entrance animations finish
            if (e.Args.FirstOrDefault(a => a.StartsWith("--hovertile="))?[12..] is { } ht && int.TryParse(ht, out var hi))
            {
                OneFlowHub.Views.HomeView? home = null;
                void Walk(System.Windows.DependencyObject d)
                {
                    for (int i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(d) && home == null; i++)
                    {
                        var ch = System.Windows.Media.VisualTreeHelper.GetChild(d, i);
                        if (ch is OneFlowHub.Views.HomeView hv) home = hv; else Walk(ch);
                    }
                }
                Walk(_window);
                home?.TestIntro(hi);
                await Task.Delay(2600);
            }
            SaveSnapshot(_window, snapshot);
            Shutdown();
        }
    }

    /// <summary>Dev helper: renders the window's visual tree to a PNG without touching the screen.</summary>
    private static void SaveSnapshot(Window w, string path)
    {
        try
        {
            var root = (FrameworkElement)w.Content;
            root.UpdateLayout();
            int pw = (int)root.ActualWidth, ph = (int)root.ActualHeight;
            var bmp = new System.Windows.Media.Imaging.RenderTargetBitmap(pw, ph, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
            var dv = new System.Windows.Media.DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRectangle(new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(0x08, 0x0A, 0x1C)), null, new Rect(0, 0, pw, ph));
                dc.DrawRectangle(new System.Windows.Media.VisualBrush(root), null, new Rect(0, 0, pw, ph));
            }
            bmp.Render(dv);
            var enc = new System.Windows.Media.Imaging.PngBitmapEncoder();
            enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bmp));
            using var fs = System.IO.File.Create(path);
            enc.Save(fs);
        }
        catch (Exception ex) { Log.Error(ex); }
    }

    private void ShowWindow()
    {
        if (_window == null) return;
        if (!_window.IsVisible) _window.Show();
        if (_window.WindowState == WindowState.Minimized) _window.WindowState = WindowState.Normal;
        _window.Activate();
        _window.Topmost = true; _window.Topmost = false;
    }

    private void ExitApp()
    {
        if (_window != null) _window.ReallyExit = true;
        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _tray?.Dispose();
        try { _single?.ReleaseMutex(); } catch { }
        base.OnExit(e);
    }
}
