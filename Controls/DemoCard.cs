using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace OneFlowHub.Controls;

/// <summary>
/// A tiny live demo of what the featured app does (recording, downloading, chatting, mixing), drawn and animated in code.
/// It plays while it is visible and costs nothing when the page is hidden.
/// </summary>
public sealed class DemoCard : UserControl
{
    public static readonly DependencyProperty AppIdProperty =
        DependencyProperty.Register(nameof(AppId), typeof(string), typeof(DemoCard), new PropertyMetadata("", (d, _) => ((DemoCard)d).Rebuild()));
    public static readonly DependencyProperty AccentProperty =
        DependencyProperty.Register(nameof(Accent), typeof(Color), typeof(DemoCard), new PropertyMetadata(Colors.Gold, (d, _) => ((DemoCard)d).Rebuild()));

    public string AppId { get => (string)GetValue(AppIdProperty); set => SetValue(AppIdProperty, value); }
    public Color Accent { get => (Color)GetValue(AccentProperty); set => SetValue(AccentProperty, value); }

    private const double W = 292, H = 128;
    private readonly Canvas _c = new() { Width = W, Height = H, ClipToBounds = true };
    private Action<double>? _tick;
    private DateTime _t0 = DateTime.UtcNow;
    private bool _on;

    public DemoCard()
    {
        Width = W; Height = H; IsHitTestVisible = false;
        Content = _c;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);
        Loaded += (_, _) => { _on = true; CompositionTarget.Rendering += OnFrame; };
        Unloaded += (_, _) => { _on = false; CompositionTarget.Rendering -= OnFrame; };
        IsVisibleChanged += (_, _) => _t0 = DateTime.UtcNow;
    }

    private void OnFrame(object? s, EventArgs e)
    {
        if (!_on || !IsVisible || _tick == null) return;
        _tick((DateTime.UtcNow - _t0).TotalSeconds);
    }

    // ───────────────────────── helpers ─────────────────────────
    private Color A(byte a) => Color.FromArgb(a, Accent.R, Accent.G, Accent.B);
    private static SolidColorBrush B(byte r, byte g, byte b, byte a = 255) => new(Color.FromArgb(a, r, g, b));
    private static readonly Brush Soft = B(255, 255, 255, 0x14);

    private TextBlock Txt(string text, double x, double y, double size, Brush fg, FontWeight? w = null)
    {
        var t = new TextBlock { Text = text, FontSize = size, Foreground = fg, FontWeight = w ?? FontWeights.Normal };
        Canvas.SetLeft(t, x); Canvas.SetTop(t, y); _c.Children.Add(t);
        return t;
    }

    private Rectangle Rect(double x, double y, double w, double h, Brush fill)
    {
        var r = new Rectangle { Width = w, Height = h, Fill = fill };
        Canvas.SetLeft(r, x); Canvas.SetTop(r, y); _c.Children.Add(r);
        return r;
    }

    private void Rebuild()
    {
        _c.Children.Clear();
        _tick = null;
        _t0 = DateTime.UtcNow;
        _c.Background = new LinearGradientBrush(new GradientStopCollection { new(A(0x30), 0), new(Color.FromRgb(0x12, 0x12, 0x14), 0.75) }, new Point(0, 0), new Point(0.4, 1));
        Rect(0, 0, W, 3, new SolidColorBrush(A(0xFF)));
        switch (AppId)
        {
            case "super-recorder": Recorder(); break;
            case "flow-downloader": Downloader(); break;
            case "ai-assistant": Assistant(); break;
            case "soundpanel": Mixer(); break;
            default: Generic(); break;
        }
    }

    private static readonly Brush Ink = B(0xEA, 0xE8, 0xE3);
    private static readonly Brush Dim = B(0xA9, 0xA6, 0xA0);

    // ───────────────────────── demos ─────────────────────────
    private void Recorder()
    {
        var dot = new Ellipse { Width = 10, Height = 10, Fill = B(0xFF, 0x4B, 0x4B) };
        Canvas.SetLeft(dot, 20); Canvas.SetTop(dot, 22); _c.Children.Add(dot);
        Txt("REC", 38, 16, 12, Ink, FontWeights.Bold);
        var time = Txt("00:00", W - 66, 16, 12.5, Dim);

        // a stroke that draws itself, then an arrow head – like the app's drawing tools
        var pts = new List<Point>();
        for (int i = 0; i <= 40; i++) { double u = i / 40.0; pts.Add(new Point(26 + u * 190, 82 - Math.Sin(u * Math.PI * 1.6) * 24 + u * -8)); }
        var line = new Polyline { Stroke = B(0xFF, 0x4B, 0x4B), StrokeThickness = 3, StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
        _c.Children.Add(line);
        var box = new Rectangle { Width = 44, Height = 30, Stroke = new SolidColorBrush(A(0xFF)), StrokeThickness = 2.5, Opacity = 0 };
        Canvas.SetLeft(box, 226); Canvas.SetTop(box, 58); _c.Children.Add(box);

        _tick = t =>
        {
            double k = t % 7.0;
            dot.Opacity = 0.45 + 0.55 * (0.5 + 0.5 * Math.Sin(t * 5));
            time.Text = $"00:{(int)(t % 60):00}";
            int n = (int)Math.Clamp((k - 0.4) / 2.4 * pts.Count, 0, pts.Count);
            line.Points = new PointCollection(pts.Take(n));
            box.Opacity = Math.Clamp((k - 3.1) / 0.5, 0, 1) * (k > 6.3 ? Math.Clamp((7 - k) / 0.7, 0, 1) : 1);
            line.Opacity = k > 6.3 ? Math.Clamp((7 - k) / 0.7, 0, 1) : 1;
        };
    }

    private void Downloader()
    {
        Txt("video.mp4", 20, 16, 12.5, Ink, FontWeights.Medium);
        var pct = Txt("0%", W - 52, 16, 12.5, Ink, FontWeights.Medium);
        Rect(20, 52, W - 40, 6, Soft);
        var fill = Rect(20, 52, 0, 6, new SolidColorBrush(A(0xFF)));
        var speed = Txt("", 20, 70, 12, Dim);
        var state = Txt("", W - 120, 70, 12, Dim);
        for (int i = 0; i < 3; i++) Rect(20 + i * 62, 98, 54, 3, Soft);

        _tick = t =>
        {
            double k = t % 7.0, p = Math.Clamp(k / 5.2, 0, 1);
            double e = 1 - Math.Pow(1 - p, 1.6);
            fill.Width = (W - 40) * e;
            pct.Text = $"{(int)(e * 100)}%";
            bool done = p >= 1;
            speed.Text = done ? "" : $"{10 + 4 * Math.Sin(t * 3):0.0} MB/s";
            state.Text = done ? "✓ დასრულდა" : "მიმდინარეობს…";
            state.Foreground = done ? new SolidColorBrush(A(0xFF)) : Dim;
        };
    }

    private void Assistant()
    {
        var q = Txt("", 20, 18, 12.5, Dim);
        var bubble = Rect(20, 50, W - 40, 58, Soft);
        var dots = Txt("", 34, 62, 18, Dim);
        var a = Txt("", 34, 58, 12.5, Ink);
        a.TextWrapping = TextWrapping.Wrap; a.Width = W - 68;
        const string ask = "როგორ დავაჩქარო სამუშაო?";
        const string ans = "დაიწყე ყველაზე მნიშვნელოვანი დავალებით და დანარჩენი ავტომატურად გავაკეთოთ.";

        _tick = t =>
        {
            double k = t % 9.0;
            int nq = (int)Math.Clamp((k - 0.3) / 1.6 * ask.Length, 0, ask.Length);
            q.Text = ask[..nq] + (k < 2.0 && (int)(t * 3) % 2 == 0 ? "▏" : "");
            bool thinking = k > 2.2 && k < 3.4;
            dots.Text = thinking ? new string('•', 1 + (int)(t * 4) % 3) : "";
            int na = (int)Math.Clamp((k - 3.4) / 3.2 * ans.Length, 0, ans.Length);
            a.Text = ans[..na];
            double fade = k > 8.2 ? Math.Clamp((9 - k) / 0.8, 0, 1) : 1;
            a.Opacity = fade; q.Opacity = fade; bubble.Opacity = fade;
        };
    }

    private void Mixer()
    {
        Txt("Master", 20, 16, 12.5, Ink, FontWeights.Medium);
        var vol = Txt("", W - 54, 16, 12.5, Dim);
        const int N = 22;
        var bars = new List<Rectangle>();
        double bw = (W - 40 - (N - 1) * 4) / N;
        for (int i = 0; i < N; i++)
        {
            var r = Rect(20 + i * (bw + 4), 100, bw, 4, new SolidColorBrush(A(0xFF)));
            bars.Add(r);
        }
        _tick = t =>
        {
            for (int i = 0; i < N; i++)
            {
                double v = 0.5 + 0.5 * Math.Sin(t * 3.1 + i * 0.55) * Math.Sin(t * 1.3 + i * 0.21);
                double h = 6 + 62 * Math.Abs(v) * (0.6 + 0.4 * Math.Sin(i * 0.4 + t));
                bars[i].Height = h;
                Canvas.SetTop(bars[i], 106 - h);
                bars[i].Opacity = 0.45 + 0.55 * (h / 68);
            }
            vol.Text = $"{70 + (int)(8 * Math.Sin(t * 0.8))}%";
        };
    }

    private void Generic()
    {
        var ring = new Ellipse { Width = 34, Height = 34, Stroke = new SolidColorBrush(A(0xFF)), StrokeThickness = 3 };
        Canvas.SetLeft(ring, W / 2 - 17); Canvas.SetTop(ring, H / 2 - 17); _c.Children.Add(ring);
        _tick = t => ring.Opacity = 0.4 + 0.6 * (0.5 + 0.5 * Math.Sin(t * 3));
    }
}
