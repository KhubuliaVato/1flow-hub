using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace OneFlowHub.Controls;

/// <summary>
/// The "intro" that opens on an app tile while the mouse is over it: a live demo, a one-line promise,
/// and the app's abilities scattered around in mixed typefaces, sizes and angles, in Georgian and English.
/// </summary>
public sealed class TileIntro : UserControl
{
    public static readonly DependencyProperty AppIdProperty =
        DependencyProperty.Register(nameof(AppId), typeof(string), typeof(TileIntro), new PropertyMetadata("", (d, _) => ((TileIntro)d).Rebuild()));
    public static readonly DependencyProperty AccentProperty =
        DependencyProperty.Register(nameof(Accent), typeof(Color), typeof(TileIntro), new PropertyMetadata(Colors.Gold, (d, _) => ((TileIntro)d).Rebuild()));
    public static readonly DependencyProperty AppNameProperty =
        DependencyProperty.Register(nameof(AppName), typeof(string), typeof(TileIntro), new PropertyMetadata("", (d, _) => ((TileIntro)d).Rebuild()));

    public string AppId { get => (string)GetValue(AppIdProperty); set => SetValue(AppIdProperty, value); }
    public Color Accent { get => (Color)GetValue(AccentProperty); set => SetValue(AccentProperty, value); }
    public string AppName { get => (string)GetValue(AppNameProperty); set => SetValue(AppNameProperty, value); }

    private sealed record Copy(string Tagline, string[] En, string[] Ka);

    private static readonly Dictionary<string, Copy> Texts = new()
    {
        ["super-recorder"] = new("ჩაწერე ეკრანი და ხატე პირდაპირ ვიდეოზე",
            new[] { "Screen Record", "Draw Live", "LASER", "Marker", "Spotlight", "Hotkeys" },
            new[] { "ხატვა ჩაწერისას", "ისარი · ოვალი", "ტექსტი" }),
        ["flow-downloader"] = new("ჩამოტვირთე ვიდეო და აუდიო რამდენიმე წამში",
            new[] { "YouTube", "Video", "MP3", "Playlist", "4K", "Subtitles" },
            new[] { "ფორმატი", "სწრაფი ჩამოტვირთვა", "ჭრა" }),
        ["ai-assistant"] = new("ჭკვიანი ასისტენტი, რომელიც გიგებს",
            new[] { "Ask Anything", "Assistant", "TRANSLATE", "Summarize", "Ideas", "Code" },
            new[] { "ჩატი", "მეხსიერება", "ხმოვანი რეჟიმი" }),
        ["soundpanel"] = new("ყველა ხმა ერთ პანელში, შენი კონტროლით",
            new[] { "Mixer", "Equalizer", "PRESETS", "Per-app Volume", "Devices", "Boost" },
            new[] { "ხმის მიქსერი", "მოწყობილობები", "ჰოთქეები" }),
    };

    public static string TaglineFor(string id, string name) => Texts.TryGetValue(id, out var c) ? c.Tagline : "გაიცანი " + name;

    private readonly Grid _g = new() { ClipToBounds = true };
    private readonly List<FrameworkElement> _items = new();
    private bool _hooked;

    /// <summary>Hosted by a page (opened from code) instead of sitting inside a tile.</summary>
    public bool Hosted { get; set; }
    /// <summary>Full-width composition (for the showcase) instead of the small tile one.</summary>
    public bool Wide { get; set; }
    /// <summary>Quiet version: no demo, no promise, softer words – it sits behind the showcase text.</summary>
    public bool Calm { get; set; }

    public TileIntro()
    {
        IsHitTestVisible = false;
        Opacity = 0;
        Visibility = Visibility.Collapsed;
        Content = _g;
        Loaded += (_, _) => Hook();
    }

    // follow the tile this overlay sits in
    private void Hook()
    {
        if (_hooked || Hosted) return;
        DependencyObject? p = this;
        for (int i = 0; i < 12 && p != null; i++)
        {
            p = VisualTreeHelper.GetParent(p);
            if (p is Border { Height: 258 } tile)
            {
                _hooked = true;
                tile.MouseEnter += (_, _) => Show();
                tile.MouseLeave += (_, _) => Hide();
                return;
            }
        }
    }

