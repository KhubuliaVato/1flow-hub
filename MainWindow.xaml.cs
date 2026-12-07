using System.ComponentModel;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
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
        Root.Opacity = 0;
        Loaded += (_, _) => Root.BeginAnimation(OpacityProperty,
            new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(520)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
        StateChanged += (_, _) => Root.Margin = WindowState == WindowState.Maximized ? new Thickness(7) : new Thickness(0);
        Closing += OnWindowClosing;
        vm.PropertyChanged += OnVmChanged;
        PreviewKeyDown += (_, e) =>
        {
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
            case nameof(MainVM.Page): ShowPage(_vm.Page); break;
            case nameof(MainVM.HasDetails): AnimateDrawer(_vm.HasDetails); break;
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

    // ── details drawer: scrim fades, panel slides from the right
    private void AnimateDrawer(bool open)
    {
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        if (open)
        {
            DrawerHost.Opacity = 0;
            DrawerHost.Visibility = Visibility.Visible;
            DrawerHost.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220)));
            DrawerShift.BeginAnimation(TranslateTransform.XProperty,
                new DoubleAnimation(DrawerPanel.Width, 0, TimeSpan.FromMilliseconds(300)) { EasingFunction = ease });
        }
        else
        {
            DrawerShift.BeginAnimation(TranslateTransform.XProperty,
                new DoubleAnimation(0, DrawerPanel.Width, TimeSpan.FromMilliseconds(260))
                { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn } });
            var fade = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(260));
            fade.Completed += (_, _) => { if (!_vm.HasDetails) DrawerHost.Visibility = Visibility.Collapsed; };
            DrawerHost.BeginAnimation(OpacityProperty, fade);
        }
    }

    private void AnimateToast(bool on)
    {
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        ToastBox.BeginAnimation(OpacityProperty, new DoubleAnimation(on ? 1 : 0, TimeSpan.FromMilliseconds(260)));
        ToastShift.BeginAnimation(TranslateTransform.YProperty,
            new DoubleAnimation(on ? 0 : 16, TimeSpan.FromMilliseconds(340)) { EasingFunction = ease });
    }

    private void OnScrimDown(object sender, System.Windows.Input.MouseButtonEventArgs e) => _vm.Details = null;
    private void OnPanelDown(object sender, System.Windows.Input.MouseButtonEventArgs e) => e.Handled = true;

    // ── caption buttons
    private void OnMinimize(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void OnMaximize(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    private void OnClose(object sender, RoutedEventArgs e) => Close();
}
