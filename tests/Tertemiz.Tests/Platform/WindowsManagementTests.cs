using Tertemiz.Core.Platform;

namespace Tertemiz.Tests.Platform;

public sealed class WindowsManagementTests
{
    [Fact]
    public void Windows_ın_kendi_bilgisi_doğru_türde_okunur()
    {
        IReadOnlyList<ManagementRow>? rows = WindowsManagement.Query(
            @"root\cimv2", "SELECT Caption, LocalDateTime, TotalVisibleMemorySize, MUILanguages, Primary, ProductType FROM Win32_OperatingSystem");
        ManagementRow windows = Assert.Single(rows!);
        Assert.Contains("Windows", windows.Text("Caption"), StringComparison.Ordinal);
        Assert.InRange(windows.Time("LocalDateTime")!.Value, DateTime.Now.AddMinutes(-1), DateTime.Now.AddMinutes(1));
        Assert.True(windows.Number("TotalVisibleMemorySize") > 1_000_000, "KB cinsinden bellek");
        Assert.NotEmpty(windows.Texts("MUILanguages"));
        Assert.True(windows.Flag("Primary"));
        Assert.NotNull(windows.Number("ProductType"));
    }

    [Fact]
    public void Verilmeyen_bilgi_hiç_yok_sanılmaz()
    {
        Assert.Null(WindowsManagement.Query(@"root\TertemizDenemesi", "SELECT * FROM Yok"));
        Assert.Null(WindowsManagement.Query(@"root\cimv2", "SELECT * FROM TertemizDenemesi"));
        Assert.Empty(WindowsManagement.Query(@"root\cimv2", "SELECT Name FROM Win32_Service WHERE Name = 'TertemizDenemesi'")!);
    }

    [Theory]
    [InlineData("20261224152519.754000+000")]
    [InlineData("20261224182519.754000+180")]
    [InlineData("20261224102519.754000-300")]
    public void Tarih_yerel_saate_çevrilir(string text)
    {
        DateTime expected = new DateTime(2026, 12, 24, 15, 25, 19, 754, DateTimeKind.Utc).ToLocalTime();
        Assert.Equal(expected, Row(text).Time("Alan"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("20261224152519.754000")]
    [InlineData("********152519.754000+000")]
    [InlineData("00000000000000.000000:000")]
    public void Tarih_olmayan_alan_boş_döner(string? text) => Assert.Null(Row(text).Time("Alan"));

    [Fact]
    public void Olmayan_ve_başka_türdeki_alan_boş_döner()
    {
        ManagementRow row = Row("metin");
        Assert.Null(row.Text("Yok"));
        Assert.Null(row.Number("Alan"));
        Assert.Null(row.Flag("Alan"));
        Assert.Empty(row.Texts("Alan"));
        Assert.Empty(row.Numbers("Yok"));
        Assert.Equal([2, 5], new ManagementRow(new Dictionary<string, object?> { ["Alan"] = new object[] { 2, "5", "x" } }).Numbers("Alan"));
    }

    private static ManagementRow Row(string? value) => new(new Dictionary<string, object?> { ["Alan"] = value });
}
