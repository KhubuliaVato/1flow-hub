using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace OneFlowHub.Controls;

/// <summary>
/// Kinetic text: every word rises out of an invisible mask, one after another.
/// Replays whenever the text changes or the control becomes visible again.
/// </summary>
public sealed class RevealText : UserControl
{
    private readonly WrapPanel _panel = new() { Orientation = Orientation.Horizontal };

    public static readonly DependencyProperty TextProperty =
        DependencyProperty.Register(nameof(Text), typeof(string), typeof(RevealText),
            new PropertyMetadata("", (d, _) => ((RevealText)d).Rebuild()));

    /// <summary>Delay before the first word starts, in milliseconds.</summary>
    public static readonly DependencyProperty DelayProperty =
        DependencyProperty.Register(nameof(Delay), typeof(double), typeof(RevealText), new PropertyMetadata(0.0));

    public static readonly DependencyProperty LineSpacingProperty =
        DependencyProperty.Register(nameof(LineSpacing), typeof(double), typeof(RevealText), new PropertyMetadata(0.0));

    public string Text { get => (string)GetValue(TextProperty); set => SetValue(TextProperty, value); }
    public double Delay { get => (double)GetValue(DelayProperty); set => SetValue(DelayProperty, value); }
    /// <summary>Fixed line height in pixels (0 = automatic).</summary>
    public double LineSpacing { get => (double)GetValue(LineSpacingProperty); set => SetValue(LineSpacingProperty, value); }

    public RevealText()
    {
        Content = _panel;
        Focusable = false;
        Loaded += (_, _) => Rebuild();
        IsVisibleChanged += (_, e) => { if (e.NewValue is true) Rebuild(); };
    }

    private void Rebuild()
    {
        _panel.Children.Clear();
        var text = Text;
        if (string.IsNullOrWhiteSpace(text)) return;

        double size = FontSize;
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        int i = 0;
        foreach (var word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var tb = new TextBlock
            {
                Text = word,
                FontFamily = FontFamily,
                FontSize = size,
                FontWeight = FontWeight,
                Foreground = Foreground,
                RenderTransform = new TranslateTransform(0, size * 1.15),
                Opacity = 0,
            };
            if (LineSpacing > 0) { tb.LineStackingStrategy = LineStackingStrategy.BlockLineHeight; tb.LineHeight = LineSpacing; }
            TextOptions.SetTextFormattingMode(tb, TextFormattingMode.Ideal);

            // the mask: its bottom padding keeps Georgian descenders from being cut
            var host = new Border
            {
                ClipToBounds = true,
                Child = tb,
                Padding = new Thickness(0, 0, 0, size * 0.22),
                Margin = new Thickness(0, 0, size * 0.27, 0),
            };
            _panel.Children.Add(host);

            var begin = TimeSpan.FromMilliseconds(Delay + i * 75);
            ((TranslateTransform)tb.RenderTransform).BeginAnimation(TranslateTransform.YProperty,
                new DoubleAnimation(size * 1.15, 0, TimeSpan.FromMilliseconds(950)) { BeginTime = begin, EasingFunction = ease });
            tb.BeginAnimation(OpacityProperty,
                new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(520)) { BeginTime = begin, EasingFunction = ease });
            i++;
        }
    }
}
