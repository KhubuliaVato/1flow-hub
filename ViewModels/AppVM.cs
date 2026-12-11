using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using OneFlowHub.Core;

namespace OneFlowHub.ViewModels;

public sealed class ReleaseTab : Bindable
{
    private bool _on;
    public string Tag { get; init; } = "";
    public ReleaseInfo Release { get; init; } = new();
    public bool IsSelected { get => _on; set => Set(ref _on, value); }
}

public sealed class AppVM : Bindable
{
    private static readonly (string a, string b)[] Palette =
    {
        ("#4F8BFF", "#22D3EE"), ("#A855F7", "#EC4899"), ("#6366F1", "#14B8A6"),
        ("#F97316", "#EF4444"), ("#10B981", "#84CC16"), ("#F59E0B", "#F43F5E"),
    };

    private readonly MainVM _host;
    public CatalogEntry Entry { get; }

    private List<ReleaseInfo> _releases = new();
    private string? _installedTag;
    private DateTimeOffset? _installedAt;
    private bool _busy, _loading = true;
    private double _progress;
    private string _busyText = "";
    private ImageSource? _icon;
    private bool _confirmRemove;

    public AppVM(CatalogEntry entry, int index, MainVM host)
    {
        Entry = entry; _host = host;
        var p = Palette[index % Palette.Length];
        AccentFrom = (Color)ColorConverter.ConvertFromString(p.a);
        AccentTo = (Color)ColorConverter.ConvertFromString(p.b);
        _accent = AccentFrom;

        PrimaryCommand = new RelayCommand(_ => PrimaryAsync(), _ => !IsBusy && !_loading && PrimaryEnabled);
        OpenCommand = new RelayCommand(_ => _host.OpenDetails(this));
        RemoveCommand = new RelayCommand(_ => RemoveAsync(), _ => IsInstalled && !IsBusy);
        LocateCommand = new RelayCommand(_ => System.Diagnostics.Process.Start("explorer.exe", Installer.DirOf(Id)), _ => IsInstalled);
    }

    // ── identity
    public string Id => Entry.Id;

    // ── release stage (comes from the catalog)
    public bool IsSoon => string.Equals(Entry.Status, "soon", StringComparison.OrdinalIgnoreCase);
    public bool IsBeta => string.Equals(Entry.Status, "beta", StringComparison.OrdinalIgnoreCase);
    public bool IsReady => !IsSoon && !IsBeta;
    public string StageText => IsSoon ? "მალე" : IsBeta ? "ბეტა" : "მზადაა";
    /// <summary>A corner label is shown only when the app is not simply ready.</summary>
    public bool ShowStage => !IsReady;
    public Brush StageBrush => Frozen(IsSoon ? Rgb(0x8F, 0xA8, 0xC8) : IsBeta ? Rgb(0xD6, 0xA8, 0x5C) : Rgb(0x7F, 0xB8, 0x8A));
    public Brush StageBackground => Frozen(IsSoon ? Rgb(0x8F, 0xA8, 0xC8, 0x14) : IsBeta ? Rgb(0xD6, 0xA8, 0x5C, 0x14) : Rgb(0x7F, 0xB8, 0x8A, 0x12));
    public Brush StageLine => Frozen(IsSoon ? Rgb(0x8F, 0xA8, 0xC8, 0x66) : IsBeta ? Rgb(0xD6, 0xA8, 0x5C, 0x66) : Rgb(0x7F, 0xB8, 0x8A, 0x59));
    public string StageNote => IsSoon ? "ეს პროგრამა მალე დარელიზდება. ჩამოტვირთვა ჯერ გამორთულია."
                               : IsBeta ? "პროგრამა სატესტო რეჟიმშია — შესაძლოა ხარვეზები გამოჩნდეს. რჩევას ან შეცდომებს გვატყობინე."
                               : "";
    public bool HasStageNote => IsSoon || IsBeta;
    public string Name => Entry.Name;
    /// <summary>"1Flow" shown as a small eyebrow above the product name.</summary>
    public string NamePrefix => Entry.Name.StartsWith("1Flow ", StringComparison.OrdinalIgnoreCase) ? "1Flow" : "";
    public string NameMain => NamePrefix.Length > 0 ? Entry.Name[6..] : Entry.Name;
    public bool HasNamePrefix => NamePrefix.Length > 0;
    public string Description => Entry.Description;
    public string Glyph => string.IsNullOrWhiteSpace(Entry.IconText) ? Name[..1].ToUpperInvariant() : Entry.IconText!;
    public Color AccentFrom { get; }
    public Color AccentTo { get; }

