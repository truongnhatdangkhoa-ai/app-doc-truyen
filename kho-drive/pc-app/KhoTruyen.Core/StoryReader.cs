using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using HtmlAgilityPack;

namespace KhoTruyen.Core;

/// <summary>Một chương: tên và các đoạn chữ.</summary>
public sealed record Chapter(string T, List<string> P);

/// <summary>Truyện đã đọc xong từ file, sẵn sàng đóng gói.</summary>
public sealed class Story
{
    public string Title { get; set; } = "";
    public string By { get; set; } = "";
    public List<Chapter> Chapters { get; } = new();
    /// <summary>Các dòng bị bộ lọc quảng cáo bỏ đi.</summary>
    public List<string> Removed { get; } = new();

    /// <summary>Giống newStore().add() trong app: bỏ chương rỗng, tên tối đa 150 ký tự.</summary>
    public void Add(Chapter c)
    {
        if (c.P.Count == 0) return;
        var t = c.T.Length > 150 ? c.T[..150] : c.T;
        Chapters.Add(new Chapter(t, c.P));
    }
}

/// <summary>
/// Đọc file TXT và EPUB, chia chương theo đúng cách của app trên điện thoại
/// (textToChapters, readEpub trong index.html), để truyện tải về đọc ngay.
/// </summary>
public static class StoryReader
{
    public static readonly Regex ChRe = new(@"^(chương|chuong|hồi|phần|quyển|chapter)\s+[\p{N}IVXLCDM]+",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    static readonly char[] TrimChars = new[] { ' ', '\t', '\n', '\r', '\f', '\v', (char)0xA0, (char)0x1680, (char)0x2000, (char)0x2001, (char)0x2002, (char)0x2003, (char)0x2004, (char)0x2005, (char)0x2006, (char)0x2007, (char)0x2008, (char)0x2009, (char)0x200A, (char)0x2028, (char)0x2029, (char)0x202F, (char)0x205F, (char)0x3000, (char)0xFEFF };
    static readonly Regex Ws = new("[\\s\\uFEFF]+");

    static string JsTrim(string s) => s.Trim(TrimChars);

    static StoryReader() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    public static Story ReadFile(string path, AdFilter? filter = null)
    {
        var ext = Path.GetExtension(path).ToLowerInvariant();
        var st = ext switch
        {
            ".epub" => ReadEpub(File.ReadAllBytes(path), filter),
            ".txt" or ".text" or "" => ReadTxt(File.ReadAllBytes(path), filter),
            _ => throw new NotSupportedException("App máy tính đọc được file TXT và EPUB. File PDF, MOBI thì mở thẳng trên điện thoại."),
        };
        if (string.IsNullOrWhiteSpace(st.Title)) st.Title = FallbackTitle(path);
        if (st.Title.Length > 120) st.Title = st.Title[..120];
        if (st.Chapters.Count == 0) throw new InvalidDataException("không tìm thấy chữ trong file");
        return st;
    }

    public static string FallbackTitle(string path)
    {
        var n = Regex.Replace(Path.GetFileNameWithoutExtension(path), "_+", " ").Trim();
        return n.Length > 0 ? n : "Truyện của tôi";
    }

    public static Story ReadTxt(byte[] bytes, AdFilter? filter = null)
    {
        var st = new Story();
        foreach (var c in TextToChapters(DecodeText(bytes), filter, st.Removed)) st.Add(c);
        return st;
    }

    /// <summary>Giống decodeText(): UTF-16 theo BOM, UTF-8, rồi windows-1258.</summary>
    public static string DecodeText(byte[] b)
    {
        if (b.Length >= 2 && b[0] == 0xFF && b[1] == 0xFE) return Encoding.Unicode.GetString(b, 2, b.Length - 2);
        if (b.Length >= 2 && b[0] == 0xFE && b[1] == 0xFF) return Encoding.BigEndianUnicode.GetString(b, 2, b.Length - 2);
        try
        {
            var s = new UTF8Encoding(false, true).GetString(b);
            return s.Length > 0 && s[0] == (char)0xFEFF ? s[1..] : s;
        }
        catch (DecoderFallbackException) { }
        return Encoding.GetEncoding(1258).GetString(b);
    }

    /// <summary>Giống textToChapters() trong app.</summary>
    public static List<Chapter> TextToChapters(string raw, AdFilter? filter = null, List<string>? removed = null)
    {
        var chapters = new List<Chapter>();
        Chapter? cur = null;
        foreach (var l0 in Regex.Split(raw.Replace("\r", ""), "\n+"))
        {
            var line = JsTrim(l0);
            if (line.Length == 0) continue;
            if (ChRe.IsMatch(line) && line.Length < 120)
            {
                cur = new Chapter(line, new List<string>());
                chapters.Add(cur);
            }
            else
            {
                if (filter != null && filter.IsAd(line)) { removed?.Add(line); continue; }
                if (cur == null) { cur = new Chapter("Mở đầu", new List<string>()); chapters.Add(cur); }
                cur.P.Add(line);
            }
        }
        var outp = new List<Chapter>();
        var solo = chapters.Count == 1 && chapters[0].T == "Mở đầu";
        foreach (var c in chapters.Where(c => c.P.Count > 0))
        {
            if (c.P.Count <= 150) { outp.Add(c); continue; }
            for (int i = 0; i < c.P.Count; i += 120)
            {
                var n = i / 120 + 1;
                outp.Add(new Chapter(solo ? "Phần " + n : c.T + " (phần " + n + ")", c.P.GetRange(i, Math.Min(120, c.P.Count - i))));
            }
        }
        if (outp.Count == 1 && outp[0].T == "Mở đầu") outp[0] = outp[0] with { T = "Chương 1" };
        return outp;
    }

    static readonly Regex Block = new("^(P|DIV|H[1-6]|LI|BLOCKQUOTE|PRE|TD|TR|SECTION|ARTICLE|BR|HR|UL|OL|TABLE|DD|DT|HEADER|FOOTER)$");
    static readonly Regex Skip = new("^(SCRIPT|STYLE|NAV|ASIDE|HEAD|TITLE)$");

    /// <summary>Giống htmlLines(): mỗi khối chữ thành một dòng.</summary>
    public static List<string> HtmlLines(HtmlDocument doc)
    {
        var root = doc.DocumentNode;
        var body = root.Descendants("body").FirstOrDefault() ?? root.Descendants().FirstOrDefault(n => n.NodeType == HtmlNodeType.Element);
        if (body == null) return new();
        var sb = new StringBuilder();
        void Walk(HtmlNode n)
        {
            foreach (var c in n.ChildNodes)
            {
                if (c.NodeType == HtmlNodeType.Text) sb.Append(Ws.Replace(HtmlEntity.DeEntitize(((HtmlTextNode)c).Text), " "));
                else if (c.NodeType == HtmlNodeType.Element)
                {
                    var tg = c.Name.ToUpperInvariant();
                    if (Skip.IsMatch(tg)) continue;
                    var bl = Block.IsMatch(tg);
                    if (bl) sb.Append('\n');
                    Walk(c);
                    if (bl) sb.Append('\n');
                }
            }
        }
        Walk(body);
        return sb.ToString().Split('\n').Select(x => JsTrim(Ws.Replace(x, " "))).Where(x => x.Length > 0).ToList();
    }

    static string TextOf(HtmlNode n) => HtmlEntity.DeEntitize(n.InnerText);

    /// <summary>Giống readEpub() trong app.</summary>
    public static Story ReadEpub(byte[] bytes, AdFilter? filter = null, Action<string>? progress = null)
    {
        var st = new Story();
        using var zip = new ZipArchive(new MemoryStream(bytes), ZipArchiveMode.Read);
        string Read(ZipArchiveEntry e) { using var r = new StreamReader(e.Open(), Encoding.UTF8, true); return r.ReadToEnd(); }
        ZipArchiveEntry? Entry(string p) => zip.GetEntry(p);

        var opfPath = "";
        var cont = Entry("META-INF/container.xml");
        if (cont != null)
        {
            var rf = XDocument.Parse(Read(cont)).Descendants().FirstOrDefault(x => x.Name.LocalName == "rootfile");
            opfPath = rf?.Attribute("full-path")?.Value ?? "";
        }
        if (opfPath.Length == 0 || Entry(opfPath) == null)
        {
            var f = zip.Entries.FirstOrDefault(e => e.FullName.EndsWith(".opf", StringComparison.OrdinalIgnoreCase))
                ?? throw new InvalidDataException("file .epub thiếu phần mục lục");
            opfPath = f.FullName;
        }
        var baseDir = opfPath.Contains('/') ? opfPath[..(opfPath.LastIndexOf('/') + 1)] : "";
        var opf = XDocument.Parse(Read(Entry(opfPath)!));
        var tEl = opf.Descendants().FirstOrDefault(x => x.Name.LocalName == "title");
        st.Title = tEl?.Value.Trim() ?? "";
        var creator = opf.Descendants().FirstOrDefault(x => x.Name.LocalName == "creator");
        st.By = creator?.Value.Trim() ?? "";

        var man = new Dictionary<string, string>();
        foreach (var it in opf.Descendants().Where(x => x.Name.LocalName == "item" && x.Parent?.Name.LocalName == "manifest"))
        {
            var id = it.Attribute("id")?.Value; var href = it.Attribute("href")?.Value;
            if (id != null && href != null) man[id] = href;
        }
        var refs = opf.Descendants().Where(x => x.Name.LocalName == "itemref" && x.Parent?.Name.LocalName == "spine").ToList();
        var baseUri = new Uri("https://x/" + baseDir);
        int n = 0, k = 0;
        foreach (var r in refs)
        {
            k++;
            if (k % 50 == 1) progress?.Invoke($"Đang đọc {(st.Title.Length > 0 ? st.Title : "truyện")}: {k} / {refs.Count} phần");
            var idref = r.Attribute("idref")?.Value;
            if (idref == null || !man.TryGetValue(idref, out var href)) continue;
            string path;
            try { path = Uri.UnescapeDataString(new Uri(baseUri, href).AbsolutePath[1..]); } catch { continue; }
            var f = Entry(path);
            if (f == null) continue;
            var doc = new HtmlDocument();
            doc.LoadHtml(Read(f));
            var h = doc.DocumentNode.Descendants().FirstOrDefault(x => x.Name is "h1" or "h2" or "h3");
            var lines = HtmlLines(doc);
            if (lines.Count == 0) continue;
            var t = h != null ? JsTrim(Ws.Replace(TextOf(h), " ")) : "";
            if (t.Length > 0 && lines[0] == t) lines = lines.Skip(1).ToList();
            if (lines.Count == 0) continue;
            n++;
            var parts = TextToChapters(string.Join("\n", lines));
            var nh = parts.Count(c => ChRe.IsMatch(c.T));
            if (nh > 1 || (nh == 1 && t.Length == 0))
            {
                foreach (var c in parts) st.Add(Filter(c, filter, st.Removed));
            }
            else
            {
                for (int i = 0; i < lines.Count; i += 120)
                {
                    var title = (t.Length > 0 ? t : "Phần " + n) + (lines.Count > 150 ? " (" + (i / 120 + 1) + ")" : "");
                    st.Add(Filter(new Chapter(title, lines.GetRange(i, Math.Min(120, lines.Count - i))), filter, st.Removed));
                }
            }
        }
        return st;
    }

    static Chapter Filter(Chapter c, AdFilter? f, List<string> removed)
    {
        if (f == null) return c;
        var keep = new List<string>(c.P.Count);
        foreach (var l in c.P) { if (f.IsAd(l)) removed.Add(l); else keep.Add(l); }
        return c with { P = keep };
    }
}
