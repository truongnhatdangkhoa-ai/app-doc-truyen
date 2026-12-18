using System.IO.Compression;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace KhoTruyen.Core;

/// <summary>
/// Gói truyện để đẩy lên kho: gzip của các dòng JSON.
/// Dòng 1: {"v":1,"title":..,"by":..,"chapters":N}. Mỗi dòng sau là một chương {"t":..,"p":[..]}.
/// App trên điện thoại giải nén từng dòng và lưu từng chương, nên truyện dài vẫn nhẹ máy.
/// </summary>
public static class Package
{
    static readonly JsonSerializerOptions Js = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public static byte[] Build(Story st)
    {
        var ms = new MemoryStream();
        using (var gz = new GZipStream(ms, CompressionLevel.SmallestSize, true))
        using (var w = new StreamWriter(gz, new UTF8Encoding(false)) { NewLine = "\n" })
        {
            w.WriteLine(JsonSerializer.Serialize(new { v = 1, title = st.Title, by = st.By, chapters = st.Chapters.Count }, Js));
            foreach (var c in st.Chapters) w.WriteLine(JsonSerializer.Serialize(new { t = c.T, p = c.P }, Js));
        }
        return ms.ToArray();
    }

    /// <summary>Đọc lại gói (dùng để kiểm tra).</summary>
    public static Story Read(byte[] data)
    {
        using var gz = new GZipStream(new MemoryStream(data), CompressionMode.Decompress);
        using var r = new StreamReader(gz, Encoding.UTF8);
        var head = JsonNode.Parse(r.ReadLine() ?? throw new InvalidDataException("gói rỗng"))!;
        var st = new Story { Title = (string?)head["title"] ?? "", By = (string?)head["by"] ?? "" };
        string? line;
        while ((line = r.ReadLine()) != null)
        {
            if (line.Length == 0) continue;
            var c = JsonNode.Parse(line)!;
            st.Chapters.Add(new Chapter((string)c["t"]!, c["p"]!.AsArray().Select(x => (string)x!).ToList()));
        }
        return st;
    }

    /// <summary>Kiểm tra file .onnx.json có phải cấu hình giọng Piper (giống app).</summary>
    public static string CheckVoiceConfig(string json)
    {
        var cfg = JsonNode.Parse(json) as JsonObject ?? throw new InvalidDataException("file .json không đọc được");
        if (cfg["audio"] == null || cfg["phoneme_id_map"] == null) throw new InvalidDataException("file .json không phải cấu hình giọng Piper");
        var pt = (string?)cfg["phoneme_type"];
        if (pt != null && pt != "espeak") throw new InvalidDataException("kiểu tách âm " + pt + " chưa được hỗ trợ");
        return json;
    }

    /// <summary>Tên giọng dễ đọc từ tên file, vd "vi_VN-ngochuyen-medium.onnx" -> "ngochuyen".</summary>
    /// <summary>Tên gốc của file giọng, giống baseOf() trong app điện thoại:
    /// bỏ ".json", mọi ".onnx" ở cuối và " (1)" do trình duyệt thêm khi tải trùng tên.</summary>
    public static string VoiceBase(string fileName)
    {
        var n = Path.GetFileName(fileName);
        n = System.Text.RegularExpressions.Regex.Replace(n, @"\.json$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        n = System.Text.RegularExpressions.Regex.Replace(n, @"\s*\(\d+\)$", "");
        n = System.Text.RegularExpressions.Regex.Replace(n, @"(\.onnx)+$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        n = System.Text.RegularExpressions.Regex.Replace(n, @"\s*\(\d+\)$", "");
        return n.Trim().ToLowerInvariant();
    }

    /// <summary>Tìm file cấu hình .json của giọng: trong các file người dùng chọn cùng lúc,
    /// rồi ở thư mục chứa file .onnx. Trả về null nếu không thấy.</summary>
    public static string? FindVoiceConfig(string onnxPath, IReadOnlyList<string> picked)
    {
        var b = VoiceBase(onnxPath);
        var m = picked.FirstOrDefault(j => VoiceBase(j) == b);
        if (m != null) return m;
        foreach (var p in new[] { onnxPath + ".json", Path.ChangeExtension(onnxPath, ".json") })
            if (File.Exists(p)) return p;
        var dir = Path.GetDirectoryName(Path.GetFullPath(onnxPath));
        if (dir == null || !Directory.Exists(dir)) return null;
        return Directory.EnumerateFiles(dir, "*.json").Where(j => VoiceBase(j) == b).OrderBy(j => j.Length).FirstOrDefault();
    }

    public static string VoiceName(string onnxPath)
    {
        var n = Path.GetFileName(onnxPath);
        n = System.Text.RegularExpressions.Regex.Replace(n, @"\.json$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        n = System.Text.RegularExpressions.Regex.Replace(n, @"(\.onnx)+$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        n = System.Text.RegularExpressions.Regex.Replace(n, @"\s*\(\d+\)$", "");
        var m = System.Text.RegularExpressions.Regex.Match(n, @"^[a-z]{2}_[A-Z]{2}-(.+?)(-(x_low|low|medium|high))?$");
        if (m.Success) n = m.Groups[1].Value;
        return n.Replace('_', ' ').Trim();
    }
}