    private Color _accent;
    /// <summary>Ambient colour of the app: the dominant vivid colour of its icon (palette colour until the icon loads).</summary>
    public Color AccentColor { get => _accent; private set => Set(ref _accent, value); }
    public ImageSource? Icon { get => _icon; private set { if (Set(ref _icon, value)) { Raise(nameof(HasIcon)); Raise(nameof(ShowGlyph)); } } }
    public bool HasIcon => _icon != null;
    public bool ShowGlyph => _icon == null;

    // ── state
    public IReadOnlyList<ReleaseInfo> Releases => _releases;
    public ReleaseInfo? Latest => _releases.FirstOrDefault();
    public bool IsLoading => _loading;
    public bool IsBusy { get => _busy; private set { if (Set(ref _busy, value)) RaiseState(); } }
    public double Progress { get => _progress; private set => Set(ref _progress, value); }
    public string BusyText { get => _busyText; private set => Set(ref _busyText, value); }
    public bool ConfirmRemove { get => _confirmRemove; set { if (Set(ref _confirmRemove, value)) Raise(nameof(RemoveText)); } }
    public string RemoveText => _confirmRemove ? "დარწმუნებული ხარ?" : "წაშლა";

    public bool IsInstalled => _installedTag != null;
    public string? InstalledTag => _installedTag;
    public bool HasUpdate => IsInstalled && Latest != null && VersionUtil.IsNewer(Latest.Version, _installedTag);
    public bool Unavailable => !_loading && !IsInstalled && Latest == null;
    private bool PrimaryEnabled => IsInstalled || Latest != null;
    public bool PrimaryEnabledUi => !IsBusy && PrimaryEnabled;
    public bool CanUpdate => HasUpdate && !IsBusy;

    public string VersionText =>
        IsSoon && !IsInstalled ? "ჯერ არ გამოსულა"
        : IsInstalled ? (HasUpdate ? $"v{VersionUtil.Clean(_installedTag)} → v{Latest!.Version}" : $"v{VersionUtil.Clean(_installedTag)}")
        : Latest != null ? $"v{Latest.Version}" : "—";

    public string StatusText =>
        _busy ? BusyText
        : _loading ? "იტვირთება…"
        : IsSoon && !IsInstalled ? "ჯერ არ არის ხელმისაწვდომი"
        : HasUpdate ? "ახალი ვერსია ხელმისაწვდომია"
        : IsInstalled ? "დაინსტალირებულია · განახლებულია"
        : Latest != null ? "არ არის დაინსტალირებული"
        : "ამჟამად მიუწვდომელია";

    public string PrimaryText =>
        _busy ? "მიმდინარეობს…"
        : IsSoon && !IsInstalled ? "მალე"
        : HasUpdate ? "განახლება"
        : IsInstalled ? "გახსნა"
        : Latest != null ? "დაინსტალირება"
        : "მიუწვდომელია";

    private static SolidColorBrush Rgb(byte r, byte g, byte b2, byte a = 255) => new(Color.FromArgb(a, r, g, b2));

    public Brush PrimaryBrush =>
        _busy || Unavailable ? Frozen(Rgb(0x17, 0x17, 0x1A))
        : IsInstalled && !HasUpdate ? Frozen(Rgb(255, 255, 255, 0x1C))
        : HasUpdate ? Frozen(Rgb(0xC8, 0xA9, 0x6B))
        : Frozen(Rgb(0xEC, 0xE7, 0xDC));

    public Brush PrimaryForeground =>
        _busy || Unavailable ? Frozen(Rgb(0x6E, 0x6C, 0x68))
        : IsInstalled && !HasUpdate ? Frozen(Rgb(0xED, 0xEB, 0xE6))
        : Frozen(Rgb(0x0B, 0x0B, 0x0C));

    public Brush PrimaryBorder => Frozen(new SolidColorBrush(Colors.Transparent));

    private static Brush Frozen(Brush b) { b.Freeze(); return b; }