    private Color A(byte a) => Color.FromArgb(a, Accent.R, Accent.G, Accent.B);
    private Color Light(int add) => Color.FromRgb((byte)Math.Min(255, Accent.R + add), (byte)Math.Min(255, Accent.G + add), (byte)Math.Min(255, Accent.B + add));

    private static readonly FontFamily Fira = new("pack://application:,,,/assets/fonts/#FiraGO");
    private static readonly FontFamily Serif = new("Georgia");
    private static readonly FontFamily Mono = new("Consolas");
    private static readonly FontFamily Black = new("Segoe UI Black");
    private static readonly FontFamily Cond = new("Bahnschrift SemiCondensed, Segoe UI");

    private void Rebuild()
    {
        _g.Children.Clear();
        _items.Clear();
        if (string.IsNullOrEmpty(AppId) && string.IsNullOrEmpty(AppName)) return;

        var copy = Texts.TryGetValue(AppId, out var c) ? c
            : new Copy("გაიცანი " + AppName, new[] { AppName, "Fast", "Simple", "Free", "Modern", "1Flow" }, new[] { "მარტივი", "სწრაფი", "ახალი" });

        if (!Hosted) _g.Background = new LinearGradientBrush(new GradientStopCollection { new(Color.FromArgb(0xF2, 0x0E, 0x0E, 0x10), 0), new(Color.FromArgb(0xF2, (byte)(Accent.R / 6), (byte)(Accent.G / 6), (byte)(Accent.B / 6)), 1) },
            new Point(0, 0), new Point(1, 1));

        void Word(string text, FontFamily f, double size, FontWeight w, FontStyle st, Brush fg, double op, double rot,
                  HorizontalAlignment ha, VerticalAlignment va, Thickness m)
        {
            var t = new TextBlock
            {
                Text = text, FontFamily = f, FontSize = size, FontWeight = w, FontStyle = st, Foreground = fg, Opacity = 0,
                HorizontalAlignment = ha, VerticalAlignment = va, Margin = m, Tag = op, TextWrapping = TextWrapping.NoWrap,
                RenderTransformOrigin = new Point(0.5, 0.5),
                RenderTransform = new TransformGroup { Children = { new RotateTransform(rot), new TranslateTransform(0, 12) } },
            };
            _g.Children.Add(t); _items.Add(t);
        }

        if (Wide) { BuildWide(copy, Word); return; }

        var white = new SolidColorBrush(Color.FromRgb(0xEE, 0xEC, 0xE7));
        var tint = new SolidColorBrush(Light(50));
        var tint2 = new SolidColorBrush(A(0xFF));
        var L = HorizontalAlignment.Left; var R = HorizontalAlignment.Right;
        var T = VerticalAlignment.Top; var Bt = VerticalAlignment.Bottom;
        var en = copy.En; var ka = copy.Ka;

        // big, quiet words behind everything …
        Word(en[0], Black, 44, FontWeights.Black, FontStyles.Normal, white, 0.08, -5, L, T, new Thickness(8, 66, 0, 0));
        Word(en[1], Serif, 30, FontWeights.Normal, FontStyles.Italic, tint, 0.20, 6, R, T, new Thickness(0, 18, 8, 0));
        // … medium accents …
        Word(en[2].ToUpperInvariant(), Cond, 20, FontWeights.SemiBold, FontStyles.Normal, tint2, 0.6, -2, R, T, new Thickness(0, 100, 18, 0));
        Word(en[3], Serif, 15, FontWeights.Normal, FontStyles.Italic, white, 0.85, -3, R, T, new Thickness(0, 124, 16, 0));
        Word(en[4], Mono, 12.5, FontWeights.Normal, FontStyles.Normal, tint, 0.85, 0, R, T, new Thickness(0, 50, 18, 0));
        Word("· " + en[5], Mono, 11, FontWeights.Normal, FontStyles.Normal, white, 0.45, 90, R, T, new Thickness(0, 76, -18, 0));
        // … and the Georgian ones, in the house typeface
        Word(ka[0], Fira, 14.5, FontWeights.SemiBold, FontStyles.Normal, white, 0.95, 0, L, T, new Thickness(18, 106, 0, 0));
        Word(ka[1], Fira, 12, FontWeights.Medium, FontStyles.Normal, tint, 0.9, 0, L, T, new Thickness(18, 126, 0, 0));
        Word(ka[2], Fira, 11.5, FontWeights.Light, FontStyles.Normal, white, 0.7, 0, R, T, new Thickness(0, 76, 30, 0));

        // the promise, in one line
        Word(copy.Tagline, Fira, 12.5, FontWeights.Normal, FontStyles.Normal, white, 0.95, 0, L, Bt, new Thickness(18, 0, 14, 12));
        ((TextBlock)_items[^1]).TextWrapping = TextWrapping.Wrap;
        ((TextBlock)_items[^1]).TextTrimming = TextTrimming.CharacterEllipsis;
        ((TextBlock)_items[^1]).MaxHeight = 36;

        // live demo, scaled down, in the upper left
        var demo = new Viewbox
        {
            Width = 190, Height = 83, HorizontalAlignment = L, VerticalAlignment = T, Margin = new Thickness(14, 14, 0, 0), Opacity = 0, Tag = 1.0,
            RenderTransform = new TranslateTransform(0, 12),
            Child = new DemoCard { AppId = AppId, Accent = Accent },
        };
        _g.Children.Add(demo); _items.Insert(0, demo);
    }

