using System.Collections.ObjectModel;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using KhoTruyen.Core;

namespace KhoTruyen.App;

/// <summary>Một dòng trong danh sách kho.</summary>
public sealed class ItemView(KhoItem it)
{
    public KhoItem Item { get; } = it;
    public string Name => Item.Name;
    public string Badge => Item.Kind == "voice" ? "♪" : "T";
    public string Color => Item.Kind == "voice" ? "#7A4FB5" : "#1E376B";
    public string Size => MainWindow.Mb(Item.Size);
    public string Detail
    {
        get
        {
            var d = DateTime.TryParse(Item.Added, out var t) ? t.ToLocalTime().ToString("dd/MM/yyyy HH:mm") : "";
            var kind = Item.Kind == "voice" ? "Giọng đọc" : $"{Item.Chapters} chương";
            var by = string.IsNullOrWhiteSpace(Item.By) ? "" : " · " + Item.By;
            return $"{kind}{by} · thêm {d}";
        }
    }
}

public partial class MainWindow : Window
{
    readonly Settings _set = Settings.Load();
    readonly ObservableCollection<ItemView> _items = new();
    KhoClient? _client;
    bool _busy;
    string? _armed; // nút đang chờ bấm lần hai

    public MainWindow()
    {
        InitializeComponent();
        ItemList.ItemsSource = _items;
        UrlBox.Text = _set.Url;
        KeyBox.Text = _set.AdminKey;
        FilterBox.IsChecked = _set.FilterAds;
        PatternBox.Text = _set.AdPatterns;
        UpdateButtons();
        Opened += async (_, _) => { if (_set.Url.Length > 0 && _set.AdminKey.Length > 0) await Connect(); };
    }

    public static string Mb(long n) => n >= 1048576 ? (n / 1048576.0).ToString("0.0") + " MB" : Math.Max(1, n / 1024) + " KB";

    void Status(string s) { StatusText.Text = s; StatusText.Foreground = Avalonia.Media.Brushes.Black; }
    void Error(string s) { StatusText.Text = s; StatusText.Foreground = Avalonia.Media.Brushes.Firebrick; }

    void UpdateButtons()
    {
        var ok = _client != null && !_busy;
        AddStoryBtn.IsEnabled = AddVoiceBtn.IsEnabled = RefreshBtn.IsEnabled = DeleteBtn.IsEnabled = ok;
        NewKeyBtn.IsEnabled = ok && UnlockBox.IsChecked == true;
        CopyBtn.IsEnabled = !string.IsNullOrEmpty(CodeBox.Text);
        ConnectBtn.IsEnabled = !_busy;
    }

    void Disarm() { if (_armed == null) return; _armed = null; DeleteBtn.Content = "Xoá mục đã chọn"; NewKeyBtn.Content = "Đổi mã điện thoại"; }

    async Task Run(string what, Func<Task> work)
    {
        if (_busy) return;
        _busy = true; UpdateButtons(); Disarm();
        try { await work(); }
        catch (Exception ex) { Error($"{what} không được: {ex.Message}"); }
        finally { _busy = false; Progress.IsVisible = false; UpdateButtons(); }
    }

    void SaveSettings()
    {
        _set.Url = UrlBox.Text?.Trim() ?? "";
        _set.AdminKey = KeyBox.Text?.Trim() ?? "";
        _set.FilterAds = FilterBox.IsChecked == true;
        _set.AdPatterns = PatternBox.Text ?? "";
        try { _set.Save(); } catch { }
    }

    async void OnConnect(object? s, RoutedEventArgs e) => await Connect();

    Task Connect() => Run("Kết nối", async () =>
    {
        _client?.Dispose(); _client = null;
        var url = UrlBox.Text?.Trim() ?? ""; var key = KeyBox.Text?.Trim() ?? "";
        if (url.Length == 0 || key.Length == 0) { Status("Hãy dán link script và mã quản lý."); return; }
        Status("Đang kết nối…");
        var c = new KhoClient(url, key);
        var (admin, items) = await c.ListAsync();
        if (!admin) { c.Dispose(); Error("Mã này là mã đọc của điện thoại. App máy tính cần mã quản lý."); return; }
        _client = c;
        SaveSettings();
        Fill(items);
        CodeBox.Text = ConnectCode.Make(url, await c.ReadKeyAsync());
        Status("Đã kết nối với kho.");
    });

