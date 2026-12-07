using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;
using OneFlowHub.Core;
using OneFlowHub.ViewModels;

namespace OneFlowHub.Views;

/// <summary>
/// The showcase: rotates through the apps, re-tints its light, reacts to the mouse (parallax) and replays its entrance on every change.
/// </summary>
public partial class HomeView : UserControl
{
    private const int StageSeconds = 8;

    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(StageSeconds) };
    private readonly List<ScaleTransform> _fills = new();
    private MainVM? _vm;
    private AppVM? _watched;
    private bool _swapping;
    private bool _hooked;
    private double _tx, _ty, _cx, _cy;      // parallax target / current (-0.5 … 0.5)

    public HomeView()
    {
        InitializeComponent();
        _timer.Tick += (_, _) => OnTick();
        Loaded += (_, _) => Attach();
        Unloaded += (_, _) => Detach();
        IsVisibleChanged += (_, e) =>
        {
            if (e.NewValue is true) { if (_vm?.Hero != null && !_swapping) PlayIn(); RestartStage(); _timer.Start(); } else _timer.Stop();
        };
    }

    // ───────────────────────── wiring ─────────────────────────
    private void Attach()
    {
        if (_hooked) return;
        _hooked = true;
        _vm = DataContext as MainVM;
        if (_vm == null) return;

        _vm.PropertyChanged += OnVmChanged;
        _vm.HeroPool.CollectionChanged += (_, _) => { BuildSegments(); RestartStage(); };
        WatchHero();
        BuildSegments();
        if (_vm.Hero != null) { SetLight(_vm.Hero.AccentColor); PlayIn(); }
        BuildVitrine();
        RestartStage();
        _timer.Start();

        HeroRoot.MouseMove += (_, e) =>
        {
            var p = e.GetPosition(HeroRoot);
            _tx = Math.Clamp(p.X / Math.Max(1, HeroRoot.ActualWidth) - 0.5, -0.5, 0.5);
            _ty = Math.Clamp(p.Y / Math.Max(1, HeroRoot.ActualHeight) - 0.5, -0.5, 0.5);
        };
        HeroRoot.MouseLeave += (_, _) => { _tx = 0; _ty = 0; };
        CompositionTarget.Rendering += OnFrame;
    }

    private void Detach()
    {
        CompositionTarget.Rendering -= OnFrame;
        _timer.Stop();
        if (_vm != null) _vm.PropertyChanged -= OnVmChanged;
        if (_watched != null) _watched.PropertyChanged -= OnHeroPropChanged;
        _hooked = false;
    }

    private void OnVmChanged(object? s, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(MainVM.Hero)) return;
        WatchHero();
        if (_vm?.Hero == null) return;
        AnimateAmbient(_vm.Hero.AccentColor);
        BuildVitrine();
        BuildSegments();
        if (!_swapping) PlayIn();
        RestartStage();
    }

    private void WatchHero()
    {
        if (_watched != null) _watched.PropertyChanged -= OnHeroPropChanged;
        _watched = _vm?.Hero;
        if (_watched != null) _watched.PropertyChanged += OnHeroPropChanged;
    }

    // the icon finishes loading after the first paint: re-tint when its colour becomes known
    private void OnHeroPropChanged(object? s, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AppVM.AccentColor) && _watched != null) { AnimateAmbient(_watched.AccentColor); BuildVitrine(); }
        else if (e.PropertyName is "Latest" or "Releases" or "LatestSummary") BuildVitrine();
    }

    private void SetLight(Color c)
    {
        AmbStop.BeginAnimation(GradientStop.ColorProperty, null); AmbStop.Color = c;
        IconGlow.BeginAnimation(DropShadowEffect.ColorProperty, null); IconGlow.Color = c;
    }

    /// <summary>The showcase light slides to the new app's colour.</summary>
    private void AnimateAmbient(Color to)
    {
        var ease = new CubicEase { EasingMode = EasingMode.EaseInOut };
        AmbStop.BeginAnimation(GradientStop.ColorProperty, new ColorAnimation(to, TimeSpan.FromMilliseconds(950)) { EasingFunction = ease });
        IconGlow.BeginAnimation(DropShadowEffect.ColorProperty, new ColorAnimation(to, TimeSpan.FromMilliseconds(950)) { EasingFunction = ease });
    }

    // ───────────────────────── rotation ─────────────────────────
    private void OnTick()
    {
        if (_vm == null || !IsVisible || _vm.HasDetails || _vm.HeroPool.Count < 2 || _swapping) { RestartStage(); return; }
        int i = _vm.HeroPool.IndexOf(_vm.Hero!);
        SwapTo(_vm.HeroPool[(i + 1) % _vm.HeroPool.Count]);
    }

    private void SwapTo(AppVM next)
    {
        if (_vm == null || ReferenceEquals(next, _vm.Hero) || _swapping) return;
        _swapping = true;

        // the current act leaves…
        var parts = new FrameworkElement[] { HeroEyebrow, HeroPrefix, HeroSummary, HeroButtons };
        foreach (var el in parts)
        {
            el.BeginAnimation(OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(190)));
            ((TranslateTransform)el.RenderTransform).BeginAnimation(TranslateTransform.YProperty,
                new DoubleAnimation(-12, TimeSpan.FromMilliseconds(220)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn } });
        }
        var outIcon = new DoubleAnimation(0, TimeSpan.FromMilliseconds(220));
        outIcon.Completed += (_, _) =>
        {
            // …and the next one arrives
            _vm.SetHero(next);
            _swapping = false;
            PlayIn();
            RestartStage();
        };
        HeroIcon.BeginAnimation(OpacityProperty, outIcon);
        IconScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.94, TimeSpan.FromMilliseconds(220)));
        IconScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.94, TimeSpan.FromMilliseconds(220)));
    }

    // ───────────────────────── entrance ─────────────────────────
    private void PlayIn()
    {
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        var parts = new FrameworkElement[] { HeroEyebrow, HeroPrefix, HeroSummary, HeroButtons };
        for (int i = 0; i < parts.Length; i++)
        {
            var el = parts[i];
            var begin = TimeSpan.FromMilliseconds(i == 0 ? 0 : i == 1 ? 60 : 420 + (i - 2) * 110);
            el.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(620)) { BeginTime = begin, EasingFunction = ease });
            ((TranslateTransform)el.RenderTransform).BeginAnimation(TranslateTransform.YProperty,
                new DoubleAnimation(20, 0, TimeSpan.FromMilliseconds(900)) { BeginTime = begin, EasingFunction = ease });
        }

        // the icon swings in with a little overshoot
        var spring = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.55 };
        HeroIcon.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(700)) { BeginTime = TimeSpan.FromMilliseconds(80), EasingFunction = ease });
        IconScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.78, 1, TimeSpan.FromMilliseconds(1100)) { BeginTime = TimeSpan.FromMilliseconds(80), EasingFunction = spring });
        IconScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.78, 1, TimeSpan.FromMilliseconds(1100)) { BeginTime = TimeSpan.FromMilliseconds(80), EasingFunction = spring });
        IconRot.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(-7, 0, TimeSpan.FromMilliseconds(1200)) { BeginTime = TimeSpan.FromMilliseconds(80), EasingFunction = ease });
    }

    // ───────────────────────── timeline ─────────────────────────
    private void BuildSegments()
    {
        Segments.Children.Clear();
        _fills.Clear();
        if (_vm == null) return;
        var pool = _vm.HeroPool.ToList();
        for (int i = 0; i < pool.Count; i++)
        {
            var app = pool[i];
            var fill = new ScaleTransform(0, 1);
            _fills.Add(fill);
            var g = new Grid { Width = 58, Height = 28, Cursor = Cursors.Hand, Background = Brushes.Transparent, Margin = new Thickness(0, 0, 8, 0), ToolTip = app.Name };
            g.Children.Add(new Rectangle { Height = 2, Fill = new SolidColorBrush(Color.FromArgb(0x38, 255, 255, 255)), VerticalAlignment = VerticalAlignment.Center });
            g.Children.Add(new Rectangle
            {
                Height = 2, Fill = (Brush)FindResource("Accent"), VerticalAlignment = VerticalAlignment.Center,
                RenderTransformOrigin = new Point(0, 0.5), RenderTransform = fill,
            });
            g.MouseLeftButtonUp += (_, _) => SwapTo(app);
            Segments.Children.Add(g);
        }
        HeroCounter.Visibility = pool.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
        Segments.Visibility = pool.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void RestartStage()
    {
        if (_vm?.Hero == null) return;
        int idx = _vm.HeroPool.IndexOf(_vm.Hero);
        HeroCounter.Text = $"{idx + 1:00} / {_vm.HeroPool.Count:00}";
        for (int i = 0; i < _fills.Count; i++)
        {
            _fills[i].BeginAnimation(ScaleTransform.ScaleXProperty, null);
            if (i < idx) _fills[i].ScaleX = 1;
            else if (i > idx) _fills[i].ScaleX = 0;
            else _fills[i].BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0, 1, TimeSpan.FromSeconds(StageSeconds)));
        }
        _timer.Stop();
        _timer.Start();
    }

    // ───────────────────────── vitrine ─────────────────────────
    private const double CardW = 300, CardGap = 16;
    private Storyboard? _drift;

    /// <summary>Cards for the app on stage: what it does and what recently changed.</summary>
    private void BuildVitrine()
    {
        var app = _vm?.Hero;
        _drift?.Stop(this);
        Lane.Children.Clear();
        if (app == null) return;

        var items = new List<(string Tag, string Text)>();
        foreach (var r in app.Releases.Take(3))
            foreach (var l in Notes.Parse(r.Body).Where(x => x.IsBullet || x.IsText).Take(r == app.Releases.FirstOrDefault() ? 7 : 2))
                items.Add((l.HasTag ? l.Tag! : "v" + r.Version, l.Text));
        if (items.Count == 0)
            foreach (var part in (app.Description ?? "").Split(new[] { '.', ':', ';', '—' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).Where(x => x.Length > 3).Take(6))
                items.Add((app.Name, part));
        if (items.Count == 0) return;

        var c = app.AccentColor;
        var cycle = new List<(string Tag, string Text)>(items);
        while (cycle.Count < 6) cycle.AddRange(items);

        for (int pass = 0; pass < 2; pass++)
            for (int i = 0; i < cycle.Count; i++)
                Lane.Children.Add(MakeCard(cycle[i], i + 1, c));

        double width = cycle.Count * (CardW + CardGap);
        var anim = new DoubleAnimation(0, -width, TimeSpan.FromSeconds(cycle.Count * 6)) { RepeatBehavior = RepeatBehavior.Forever };
        Storyboard.SetTarget(anim, LaneShift);
        Storyboard.SetTargetProperty(anim, new PropertyPath(TranslateTransform.XProperty));
        _drift = new Storyboard();
        _drift.Children.Add(anim);
        _drift.Begin(this, true);

        Lane.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(700)) { BeginTime = TimeSpan.FromMilliseconds(250) });
        Vitrine.MouseEnter -= PauseDrift; Vitrine.MouseLeave -= ResumeDrift;
        Vitrine.MouseEnter += PauseDrift; Vitrine.MouseLeave += ResumeDrift;
    }

    private void PauseDrift(object? s, MouseEventArgs e) => _drift?.Pause(this);
    private void ResumeDrift(object? s, MouseEventArgs e) => _drift?.Resume(this);

    private static FrameworkElement MakeCard((string Tag, string Text) it, int n, Color c)
    {
        Color A(byte a) => Color.FromArgb(a, c.R, c.G, c.B);
        var card = new Grid
        {
            Width = CardW, Height = 140, Margin = new Thickness(0, 0, CardGap, 0), ClipToBounds = true,
            Background = new LinearGradientBrush(new GradientStopCollection
            {
                new(A(0x2E), 0), new(Color.FromRgb(0x13, 0x13, 0x15), 1.0),
            }, new Point(0, 0), new Point(1, 1)),
        };
        // a big ghost numeral gives each card its own "art"
        card.Children.Add(new TextBlock
        {
            Text = n.ToString("00"), FontSize = 140, FontWeight = FontWeights.Thin, Foreground = new SolidColorBrush(A(0x14)),
            HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 8, -24),
            IsHitTestVisible = false,
        });
        card.Children.Add(new Rectangle { Width = 3, HorizontalAlignment = HorizontalAlignment.Left, Fill = new SolidColorBrush(A(0xFF)) });
        var col = new StackPanel { Margin = new Thickness(22, 18, 22, 16) };
        col.Children.Add(new TextBlock { Text = it.Tag, FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = new SolidColorBrush(Color.FromRgb((byte)Math.Min(255, c.R + 40), (byte)Math.Min(255, c.G + 40), (byte)Math.Min(255, c.B + 40))) });
        col.Children.Add(new TextBlock
        {
            Text = it.Text, FontSize = 14.5, FontWeight = FontWeights.Normal, Foreground = new SolidColorBrush(Color.FromRgb(0xEA, 0xE8, 0xE3)),
            TextWrapping = TextWrapping.Wrap, TextTrimming = TextTrimming.CharacterEllipsis, MaxHeight = 78, LineHeight = 24, Margin = new Thickness(0, 10, 0, 0),
        });
        card.Children.Add(col);
        return card;
    }

    // ───────────────────────── parallax ─────────────────────────
    private void OnFrame(object? sender, EventArgs e)
    {
        if (!IsVisible) return;
        _cx += (_tx - _cx) * 0.075;
        _cy += (_ty - _cy) * 0.075;
        IconShift.X = -_cx * 56; IconShift.Y = -_cy * 36;
        AmbientShift.X = -_cx * 34; AmbientShift.Y = -_cy * 22;
        TextShift.X = _cx * 14; TextShift.Y = _cy * 8;
    }
}