    private delegate void WordFn(string text, FontFamily f, double size, FontWeight w, FontStyle st, Brush fg, double op, double rot,
                                 HorizontalAlignment ha, VerticalAlignment va, Thickness m);

    private void BuildWide(Copy copy, WordFn Word)
    {
        var white = new SolidColorBrush(Color.FromRgb(0xEE, 0xEC, 0xE7));
        var tint = new SolidColorBrush(Light(50));
        var tint2 = new SolidColorBrush(A(0xFF));
        var L = HorizontalAlignment.Left; var R = HorizontalAlignment.Right;
        var T = VerticalAlignment.Top;
        var en = copy.En; var ka = copy.Ka;
        if (Calm)
        {
            // the showcase: everything lives in the right half so the title and buttons keep the left
            Word(en[0], Black, 170, FontWeights.Black, FontStyles.Normal, white, 0.06, -4, L, T, new Thickness(30, 250, 0, 0));
            Word(en[1], Serif, 96, FontWeights.Normal, FontStyles.Italic, tint, 0.18, 4, R, T, new Thickness(0, 2, 30, 0));
            Word(en[4], Mono, 22, FontWeights.Normal, FontStyles.Normal, tint, 0.85, 0, L, T, new Thickness(660, 30, 0, 0));
            Word(ka[0], Fira, 34, FontWeights.SemiBold, FontStyles.Normal, white, 0.95, 0, L, T, new Thickness(660, 300, 0, 0));
            Word(ka[1], Fira, 22, FontWeights.Medium, FontStyles.Normal, tint, 0.9, 0, L, T, new Thickness(660, 350, 0, 0));
            Word(ka[2], Fira, 20, FontWeights.Light, FontStyles.Normal, white, 0.7, 0, L, T, new Thickness(660, 392, 0, 0));
            Word(en[2].ToUpperInvariant(), Cond, 52, FontWeights.SemiBold, FontStyles.Normal, tint2, 0.75, -2, R, T, new Thickness(0, 296, 40, 0));
            Word(en[3], Serif, 36, FontWeights.Normal, FontStyles.Italic, white, 0.85, -3, R, T, new Thickness(0, 360, 70, 0));
            Word("· " + en[5], Mono, 18, FontWeights.Normal, FontStyles.Normal, white, 0.5, 90, R, T, new Thickness(0, 120, -34, 0));
            var stageDemo = new Viewbox
            {
                Width = 500, Height = 219, HorizontalAlignment = L, VerticalAlignment = T, Margin = new Thickness(660, 62, 0, 0), Opacity = 0, Tag = 1.0,
                RenderTransform = new TranslateTransform(0, 12),
                Child = new DemoCard { AppId = AppId, Accent = Accent },
            };
            _g.Children.Add(stageDemo); _items.Insert(0, stageDemo);
            return;
        }
        double k = 1.0;

        // huge ghosts behind everything
        Word(en[0], Black, 170, FontWeights.Black, FontStyles.Normal, white, 0.07 * k, -4, L, T, new Thickness(30, 250, 0, 0));
        Word(en[1], Serif, 96, FontWeights.Normal, FontStyles.Italic, tint, 0.18 * k, 4, R, T, new Thickness(0, 8, 40, 0));
        Word(en[2].ToUpperInvariant(), Cond, 62, FontWeights.SemiBold, FontStyles.Normal, tint2, 0.7 * k, -2, R, T, new Thickness(0, 120, 120, 0));
        Word(en[3], Serif, 44, FontWeights.Normal, FontStyles.Italic, white, 0.85 * k, -3, R, T, new Thickness(0, 205, 210, 0));
        Word(en[4], Mono, 26, FontWeights.Normal, FontStyles.Normal, tint, 0.85 * k, 0, R, T, new Thickness(0, 290, 90, 0));
        Word("· " + en[5], Mono, 20, FontWeights.Normal, FontStyles.Normal, white, 0.5 * k, 90, R, T, new Thickness(0, 150, -40, 0));
        Word(ka[2], Fira, 28, FontWeights.Light, FontStyles.Normal, white, 0.75 * k, 0, R, T, new Thickness(0, 362, 130, 0));

        // the full intro adds the left side: demo, abilities in Georgian, the promise
        Word(ka[0], Fira, 44, FontWeights.SemiBold, FontStyles.Normal, white, 0.95, 0, L, T, new Thickness(80, 268, 0, 0));
        Word(ka[1], Fira, 26, FontWeights.Medium, FontStyles.Normal, tint, 0.9, 0, L, T, new Thickness(80, 332, 0, 0));
        Word(copy.Tagline, Fira, 22, FontWeights.Normal, FontStyles.Normal, white, 0.95, 0, L, T, new Thickness(80, 386, 0, 0));

        var demo = new Viewbox
        {
            Width = 470, Height = 206, HorizontalAlignment = L, VerticalAlignment = T, Margin = new Thickness(76, 34, 0, 0), Opacity = 0, Tag = 1.0,
            RenderTransform = new TranslateTransform(0, 12),
            Child = new DemoCard { AppId = AppId, Accent = Accent },
        };
        _g.Children.Add(demo); _items.Insert(0, demo);
    }

    /// <summary>Opens the intro without a mouse (used by the snapshot tool).</summary>
    public void Preview() => Show();

    public void Close() => Hide();

    private void Show()
    {
        if (_items.Count == 0) return;
        Visibility = Visibility.Visible;
        BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(260)));
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        for (int i = 0; i < _items.Count; i++)
        {
            var el = _items[i];
            var begin = TimeSpan.FromMilliseconds(90 + i * 55);
            el.BeginAnimation(OpacityProperty, new DoubleAnimation(0, (double)el.Tag, TimeSpan.FromMilliseconds(480)) { BeginTime = begin, EasingFunction = ease });
            var tr = el.RenderTransform is TransformGroup g ? (TranslateTransform)g.Children[1] : (TranslateTransform)el.RenderTransform;
            tr.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(14, 0, TimeSpan.FromMilliseconds(700)) { BeginTime = begin, EasingFunction = ease });
        }
    }

    private void Hide()
    {
        var fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(220));
        fade.Completed += (_, _) => { if (!IsMouseOverTile()) Visibility = Visibility.Collapsed; };
        BeginAnimation(OpacityProperty, fade);
    }

    private bool IsMouseOverTile() => Opacity > 0.01;
}