    // ── presentation (library cards, list rows, drawer)
    public string CategoryText => string.IsNullOrWhiteSpace(Entry.Category) ? "პროგრამა" : Entry.Category!;
    public string SizeText
    {
        get
        {
            var a = Latest == null ? null : Installer.PickAsset(Latest, Entry.AssetMatch);
            return a == null ? (IsSoon ? "" : "—") : Ka.Size(a.Size);
        }
    }
    public string UpdatedText => Latest == null ? "—" : Ka.Date(Latest.Published);
    public string UpdatedAgo => Latest == null ? "" : Ka.Ago(Latest.Published);
    public string InstalledText => _installedAt == null ? (IsInstalled ? "დაინსტალირებულია" : "—") : Ka.Date(_installedAt.Value);
    public string Tagline => OneFlowHub.Controls.TileIntro.TaglineFor(Id, Name);
    public string LatestSummary => Latest == null ? Description : (Notes.Summary(Latest.Body) is { Length: > 0 } s && !s.Contains("http", StringComparison.OrdinalIgnoreCase) && !s.StartsWith("Full Changelog", StringComparison.OrdinalIgnoreCase) ? s : Description);
    public string LatestVersionText => Latest == null ? "—" : "v" + Latest.Version;
    public string InstalledVersionText => IsInstalled && _installedTag != "0" ? "v" + VersionUtil.Clean(_installedTag) : "—";

    /// <summary>Segoe MDL2 glyph that says what the status means at a glance.</summary>
    public string BadgeGlyph =>
        _busy ? "\uE895"
        : IsSoon && !IsInstalled ? "\uE916"
        : HasUpdate ? "\uE74A"
        : IsInstalled ? "\uE73E"
        : Latest != null ? "\uE896"
        : "\uE711";

    public string BadgeText =>
        _busy ? "მიმდინარეობს"
        : _loading ? "…"
        : IsSoon && !IsInstalled ? "მალე"
        : HasUpdate ? "განახლება"
        : IsInstalled ? "დაყენებულია"
        : Latest != null ? "ხელმისაწვდომია"
        : "მიუწვდომელია";

    public Brush BadgeBackground => Frozen(Rgb(255, 255, 255, 0x14));

    public Brush BadgeForeground =>
        _busy ? Frozen(Rgb(0xC8, 0xA9, 0x6B))
        : HasUpdate ? Frozen(Rgb(0xC8, 0xA9, 0x6B))
        : IsInstalled ? Frozen(Rgb(0x7F, 0xB8, 0x8A))
        : Frozen(Rgb(0x8E, 0x8C, 0x87));

    public bool Matches(string q) =>
        string.IsNullOrWhiteSpace(q)
        || Name.Contains(q, StringComparison.CurrentCultureIgnoreCase)
        || Description.Contains(q, StringComparison.CurrentCultureIgnoreCase)
        || CategoryText.Contains(q, StringComparison.CurrentCultureIgnoreCase);

    // ── details panel
    public List<ReleaseTab> Tabs { get; private set; } = new();
    private ReleaseTab? _selected;
    public ReleaseTab? SelectedTab => _selected;
    public List<NoteLine> SelectedNotes { get; private set; } = new();
    public string SelectedTitle => _selected == null ? "" : _selected.Release.Name;
    public string SelectedDate => _selected == null ? "" : $"{Ka.Date(_selected.Release.Published)} · {Ka.Ago(_selected.Release.Published)}";

    public void SelectTab(ReleaseTab tab)
    {
        foreach (var t in Tabs) t.IsSelected = ReferenceEquals(t, tab);
        _selected = tab;
        SelectedNotes = Notes.Parse(tab.Release.Body);
        if (SelectedNotes.Count == 0) SelectedNotes = new() { new NoteLine(NoteKind.Text, "ამ ვერსიისთვის დეტალური აღწერა არ არის დამატებული.") };
        Raise(nameof(SelectedNotes)); Raise(nameof(SelectedTab)); Raise(nameof(SelectedTitle)); Raise(nameof(SelectedDate));
    }

    // ── commands
    public ICommand PrimaryCommand { get; }
    public ICommand OpenCommand { get; }
    public ICommand RemoveCommand { get; }
    public ICommand LocateCommand { get; }

