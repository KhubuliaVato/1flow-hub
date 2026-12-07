using System.ComponentModel;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using OneFlowHub.Core;
using OneFlowHub.ViewModels;

namespace OneFlowHub;

public partial class MainWindow : Window
{
    private readonly MainVM _vm;
    private readonly FrameworkElement[] _pages;
    private int _shownPage = 0;

    public MainWindow(MainVM vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;
        _pages = new FrameworkElement[] { HomePage, LibraryPage, UpdatesPage, SettingsPage };
        foreach (var p in _pages)
        {
            p.RenderTransform = new TranslateTransform();
            p.RenderTransformOrigin = new Point(0.5, 0.5);
        }

        SourceInitialized += (_, _) => Dwm.Apply(this);
        if (App.SkipIntro) { Splash.Visibility = Visibility.Collapsed; }
        else
        {
            PagesHost.Visibility = Visibility.Hidden;          // pages enter only after the logo has drawn itself
            Loaded += (_, _) => PlayIntro();
        }
        StateChanged += (_, _) => Root.Margin = WindowState == WindowState.Maximized ? new Thickness(7) : new Thickness(0);
        Closing += OnWindowClosing;
        vm.PropertyChanged += OnVmChanged;
        Loaded += (_, _) => Dispatcher.BeginInvoke(new Action(() => PlaceTabIndicator(animate: false)), System.Windows.Threading.DispatcherPriority.Loaded);
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == System.Windows.Input.Key.K && System.Windows.Input.Keyboard.Modifiers == System.Windows.Input.ModifierKeys.Control)
            {
                SearchInput.Focus();
                SearchInput.SelectAll();
                e.Handled = true;
            }
            if (e.Key == System.Windows.Input.Key.Escape && _vm.HasDetails) _vm.Details = null;
        };
    }

    public bool ReallyExit { get; set; }

    private void OnWindowClosing(object? sender, CancelEventArgs e)
    {
        if (!ReallyExit && _vm.Settings.CloseToTray)
        {
            e.Cancel = true;
            Hide();
        }
    }

    private void OnVmChanged(object? s, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(MainVM.Page): ShowPage(_vm.Page); PlaceTabIndicator(animate: true); break;
            case nameof(MainVM.HasDetails): AnimateAppPage(_vm.HasDetails); break;
            case nameof(MainVM.ToastOn): AnimateToast(_vm.ToastOn); break;
        }
    }

    // ── page switch: the old page fades out while the new one fades in (its items then stagger in by themselves)
    private void ShowPage(int index)
    {
        if (index == _shownPage || index < 0 || index >= _pages.Length) return;
        int oldIndex = _shownPage;
        var old = _pages[oldIndex];
        var page = _pages[index];
        _shownPage = index;

        var fadeOut = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(150)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn } };
        fadeOut.Completed += (_, _) =>
        {
            old.BeginAnimation(OpacityProperty, null);
            old.Opacity = 1;
            if (_shownPage != oldIndex) old.Visibility = Visibility.Collapsed;
        };
        old.BeginAnimation(OpacityProperty, fadeOut);

        page.Visibility = Visibility.Visible;
        page.BeginAnimation(OpacityProperty,
            new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(320)) { BeginTime = TimeSpan.FromMilliseconds(110), EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
    }

    // ── intro: the monogram draws itself, the name rises, then the curtain lifts and the pages enter
    private void PlayIntro()
    {
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        SplashFrame.BeginAnimation(Shape.StrokeDashOffsetProperty, new DoubleAnimation(230, 0, TimeSpan.FromMilliseconds(950)) { EasingFunction = ease });
        SplashOne.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(520)) { BeginTime = TimeSpan.FromMilliseconds(560), EasingFunction = ease });
        SplashOneScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.7, 1, TimeSpan.FromMilliseconds(800)) { BeginTime = TimeSpan.FromMilliseconds(560), EasingFunction = new BackEase { Amplitude = 0.5, EasingMode = EasingMode.EaseOut } });
        SplashOneScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.7, 1, TimeSpan.FromMilliseconds(800)) { BeginTime = TimeSpan.FromMilliseconds(560), EasingFunction = new BackEase { Amplitude = 0.5, EasingMode = EasingMode.EaseOut } });
        SplashName.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(520)) { BeginTime = TimeSpan.FromMilliseconds(820), EasingFunction = ease });
        SplashNameY.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(14, 0, TimeSpan.FromMilliseconds(700)) { BeginTime = TimeSpan.FromMilliseconds(820), EasingFunction = ease });

        var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1750) };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            PagesHost.Visibility = Visibility.Visible;       // triggers every page's own entrance animation
            var lift = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(650)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseInOut } };
            lift.Completed += (_, _) => Splash.Visibility = Visibility.Collapsed;
            Splash.BeginAnimation(OpacityProperty, lift);
        };
        timer.Start();
    }

    // ── gold indicator glides under the active tab
    private void OnTabsSizeChanged(object sender, SizeChangedEventArgs e) => PlaceTabIndicator(animate: false);

    private void PlaceTabIndicator(bool animate)
    {
        var tabs = new FrameworkElement[] { TabHome, TabLibrary, TabUpdates };
        int page = _vm.Page;
        bool show = page >= 0 && page < tabs.Length && tabs[page].ActualWidth > 0;
        double opacity = show ? 1 : 0;
        if (show)
        {
            var t = tabs[page];
            double x = t.TransformToAncestor(TabsGrid).Transform(new Point(0, 0)).X, w = t.ActualWidth;
            Glide(TabIndX, TabInd, x, w, animate);
            Glide(TabGlowX, TabGlow, x, w, animate);
        }
        TabInd.BeginAnimation(OpacityProperty, new DoubleAnimation(opacity, TimeSpan.FromMilliseconds(animate ? 260 : 1)));
        TabGlow.BeginAnimation(OpacityProperty, new DoubleAnimation(opacity, TimeSpan.FromMilliseconds(animate ? 260 : 1)));
    }

    private static void Glide(TranslateTransform tt, FrameworkElement el, double x, double w, bool animate)
    {
        if (!animate)
        {
            tt.BeginAnimation(TranslateTransform.XProperty, null); tt.X = x;
            el.BeginAnimation(WidthProperty, null); el.Width = w;
            return;
        }
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        tt.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(x, TimeSpan.FromMilliseconds(460)) { EasingFunction = ease });
        el.BeginAnimation(WidthProperty, new DoubleAnimation(w, TimeSpan.FromMilliseconds(460)) { EasingFunction = ease });
    }

    // ── an app's own window: crossfades over the current page
    private void AnimateAppPage(bool open)
    {
        if (open)
        {
            AppPageHost.Opacity = 0;
            AppPageHost.Visibility = Visibility.Visible;
            AppPageHost.BeginAnimation(OpacityProperty,
                new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(320)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
        }
        else
        {
            var fade = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(220)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn } };
            fade.Completed += (_, _) => { if (!_vm.HasDetails) AppPageHost.Visibility = Visibility.Collapsed; };
            AppPageHost.BeginAnimation(OpacityProperty, fade);
        }
    }

    private void AnimateToast(bool on)
    {
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        ToastBox.BeginAnimation(OpacityProperty, new DoubleAnimation(on ? 1 : 0, TimeSpan.FromMilliseconds(260)));
        ToastShift.BeginAnimation(TranslateTransform.YProperty,
            new DoubleAnimation(on ? 0 : 16, TimeSpan.FromMilliseconds(340)) { EasingFunction = ease });
    }


    // ── caption buttons
    private void OnMinimize(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void OnMaximize(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    private void OnClose(object sender, RoutedEventArgs e) => Close();
}
