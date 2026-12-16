using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace KhoTruyen.Core;

public sealed record KhoItem(string Id, string Kind, string Name, string By, long Size, int Parts, int Chapters, string Added);

public sealed class KhoException(string message) : Exception(message);

/// <summary>Nói chuyện với script Google Apps Script của kho.</summary>
public sealed class KhoClient : IDisposable
{
    public const int PartSize = 4 * 1024 * 1024;
    readonly HttpClient _http;
    public string Url { get; }
    public string Key { get; }

    public KhoClient(string url, string key, HttpMessageHandler? handler = null)
    {
        Url = url.Trim();
        Key = key.Trim();
        if (!Uri.TryCreate(Url, UriKind.Absolute, out var u) || (u.Scheme != "https" && u.Host != "127.0.0.1" && u.Host != "localhost"))
            throw new KhoException("Link script phải bắt đầu bằng https://");
        _http = new HttpClient(handler ?? new HttpClientHandler { AllowAutoRedirect = true }) { Timeout = TimeSpan.FromMinutes(5) };
    }

    public void Dispose() => _http.Dispose();

    async Task<JsonNode> Call(object body, CancellationToken ct)
    {
        var json = JsonSerializer.Serialize(body);
        using var content = new StringContent(json, Encoding.UTF8);
        content.Headers.ContentType = new MediaTypeHeaderValue("text/plain") { CharSet = "utf-8" };
        using var res = await _http.PostAsync(Url, content, ct);
        var text = await res.Content.ReadAsStringAsync(ct);
        return Parse(text, (int)res.StatusCode);
    }

    static JsonNode Parse(string text, int status)
    {
        JsonNode? n = null;
        try { n = JsonNode.Parse(text); } catch (JsonException) { }
        if (n == null)
        {
            if (text.Contains("<html", StringComparison.OrdinalIgnoreCase))
                throw new KhoException("Script trả về trang web thay vì dữ liệu. Hãy kiểm tra lại link (phải là link kết thúc bằng /exec) và chọn \"Ai có quyền truy cập: Bất kỳ ai\" khi triển khai.");
            throw new KhoException($"Script trả lời không đúng (mã {status})");
        }
        if ((bool?)n["ok"] != true) throw new KhoException((string?)n["error"] ?? "Script báo lỗi");
        return n;
    }

    public async Task<(bool Admin, List<KhoItem> Items)> ListAsync(CancellationToken ct = default)
    {
        var n = await Call(new { a = "list", k = Key }, ct);
        var items = n["items"]!.AsArray().Select(x => new KhoItem(
            (string)x!["id"]!, (string)x["kind"]!, (string)x["name"]!, (string?)x["by"] ?? "",
            (long)x["size"]!, (int)x["parts"]!, (int?)x["chapters"] ?? 0, (string?)x["added"] ?? "")).ToList();
        return ((bool?)n["admin"] == true, items);
    }

    public async Task<string> ReadKeyAsync(CancellationToken ct = default) => (string)(await Call(new { a = "readkey", k = Key }, ct))["readKey"]!;
    public async Task<string> NewReadKeyAsync(CancellationToken ct = default) => (string)(await Call(new { a = "newkey", k = Key }, ct))["readKey"]!;
    public async Task DeleteAsync(string id, CancellationToken ct = default) => await Call(new { a = "del", k = Key, id }, ct);

    public async Task<byte[]> DownloadPartAsync(string id, int i, CancellationToken ct = default)
    {
        using var res = await _http.GetAsync($"{Url}?a=part&k={Uri.EscapeDataString(Key)}&id={Uri.EscapeDataString(id)}&i={i}", ct);
        var n = Parse(await res.Content.ReadAsStringAsync(ct), (int)res.StatusCode);
        return Convert.FromBase64String((string)n["data"]!);
    }

    /// <summary>Đẩy một mục lên kho theo từng phần 4 MB. progress nhận (đã gửi, tổng).</summary>
    public async Task<string> UploadAsync(string kind, string name, string by, int chapters, string? info, byte[] data,
        IProgress<(long Done, long Total)>? progress = null, CancellationToken ct = default)
    {
        var sha = Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant();
        var id = (string)(await Call(new { a = "begin", k = Key, kind, name, by, chapters, info }, ct))["id"]!;
        var parts = (int)Math.Max(1, (data.LongLength + PartSize - 1) / PartSize);
        progress?.Report((0, data.LongLength));
        try
        {
            for (int i = 0; i < parts; i++)
            {
                var off = (long)i * PartSize;
                var len = (int)Math.Min(PartSize, data.LongLength - off);
                var b64 = Convert.ToBase64String(data, (int)off, len);
                for (int tryNo = 1; ; tryNo++)
                {
                    try { await Call(new { a = "put", k = Key, id, i, data = b64 }, ct); break; }
                    catch (Exception ex) when (tryNo < 4 && ex is not OperationCanceledException && ex is not KhoException { Message: "Sai mã" })
                    { await Task.Delay(1500 * tryNo, ct); }
                }
                progress?.Report((off + len, data.LongLength));
            }
            await Call(new { a = "finish", k = Key, id, parts, size = data.LongLength, sha256 = sha }, ct);
        }
        catch
        {
            try { await Call(new { a = "del", k = Key, id }, CancellationToken.None); } catch { }
            throw;
        }
        return id;
    }
}

/// <summary>Mã kết nối cho điện thoại: gộp link script và mã đọc thành một chuỗi để dán một lần.</summary>
public static class ConnectCode
{
    public static string Make(string url, string readKey)
    {
        var json = JsonSerializer.Serialize(new { u = url.Trim(), k = readKey.Trim() });
        return "KHO1." + Convert.ToBase64String(Encoding.UTF8.GetBytes(json)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    public static (string Url, string Key) Parse(string code)
    {
        code = code.Trim();
        if (!code.StartsWith("KHO1.")) throw new FormatException("mã kết nối không đúng");
        var b = code[5..].Replace('-', '+').Replace('_', '/');
        b = b.PadRight(b.Length + (4 - b.Length % 4) % 4, '=');
        var n = JsonNode.Parse(Encoding.UTF8.GetString(Convert.FromBase64String(b)))!;
        return ((string)n["u"]!, (string)n["k"]!);
    }
}