    // ── loading
    public async Task RefreshAsync(bool force = false)
    {
        _loading = true; RaiseState();
        try
        {
            var rels = IsSoon ? new List<ReleaseInfo>() : await GitHub.GetReleasesAsync(Entry.RepoOwner, Entry.RepoName, 5, force);
            _releases = rels ?? new();
            var rec = Installer.GetInstalled(Id);
            _installedAt = rec?.InstalledAt;
            _installedTag = rec?.Tag
                            ?? (Installer.FindExe(Id, Entry.ExecutableName) != null ? "0" : null);
            Tabs = _releases.Select(r => new ReleaseTab { Tag = r.Tag, Release = r }).ToList();
            if (Tabs.Count > 0) SelectTab(Tabs[0]);
            Raise(nameof(Tabs)); Raise(nameof(Releases)); Raise(nameof(Latest));
        }
        finally { _loading = false; RaiseState(); }
        _ = LoadIconAsync();
    }

    /// <summary>ფონური შემოწმება: ბარათს "იტვირთება"-ში არ აგდებს და არაფერს ცვლის, თუ სიახლე არ არის.
    /// true — რელიზები ან დაინსტალირებული ვერსია შეიცვალა.</summary>
    public async Task<bool> CheckAsync()
    {
        if (IsSoon || _busy || _loading) return false;
        var rels = await GitHub.GetReleasesAsync(Entry.RepoOwner, Entry.RepoName, 5);
        if (rels == null || _busy) return false;

        var rec = Installer.GetInstalled(Id);
        var installed = rec?.Tag ?? (Installer.FindExe(Id, Entry.ExecutableName) != null ? "0" : null);
        static string Key(IEnumerable<ReleaseInfo> list) => string.Join("|", list.Select(r => r.Tag + "·" + r.Body.Length));
        if (Key(rels) == Key(_releases) && installed == _installedTag) return false;

        _releases = rels;
        _installedAt = rec?.InstalledAt;
        _installedTag = installed;
        Tabs = _releases.Select(r => new ReleaseTab { Tag = r.Tag, Release = r }).ToList();
        if (Tabs.Count > 0) SelectTab(Tabs[0]);
        Raise(nameof(Tabs)); Raise(nameof(Releases)); Raise(nameof(Latest));
        RaiseState();
        return true;
    }

    private async Task LoadIconAsync()
    {
        if (_icon != null || string.IsNullOrWhiteSpace(Entry.IconUrl)) return;
        try
        {
            var key = Convert.ToHexString(System.Security.Cryptography.SHA1.HashData(
                System.Text.Encoding.UTF8.GetBytes(Entry.IconUrl!)))[..10];
            var path = Path.Combine(Paths.Cache, $"icon_{Id}_{key}.png");
            byte[] bytes;
            if (File.Exists(path) && DateTime.Now - File.GetLastWriteTime(path) < TimeSpan.FromDays(3))
                bytes = await File.ReadAllBytesAsync(path);
            else
            {
                bytes = await GitHub.Http.GetByteArrayAsync(Entry.IconUrl);
                await File.WriteAllBytesAsync(path, bytes);
            }
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.StreamSource = new MemoryStream(bytes);
            bmp.DecodePixelWidth = 128;
            bmp.EndInit();
            bmp.Freeze();
            Icon = bmp;
            AccentColor = Dominant(bmp);
        }
        catch { /* glyph fallback stays */ }
    }

