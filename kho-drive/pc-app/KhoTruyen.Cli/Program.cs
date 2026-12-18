// Công cụ dòng lệnh để thử: đọc truyện, đẩy lên kho, tải về.
using System.Text.Encodings.Web;
using System.Text.Json;
using KhoTruyen.Core;

var js = new JsonSerializerOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
switch (args.ElementAtOrDefault(0))
{
    case "doc": // doc <file> [loc]  -> in JSON {title, chapters:[{t,p}]}
    {
        var st = StoryReader.ReadFile(args[1], args.ElementAtOrDefault(2) == "loc" ? new AdFilter(AdFilter.DefaultPatterns) : null);
        Console.WriteLine(JsonSerializer.Serialize(new { title = st.Title, by = st.By, chapters = st.Chapters.Select(c => new { t = c.T, p = c.P }), removed = st.Removed }, js));
        break;
    }
    case "goi": // goi <file> <out>  -> ghi gói .gz
    {
        var st = StoryReader.ReadFile(args[1], new AdFilter(AdFilter.DefaultPatterns));
        File.WriteAllBytes(args[2], Package.Build(st));
        Console.WriteLine($"{st.Title}: {st.Chapters.Count} chương, bỏ {st.Removed.Count} dòng");
        break;
    }
    case "day": // day <url> <maQuanLy> <file truyện | file .onnx>
    {
        using var c = new KhoClient(args[1], args[2]);
        var f = args[3];
        var prog = new Progress<(long Done, long Total)>(p => Console.Error.WriteLine($"  {p.Done}/{p.Total}"));
        string id;
        if (f.EndsWith(".onnx", StringComparison.OrdinalIgnoreCase))
        {
            var cfg = Package.CheckVoiceConfig(File.ReadAllText(Package.FindVoiceConfig(f, Array.Empty<string>()) ?? throw new FileNotFoundException("thiếu file .onnx.json")));
            id = await c.UploadAsync("voice", Package.VoiceName(f), "", 0, cfg, File.ReadAllBytes(f), prog);
        }
        else
        {
            var st = StoryReader.ReadFile(f, new AdFilter(AdFilter.DefaultPatterns));
            id = await c.UploadAsync("story", st.Title, st.By, st.Chapters.Count, null, Package.Build(st), prog);
        }
        Console.WriteLine(id);
        break;
    }
    case "ds": // ds <url> <mã>
    {
        using var c = new KhoClient(args[1], args[2]);
        var (admin, items) = await c.ListAsync();
        Console.WriteLine(JsonSerializer.Serialize(new { admin, items }, js));
        break;
    }
    case "ma": // ma <url> <maQuanLy> -> mã kết nối cho điện thoại
    {
        using var c = new KhoClient(args[1], args[2]);
        Console.WriteLine(ConnectCode.Make(c.Url, await c.ReadKeyAsync()));
        break;
    }
    default:
        Console.WriteLine("Lệnh: doc | goi | day | ds | ma");
        break;
}
