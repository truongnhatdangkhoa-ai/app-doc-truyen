using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace KhoTruyen.Core;

/// <summary>Cài đặt của app máy tính, lưu trong thư mục người dùng (không nằm trong kho mã).</summary>
public sealed class Settings
{
    public string Url { get; set; } = "";
    /// <summary>Mã quản lý. Trên Windows được khoá bằng tài khoản Windows (DPAPI) khi lưu.</summary>
    public string AdminKey { get; set; } = "";
    public bool FilterAds { get; set; } = true;
    public string AdPatterns { get; set; } = AdFilter.DefaultPatterns;

    sealed class Stored
    {
        public string Url { get; set; } = "";
        public string Key { get; set; } = "";
        public bool Protected { get; set; }
        public bool FilterAds { get; set; } = true;
        public string? AdPatterns { get; set; }
    }

    public static string DefaultPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "KhoTruyen", "caidat.json");

    public static Settings Load(string? path = null)
    {
        path ??= DefaultPath;
        try
        {
            if (!File.Exists(path)) return new Settings();
            var s = JsonSerializer.Deserialize<Stored>(File.ReadAllText(path)) ?? new Stored();
            var key = s.Key;
            if (s.Protected && OperatingSystem.IsWindows() && key.Length > 0)
                key = Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(key), null, DataProtectionScope.CurrentUser));
            return new Settings { Url = s.Url, AdminKey = key, FilterAds = s.FilterAds, AdPatterns = s.AdPatterns ?? AdFilter.DefaultPatterns };
        }
        catch { return new Settings(); }
    }

    public void Save(string? path = null)
    {
        path ??= DefaultPath;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var s = new Stored { Url = Url, FilterAds = FilterAds, AdPatterns = AdPatterns };
        if (OperatingSystem.IsWindows() && AdminKey.Length > 0)
        {
            s.Key = Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(AdminKey), null, DataProtectionScope.CurrentUser));
            s.Protected = true;
        }
        else s.Key = AdminKey;
        File.WriteAllText(path, JsonSerializer.Serialize(s, new JsonSerializerOptions { WriteIndented = true }));
    }
}