    void Fill(List<KhoItem> items)
    {
        _items.Clear();
        foreach (var it in items.OrderBy(x => x.Kind).ThenBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase)) _items.Add(new ItemView(it));
        var nS = items.Count(x => x.Kind == "story"); var nV = items.Count - nS;
        CountText.Text = $"{nS} truyện · {nV} giọng · {Mb(items.Sum(x => x.Size))}";
    }

    async Task Reload() { if (_client != null) Fill((await _client.ListAsync()).Items); }

    async void OnRefresh(object? s, RoutedEventArgs e) => await Run("Làm mới", async () => { await Reload(); Status("Đã làm mới danh sách."); });

    async void OnAddStory(object? s, RoutedEventArgs e)
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Chọn file truyện", AllowMultiple = true,
            FileTypeFilter = new[] { new FilePickerFileType("Truyện TXT, EPUB") { Patterns = new[] { "*.txt", "*.epub" } } },
        });
        if (files.Count == 0) return;
        SaveSettings();
        await Run("Thêm truyện", async () =>
        {
            AdFilter? filter = FilterBox.IsChecked == true ? new AdFilter(PatternBox.Text ?? "") : null;
            var removedAll = new List<string>();
            var done = new List<string>();
            foreach (var f in files)
            {
                var path = f.TryGetLocalPath() ?? throw new InvalidOperationException("không mở được file " + f.Name);
                Status($"Đang đọc {f.Name}…");
                var st = await Task.Run(() => StoryReader.ReadFile(path, filter));
                var data = await Task.Run(() => Package.Build(st));
                removedAll.AddRange(st.Removed.Select(x => $"[{st.Title}] {x}"));
                await Upload("story", st.Title, st.By, st.Chapters.Count, null, data,
                    $"{st.Title} ({st.Chapters.Count} chương{(st.Removed.Count > 0 ? $", bỏ {st.Removed.Count} dòng quảng cáo" : "")})");
                done.Add($"{st.Title}: {st.Chapters.Count} chương" + (st.Removed.Count > 0 ? $", bỏ {st.Removed.Count} dòng" : ""));
            }
            RemovedBox.Text = removedAll.Count > 0 ? string.Join("\n", removedAll.Take(2000)) : "Không bỏ dòng nào.";
            await Reload();
            Status("Đã thêm: " + string.Join("; ", done) + ".");
        });
    }

    async void OnAddVoice(object? s, RoutedEventArgs e)
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Chọn file giọng Piper (.onnx), có thể chọn cùng file .onnx.json", AllowMultiple = true,
            FileTypeFilter = new[] { new FilePickerFileType("Giọng Piper (.onnx, .onnx.json)") { Patterns = new[] { "*.onnx", "*.json" } } },
        });
        if (files.Count == 0) return;
        var paths = files.Select(f => f.TryGetLocalPath()).Where(p => p != null).Cast<string>().ToList();
        var onnx = paths.Where(p => !p.EndsWith(".json", StringComparison.OrdinalIgnoreCase)).ToList();
        var jsons = paths.Where(p => p.EndsWith(".json", StringComparison.OrdinalIgnoreCase)).ToList();
        if (onnx.Count == 0) { Error("Chưa chọn file giọng .onnx. File .json chỉ là cấu hình đi kèm, hãy chọn cả file .onnx."); return; }
        await Run("Thêm giọng", async () =>
        {
            var done = new List<string>();
            foreach (var path in onnx)
            {
                // chọn đúng 1 file .onnx và 1 file .json cùng lúc thì ghép với nhau dù tên khác
                var cfgPath = (onnx.Count == 1 && jsons.Count == 1 ? jsons[0] : null)
                    ?? Package.FindVoiceConfig(path, jsons)
                    ?? await PickVoiceConfig(Path.GetFileName(path))
                    ?? throw new FileNotFoundException($"thiếu file cấu hình {Path.GetFileName(path)}.json. Giọng Piper luôn có 2 file: .onnx và .onnx.json");
                var cfg = Package.CheckVoiceConfig(await File.ReadAllTextAsync(cfgPath));
                var data = await File.ReadAllBytesAsync(path);
                if (data.Length < 1024 * 1024) throw new InvalidDataException($"file {Path.GetFileName(path)} quá nhỏ, không phải file giọng");
                var name = Package.VoiceName(path);
                await Upload("voice", name, "", 0, cfg, data, $"giọng {name}");
                done.Add(name);
            }
            await Reload();
            Status("Đã thêm giọng: " + string.Join(", ", done) + ".");
        });
    }

    async Task<string?> PickVoiceConfig(string onnxName)
    {
        var r = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = $"Không thấy file cấu hình cạnh {onnxName}. Chọn file .onnx.json của giọng này",
            FileTypeFilter = new[] { new FilePickerFileType("Cấu hình giọng (.json)") { Patterns = new[] { "*.json" } } },
        });
        return r.Count > 0 ? r[0].TryGetLocalPath() : null;
    }

    async Task Upload(string kind, string name, string by, int chapters, string? info, byte[] data, string label)
    {
        var c = _client!;
        var old = ReplaceBox.IsChecked == true ? _items.Where(x => x.Item.Kind == kind && x.Item.Name == name).Select(x => x.Item.Id).ToList() : new();
        Progress.IsVisible = true; Progress.Value = 0;
        var prog = new Progress<(long Done, long Total)>(p =>
        {
            Progress.Value = p.Total > 0 ? p.Done * 100.0 / p.Total : 0;
            Status($"Đang đẩy {label}: {Mb(p.Done)} / {Mb(p.Total)}");
        });
        await c.UploadAsync(kind, name, by, chapters, info, data, prog);
        foreach (var id in old) { try { await c.DeleteAsync(id); } catch { } }
    }

    async void OnDelete(object? s, RoutedEventArgs e)
    {
        var sel = ItemList.SelectedItems?.Cast<ItemView>().ToList() ?? new();
        if (sel.Count == 0) { Status("Hãy chọn mục muốn xoá trong danh sách."); return; }
        if (_armed != "del") { _armed = "del"; DeleteBtn.Content = $"Bấm lần nữa để xoá {sel.Count} mục"; return; }
        await Run("Xoá", async () =>
        {
            foreach (var it in sel) { Status($"Đang xoá {it.Name}…"); await _client!.DeleteAsync(it.Item.Id); }
            await Reload();
            Status($"Đã xoá {sel.Count} mục. File được chuyển vào thùng rác Drive.");
        });
    }

    async void OnNewKey(object? s, RoutedEventArgs e)
    {
        if (UnlockBox.IsChecked != true) return;
        if (_armed != "key") { _armed = "key"; NewKeyBtn.Content = "Bấm lần nữa để đổi"; return; }
        await Run("Đổi mã", async () =>
        {
            var k = await _client!.NewReadKeyAsync();
            CodeBox.Text = ConnectCode.Make(_client.Url, k);
            Status("Đã đổi mã điện thoại. Chép mã mới ở tab Kho truyện rồi dán vào điện thoại.");
        });
        UnlockBox.IsChecked = false;
    }

    void OnUnlockChanged(object? s, RoutedEventArgs e) { if (UnlockBox.IsChecked != true) Disarm(); UpdateButtons(); }

    void OnTabChanged(object? s, SelectionChangedEventArgs e)
    {
        if (e.Source != Tabs) return; // bỏ qua sự kiện chọn của danh sách bên trong
        UnlockBox.IsChecked = false;
    }

    async void OnCopy(object? s, RoutedEventArgs e)
    {
        if (Clipboard != null && !string.IsNullOrEmpty(CodeBox.Text)) { await Clipboard.SetTextAsync(CodeBox.Text); Status("Đã chép mã cho điện thoại."); }
    }

    void OnDefaultPatterns(object? s, RoutedEventArgs e) => PatternBox.Text = AdFilter.DefaultPatterns;

    protected override void OnClosing(WindowClosingEventArgs e) { SaveSettings(); base.OnClosing(e); }
}
