using Tertemiz.Core.Scanning;
using Tertemiz.Core.Text;

namespace Tertemiz.Tests.Text;

public sealed class TextTests
{
    [Theory]
    [InlineData(0, "0 KB")]
    [InlineData(12, "1 KB")]
    [InlineData(1024, "1 KB")]
    [InlineData(1024 * 1024 - 1, "1 MB")]
    [InlineData(1536 * 1024, "1,5 MB")]
    [InlineData(150L * 1024 * 1024, "150 MB")]
    [InlineData(8_600_000_000, "8 GB")]
    [InlineData(9_000_000_000, "8,4 GB")]
    [InlineData(2_000_000_000_000, "1,8 TB")]
    public void Boyut_Türkçe_biçimde_yazılır(long bytes, string expected) => Assert.Equal(expected, Format.Size(bytes));

    [Theory]
    [InlineData(0, "bugün")]
    [InlineData(1, "dün")]
    [InlineData(5, "5 gün önce")]
    [InlineData(13, "1 hafta önce")]
    [InlineData(45, "1 ay önce")]
    [InlineData(364, "11 ay önce")]
    [InlineData(800, "2 yıl önce")]
    public void Geçen_süre_okunur_yazılır(int days, string expected)
    {
        var now = new DateTime(2026, 12, 24, 10, 0, 0);
        Assert.Equal(expected, Format.Ago(now.AddDays(-days), now));
    }

    [Fact]
    public void Sayı_yüzde_ve_tarih_Türkçe_yazılır()
    {
        Assert.Equal("1.285.227", Format.Number(1_285_227));
        Assert.Equal("%42", Format.Percent(0.42));
        Assert.Equal("2 Ağustos 2026", Format.Date(new DateTime(2026, 8, 2)));
        Assert.Equal("3 saat", Format.Duration(TimeSpan.FromMinutes(190)));
    }

    [Fact]
    public void Uzun_yol_ortadan_kısalır()
    {
        string shortened = Format.ShortenPath(@"C:\Users\deneme\AppData\Local\Çok Uzun Bir Klasör Adı\dosya.txt", 40);

        Assert.True(shortened.Length <= 40);
        Assert.StartsWith(@"C:\", shortened, StringComparison.Ordinal);
        Assert.EndsWith("dosya.txt", shortened, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Çok Yumuşak", "cok yumusak")]
    [InlineData("İSTANBUL ILIK", "istanbul ilik")]
    [InlineData("ığüşöç", "igusoc")]
    public void Türkçe_harfler_karşılaştırmada_düzleşir(string text, string expected) => Assert.Equal(expected, TextFold.Fold(text));

    [Theory]
    [InlineData("AimbotLoader_v2.exe", "aimbot loader v 2 exe")]
    [InlineData("DLLInjector", "dll injector")]
    [InlineData("cs2-hile menüsü", "cs 2 hile menusu")]
    public void Ad_sözcüklere_bölünür(string text, string expected) => Assert.Equal(expected, string.Join(' ', TextFold.Words(text)));

    [Fact]
    public void Konum_tek_satırda_özetlenir()
    {
        Assert.Equal(@"C:\a\b", LocationText.Describe([@"C:\a\b"]));
        Assert.Equal(@"C:\a (2 klasör)", LocationText.Describe([@"C:\a\b", @"C:\a\c\d"]));
        Assert.Equal(@"C:\a\b ve 1 klasör daha", LocationText.Describe([@"C:\a\b", @"D:\x"]));
        Assert.Equal(@"C:\a\b ve 2 klasör daha", LocationText.Describe([@"C:\a\b", @"C:\x", @"C:\y"]));
    }
}
