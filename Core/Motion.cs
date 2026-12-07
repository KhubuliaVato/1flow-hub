using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace OneFlowHub.Core;

/// <summary>Small motion toolkit: inertial wheel scrolling and staggered entrance animations.</summary>
public static class Motion
{
    // ───────────────────────── smooth wheel scrolling ─────────────────────────
    private sealed class ScrollState { public double Target; public bool Running; public long Last; }
    private static readonly ConditionalWeakTable<ScrollViewer, ScrollState> States = new();

    /// <summary>Call once at startup: every ScrollViewer in the app gets inertial wheel scrolling.</summary>
    public static void InstallSmoothScroll() =>
        EventManager.RegisterClassHandler(typeof(ScrollViewer), UIElement.PreviewMouseWheelEvent,
            new MouseWheelEventHandler(OnWheel), handledEventsToo: false);

    private static void OnWheel(object sender, MouseWheelEventArgs e)
    {
        if (e.Handled || sender is not ScrollViewer sv) return;
        if (sv.ScrollableHeight <= 0 || sv.VerticalScrollBarVisibility == ScrollBarVisibility.Disabled) return;

        var st = States.GetOrCreateValue(sv);
        if (!st.Running) st.Target = sv.VerticalOffset;
        st.Target = Math.Clamp(st.Target - e.Delta * 1.05, 0, sv.ScrollableHeight);
        e.Handled = true;
        if (st.Running) return;

        st.Running = true;
        st.Last = Stopwatch.GetTimestamp();
        EventHandler? tick = null;
        tick = (_, _) =>
        {
            long now = Stopwatch.GetTimestamp();
            double dt = Math.Min(0.05, (now - st.Last) / (double)Stopwatch.Frequency);
            st.Last = now;
            double cur = sv.VerticalOffset, diff = st.Target - cur;
            if (Math.Abs(diff) < 0.35 || !sv.IsVisible)
            {
                sv.ScrollToVerticalOffset(st.Target);
                CompositionTarget.Rendering -= tick;
                st.Running = false;
                return;
            }
            sv.ScrollToVerticalOffset(cur + diff * (1 - Math.Exp(-dt * 13)));   // exponential ease-out, frame-rate independent
        };
        CompositionTarget.Rendering += tick;
    }

    // ───────────────────────── staggered entrance ─────────────────────────
    public static readonly DependencyProperty EnterProperty =
        DependencyProperty.RegisterAttached("Enter", typeof(bool), typeof(Motion), new PropertyMetadata(false, OnEnterChanged));
    public static void SetEnter(DependencyObject o, bool v) => o.SetValue(EnterProperty, v);
    public static bool GetEnter(DependencyObject o) => (bool)o.GetValue(EnterProperty);

    /// <summary>Extra delay in milliseconds before the entrance starts.</summary>
    public static readonly DependencyProperty EnterDelayProperty =
        DependencyProperty.RegisterAttached("EnterDelay", typeof(double), typeof(Motion), new PropertyMetadata(0.0));
    public static void SetEnterDelay(DependencyObject o, double v) => o.SetValue(EnterDelayProperty, v);
    public static double GetEnterDelay(DependencyObject o) => (double)o.GetValue(EnterDelayProperty);

    private static void OnEnterChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not FrameworkElement el || e.NewValue is not true) return;
        el.Opacity = 0;                                   // hidden until its turn, so nothing flashes
        el.Loaded += (_, _) => { if (el.IsVisible) Play(el); };
        el.IsVisibleChanged += (_, a) => { if (a.NewValue is true) Play(el); };
    }

    private static void Play(FrameworkElement el)
    {
        int index = 0;
        if (el.Parent is ContentPresenter cp && ItemsControl.ItemsControlFromItemContainer(cp) is { } ic)
            index = Math.Max(0, ic.ItemContainerGenerator.IndexFromContainer(cp));

        if (el.RenderTransform is not TranslateTransform tt || tt.IsFrozen)
        {
            tt = new TranslateTransform();
            el.RenderTransform = tt;
        }
        var delay = TimeSpan.FromMilliseconds(index * 70 + GetEnterDelay(el));
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };

        el.Opacity = 0;
        el.BeginAnimation(UIElement.OpacityProperty,
            new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(520)) { BeginTime = delay, EasingFunction = ease });
        tt.BeginAnimation(TranslateTransform.YProperty,
            new DoubleAnimation(28, 0, TimeSpan.FromMilliseconds(700)) { BeginTime = delay, EasingFunction = ease });
    }
}
