using System.Text.RegularExpressions;

namespace KhoTruyen.Core;

/// <summary>
/// Bỏ những dòng quảng cáo thường gặp trong file truyện tải từ web
/// (link trang web, "đọc truyện tại...", "nguồn:"...). Mỗi dòng mẫu là một biểu thức
/// chính quy, không phân biệt hoa thường. Dòng dài hơn MaxLength thì giữ lại,
/// vì quảng cáo thường ngắn còn đoạn truyện thì dài.
/// </summary>
public sealed class AdFilter
{
    public const string DefaultPatterns =
        "https?://\n" +
        @"www\." + "\n" +
        @"\b[\w-]+\s?\.\s?(com|net|vn|org|info|xyz|club|io|me|co|top|online|site|tv)\b" + "\n" +
        @"(đọc|xem) (truyện|full|chương).{0,40}(tại|ở|trên)" + "\n" +
        @"(truyện|chương) (này )?(được )?(đăng|cập nhật|đăng tải) (tại|ở|trên|sớm nhất)" + "\n" +
        @"bạn đang đọc (truyện|chương)" + "\n" +
        @"^nguồn\s*:" + "\n" +
        @"^(converter|convert|editor|edit|beta|người dịch|dịch giả|biên tập)\s*:" + "\n";

    readonly List<Regex> _res = new();
    public int MaxLength { get; init; } = 200;

    public AdFilter(string patterns)
    {
        foreach (var raw in patterns.Replace("\r", "").Split('\n'))
        {
            var p = raw.Trim();
            if (p.Length == 0 || p.StartsWith('#')) continue;
            try { _res.Add(new Regex(p, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(200))); }
            catch (ArgumentException ex) { throw new ArgumentException($"Mẫu lọc sai: {p} ({ex.Message})"); }
        }
    }

    public bool IsAd(string line)
    {
        if (line.Length > MaxLength) return false;
        foreach (var r in _res)
        {
            try { if (r.IsMatch(line)) return true; } catch (RegexMatchTimeoutException) { }
        }
        return false;
    }
}