    /// <summary>Weighted average of the vivid, bright pixels, pushed to a rich saturation so it glows on a dark surface.</summary>
    private static Color Dominant(BitmapSource src)
    {
        try
        {
            var fc = new FormatConvertedBitmap(src, PixelFormats.Bgra32, null, 0);
            int w = fc.PixelWidth, h = fc.PixelHeight, stride = w * 4;
            var px = new byte[h * stride];
            fc.CopyPixels(px, stride, 0);
            double r = 0, g = 0, b = 0, wt = 0;
            for (int i = 0; i < px.Length; i += 8)
            {
                if (px[i + 3] < 200) continue;
                double B = px[i] / 255.0, G = px[i + 1] / 255.0, R = px[i + 2] / 255.0;
                double max = Math.Max(R, Math.Max(G, B)), min = Math.Min(R, Math.Min(G, B));
                double s = max <= 0 ? 0 : (max - min) / max;
                double k = s * s * max * max * max;
                r += R * k; g += G * k; b += B * k; wt += k;
            }
            if (wt < 1e-6) return Color.FromRgb(0xC8, 0xA9, 0x6B);
            r /= wt; g /= wt; b /= wt;

            // HSV boost
            double mx = Math.Max(r, Math.Max(g, b)), mn = Math.Min(r, Math.Min(g, b)), d = mx - mn;
            double hue = d == 0 ? 0 : mx == r ? ((g - b) / d) % 6 : mx == g ? (b - r) / d + 2 : (r - g) / d + 4;
            if (hue < 0) hue += 6;
            double sat = Math.Clamp((mx <= 0 ? 0 : d / mx) * 1.1, 0.65, 1.0), val = Math.Max(mx, 0.92);
            double c = val * sat, x = c * (1 - Math.Abs(hue % 2 - 1)), m = val - c;
            (double R2, double G2, double B2) = (int)hue switch
            {
                0 => (c, x, 0.0), 1 => (x, c, 0.0), 2 => (0.0, c, x),
                3 => (0.0, x, c), 4 => (x, 0.0, c), _ => (c, 0.0, x),
            };
            return Color.FromRgb((byte)((R2 + m) * 255), (byte)((G2 + m) * 255), (byte)((B2 + m) * 255));
        }
        catch { return Color.FromRgb(0xC8, 0xA9, 0x6B); }
    }

    private void RaiseState()
    {
        foreach (var n in new[]
        {
            nameof(IsLoading), nameof(IsInstalled), nameof(InstalledTag), nameof(HasUpdate), nameof(Unavailable),
            nameof(VersionText), nameof(StatusText), nameof(PrimaryText), nameof(PrimaryBrush), nameof(PrimaryForeground), nameof(PrimaryBorder),
            nameof(BadgeText), nameof(BadgeGlyph), nameof(BadgeBackground), nameof(BadgeForeground), nameof(SizeText), nameof(UpdatedText),
            nameof(UpdatedAgo), nameof(InstalledText), nameof(LatestSummary), nameof(LatestVersionText), nameof(InstalledVersionText),
            nameof(PrimaryEnabledUi),
        }) Raise(n);
        CommandManager.InvalidateRequerySuggested();
    }

    // ── actions
    private async Task PrimaryAsync()
    {
        if (IsBusy) return;
        if (IsInstalled && !HasUpdate)
        {
            if (!Installer.Launch(Id, Entry.ExecutableName))
                _host.Toast("პროგრამის გაშვება ვერ მოხერხდა. სცადე თავიდან დაინსტალირება.");
            return;
        }
        await InstallAsync();
    }

    public async Task InstallAsync()
    {
        var rel = Latest;
        if (rel == null || (IsSoon && !IsInstalled)) return;
        IsBusy = true; Progress = 0; BusyText = "მზადდება…";
        try
        {
            var prog = new Progress<(double pct, string text)>(p => { Progress = p.pct; BusyText = p.text; Raise(nameof(StatusText)); });
            bool wasUpdate = HasUpdate;
            await Installer.InstallAsync(Id, rel, Entry.AssetMatch, prog);
            _installedTag = rel.Tag;
            _installedAt = DateTimeOffset.Now;
            _host.Toast(wasUpdate ? $"{Name} განახლდა — v{rel.Version}" : $"{Name} დაინსტალირდა");
            _host.NotifyAppsChanged();
        }
        catch (IOException)
        {
            _host.Toast($"{Name} ახლა გახსნილია. დახურე და სცადე ისევ.");
        }
        catch (Exception ex)
        {
            Log.Error(ex);
            _host.Toast("ინსტალაცია ვერ მოხერხდა — შეამოწმე ინტერნეტი და სცადე ისევ.");
        }
        finally { IsBusy = false; RaiseState(); }
    }

    private async Task RemoveAsync()
    {
        if (!ConfirmRemove) { ConfirmRemove = true; await Task.Delay(3500); ConfirmRemove = false; return; }
        try
        {
            await Task.Run(() => Installer.Uninstall(Id));
            _installedTag = null;
            ConfirmRemove = false;
            _host.Toast($"{Name} წაიშალა");
            _host.NotifyAppsChanged();
        }
        catch (Exception ex)
        {
            Log.Error(ex);
            _host.Toast("წაშლა ვერ მოხერხდა — დახურე პროგრამა და სცადე ისევ.");
        }
        RaiseState();
    }
}
