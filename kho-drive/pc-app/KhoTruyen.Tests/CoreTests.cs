using System.Text;
using KhoTruyen.Core;

namespace KhoTruyen.Tests;

public class CoreTests
{
    const string Txt = "Lời mở đầu\nChương 1: Bắt đầu\nDòng một.\nĐọc truyện full tại truyenabc.com\nDòng hai.\nChương 2\nDòng ba.\n";

    [Fact]
    public void ChiaChuongVaBoQuangCao()
    {
        var st = StoryReader.ReadTxt(Encoding.UTF8.GetBytes(Txt), new AdFilter(AdFilter.DefaultPatterns));
        Assert.Equal(3, st.Chapters.Count);
        Assert.Equal("Chương 1: Bắt đầu", st.Chapters[1].T);
        Assert.Equal(new[] { "Dòng một.", "Dòng hai." }, st.Chapters[1].P);
        Assert.Single(st.Removed);
    }

    [Fact]
    public void KhongLocThiGiuNguyen()
    {
        var st = StoryReader.ReadTxt(Encoding.UTF8.GetBytes(Txt));
        Assert.Equal(3, st.Chapters[1].P.Count);
    }

    [Fact]
    public void DocUtf16()
    {
        var b = Encoding.Unicode.GetPreamble().Concat(Encoding.Unicode.GetBytes(Txt)).ToArray();
        Assert.Equal(3, StoryReader.ReadTxt(b).Chapters.Count);
    }

    [Fact]
    public void DongGoiRoiDocLai()
    {
        var st = StoryReader.ReadTxt(Encoding.UTF8.GetBytes(Txt));
        st.Title = "Thử"; st.By = "Tác giả";
        var back = Package.Read(Package.Build(st));
        Assert.Equal("Thử", back.Title);
        Assert.Equal("Tác giả", back.By);
        Assert.Equal(st.Chapters.Count, back.Chapters.Count);
        Assert.Equal(st.Chapters[2].P, back.Chapters[2].P);
    }

    [Fact]
    public void MaKetNoi()
    {
        var code = ConnectCode.Make("https://script.google.com/macros/s/abc/exec", "ma-doc");
        Assert.StartsWith("KHO1.", code);
        var (u, k) = ConnectCode.Parse(code);
        Assert.Equal("https://script.google.com/macros/s/abc/exec", u);
        Assert.Equal("ma-doc", k);
    }

    [Fact]
    public void DongDaiKhongBiCoiLaQuangCao()
    {
        var f = new AdFilter(AdFilter.DefaultPatterns);
        Assert.True(f.IsAd("Nguồn: abc.net"));
        Assert.False(f.IsAd(new string('a', 210) + " truyenabc.com"));
        Assert.False(f.IsAd("Hắn bước vào sân, trời đã tối."));
    }
}

public class VoiceFileTests
{
    [Theory]
    [InlineData("ngochuyen.onnx", "ngochuyen")]
    [InlineData("ngochuyen.onnx.json", "ngochuyen")]
    [InlineData("ngochuyen.json", "ngochuyen")]
    [InlineData("voices_huyenngoc.onnx.onnx", "voices_huyenngoc")]
    [InlineData("voices_huyenngoc.onnx.json", "voices_huyenngoc")]
    [InlineData("ngochuyen (1).onnx", "ngochuyen")]
    [InlineData("ngochuyen.onnx (1).json", "ngochuyen")]
    [InlineData("NgocHuyen.ONNX", "ngochuyen")]
    public void TenGoc(string file, string expected) => Assert.Equal(expected, Package.VoiceBase(file));

    [Fact]
    public void TimCauHinhCanhFile()
    {
        var dir = Directory.CreateTempSubdirectory().FullName;
        try
        {
            var onnx = Path.Combine(dir, "voices_huyenngoc.onnx.onnx");
            File.WriteAllText(onnx, "x");
            Assert.Null(Package.FindVoiceConfig(onnx, Array.Empty<string>()));
            var cfg = Path.Combine(dir, "voices_huyenngoc.onnx (1).json");
            File.WriteAllText(cfg, "{}");
            Assert.Equal(cfg, Package.FindVoiceConfig(onnx, Array.Empty<string>()));
            Assert.Equal("/khac/voices_huyenngoc.json", Package.FindVoiceConfig(onnx, new[] { "/khac/voices_huyenngoc.json" }));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void TenGiong() => Assert.Equal("ngochuyen", Package.VoiceName("ngochuyen (1).onnx"));
}
