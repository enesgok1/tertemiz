using Tertemiz.Core.Security;

namespace Tertemiz.Tests.Security;

public sealed class ProtectionReportTests
{
    private static readonly DateTime Now = new(2026, 12, 24, 12, 0, 0);

    private static readonly ProtectionState Healthy = new()
    {
        Antivirus = true,
        Firewall = true,
        TamperProtection = true,
        AccountControl = true,
        MemoryIntegrity = true,
        DriverSignatures = true,
        SecureBoot = true,
    };

    [Fact]
    public void Her_sey_aciksa_butun_satirlar_iyi_gorunur()
    {
        IReadOnlyList<ProtectionCheck> checks = ProtectionReport.Create(Healthy, Now);

        Assert.Equal(13, checks.Count);
        Assert.All(checks, check => Assert.Equal(ProtectionLevel.Good, check.Level));
    }

    [Fact]
    public void En_ciddi_sorun_en_ustte_durur()
    {
        IReadOnlyList<ProtectionCheck> checks = ProtectionReport.Create(Healthy with { AccountControl = false, MemoryIntegrity = false }, Now);

        Assert.Equal(ProtectionLevel.Danger, checks[0].Level);
        Assert.StartsWith("Kullanıcı Hesabı", checks[0].Title, StringComparison.Ordinal);
        Assert.Equal(ProtectionLevel.Attention, checks[1].Level);
    }

    [Fact]
    public void Uac_acik_ama_sormuyorsa_uyarir()
    {
        ProtectionCheck check = Find(Healthy with { AsksBeforeElevating = false }, "Kullanıcı Hesabı");

        Assert.Equal(ProtectionLevel.Attention, check.Level);
        Assert.Contains("sormuyor", check.Detail, StringComparison.Ordinal);
    }

    [Fact]
    public void Uac_acildi_ama_bilgisayar_yeniden_baslamadiysa_calisiyor_denmez()
    {
        ProtectionCheck check = Find(Healthy with { ElevatesSilently = true }, "Kullanıcı Hesabı");

        Assert.Equal(ProtectionLevel.Attention, check.Level);
        Assert.Contains("şu an çalışmıyor", check.Detail, StringComparison.Ordinal);
        Assert.Contains("yeniden başlat", check.Detail, StringComparison.Ordinal);
        Assert.Null(check.SettingsPage);
    }

    [Fact]
    public void Uac_kapaliysa_yeniden_baslatmak_yetmez_once_acilmasi_istenir()
    {
        ProtectionCheck check = Find(Healthy with { AccountControl = false, ElevatesSilently = true }, "Kullanıcı Hesabı");

        Assert.Equal(ProtectionLevel.Danger, check.Level);
        Assert.NotNull(check.SettingsPage);
    }

    [Fact]
    public void Test_kipinde_kapatma_komutu_verilir()
    {
        ProtectionCheck check = Find(Healthy with { DriverSignatures = false }, "Sürücü imza");

        Assert.Equal(ProtectionLevel.Danger, check.Level);
        Assert.Equal("bcdedit /set testsigning off", check.Command);
        Assert.Null(Find(Healthy, "Sürücü imza").Command);
    }

    [Fact]
    public void Bellek_butunlugu_acikken_surucu_listesi_zaten_uygulanir()
    {
        Assert.Equal(ProtectionLevel.Good, Find(Healthy with { DriverBlocklist = false }, "Açığı bilinen").Level);
        Assert.Equal(ProtectionLevel.Danger, Find(Healthy with { DriverBlocklist = false, MemoryIntegrity = false }, "Açığı bilinen").Level);
    }

    [Fact]
    public void Okunamayan_ayar_iyi_ya_da_kotu_gosterilmez()
    {
        ProtectionState unknown = Healthy with { Antivirus = null, MemoryIntegrity = null };

        Assert.Equal(ProtectionLevel.Unknown, Find(unknown, "Virüs koruması").Level);
        Assert.Equal(ProtectionLevel.Unknown, Find(unknown, "Bellek").Level);
    }

    [Fact]
    public void Bilgisayarda_olmayan_ozellik_hic_gosterilmez()
    {
        IReadOnlyList<ProtectionCheck> checks = ProtectionReport.Create(Healthy with { SecureBoot = null, TamperProtection = null }, Now);

        Assert.DoesNotContain(checks, check => check.Title is "Güvenli Önyükleme" or "Kurcalama koruması");
    }

    [Fact]
    public void Yonetici_degilse_tarama_disi_liste_bos_diye_gosterilmez()
    {
        ProtectionCheck check = Find(Healthy with { Exclusions = null }, "Virüs taramasının");

        Assert.Equal(ProtectionLevel.Unknown, check.Level);
        Assert.True(check.NeedsAdmin);
    }

    [Theory]
    [InlineData(ExclusionKind.Path, @"C:\", true)]
    [InlineData(ExclusionKind.Path, @"C:\*", true)]
    [InlineData(ExclusionKind.Path, @"C:\Windows", true)]
    [InlineData(ExclusionKind.Path, @"C:\Users\ali", true)]
    [InlineData(ExclusionKind.Path, @"C:\Users\ali\Downloads\", true)]
    [InlineData(ExclusionKind.Path, @"C:\Users\ali\AppData\Local\Temp", true)]
    [InlineData(ExclusionKind.Path, @"C:\Users\ali\source\repos", false)]
    [InlineData(ExclusionKind.Path, @"C:\Hile", false)]
    [InlineData(ExclusionKind.Extension, ".exe", true)]
    [InlineData(ExclusionKind.Extension, "dll", true)]
    [InlineData(ExclusionKind.Extension, "mp4", false)]
    [InlineData(ExclusionKind.Process, "devenv.exe", false)]
    public void Genis_tarama_disi_kayit_ayirt_edilir(ExclusionKind kind, string value, bool tooWide) =>
        Assert.Equal(tooWide, ProtectionReport.IsTooWide(new DefenderExclusion(kind, value)));

    [Fact]
    public void Tarama_disi_kayitlarda_en_tehlikelisi_basta_gelir()
    {
        ProtectionCheck check = Find(
            Healthy with
            {
                Exclusions = [new DefenderExclusion(ExclusionKind.Path, @"C:\Oyunlar\Mod"), new DefenderExclusion(ExclusionKind.Path, @"C:\")],
            },
            "Virüs taramasının");

        Assert.Equal(ProtectionLevel.Danger, check.Level);
        Assert.Equal(@"C:\", check.Exclusions[0].Value);
        Assert.StartsWith("2 kayıt var.", check.Detail, StringComparison.Ordinal);
    }

    [Fact]
    public void Kisa_duraklatma_sorun_sayilmaz_uzun_duraklatma_sayilir()
    {
        Assert.Equal(ProtectionLevel.Good, Find(Healthy with { UpdatesPausedUntil = Now.AddDays(7) }, "Windows güncel").Level);

        ProtectionCheck paused = Find(Healthy with { UpdatesPausedUntil = new DateTime(2099, 1, 1) }, "Windows güncel");
        Assert.Equal(ProtectionLevel.Attention, paused.Level);
        Assert.Contains("1 Ocak 2099", paused.Detail, StringComparison.Ordinal);
    }

    [Fact]
    public void Guncelleme_hizmeti_kapaliysa_acan_komut_verilir()
    {
        ProtectionCheck check = Find(Healthy with { DisabledUpdateServices = ["UsoSvc", "wuauserv"] }, "Windows güncel");

        Assert.Equal(ProtectionLevel.Attention, check.Level);
        Assert.Equal(
            "sc.exe config UsoSvc start= delayed-auto" + Environment.NewLine + "sc.exe config wuauserv start= demand",
            check.Command);
        Assert.Null(Find(Healthy, "Windows güncel").Command);
    }

    [Fact]
    public void Guncelleme_ilkeyle_kapatilmissa_soyler()
    {
        ProtectionCheck check = Find(Healthy with { UpdatesOffByPolicy = true }, "Windows güncel");

        Assert.Equal(ProtectionLevel.Attention, check.Level);
        Assert.Contains("ilke", check.Detail, StringComparison.Ordinal);
    }

    [Fact]
    public void Hosts_satirlari_onemine_gore_degerlendirilir()
    {
        var security = new HostsEntry(0, "0.0.0.0 update.microsoft.com", "0.0.0.0", ["update.microsoft.com"]);
        var redirect = new HostsEntry(1, "162.159.1.1 discord.com", "162.159.1.1", ["discord.com"]);
        var ad = new HostsEntry(2, "0.0.0.0 reklam.example", "0.0.0.0", ["reklam.example"]);

        Assert.Equal(ProtectionLevel.Good, Find(Healthy with { Hosts = [ad] }, "Adres").Level);
        Assert.Equal(ProtectionLevel.Attention, Find(Healthy with { Hosts = [ad, redirect] }, "Adres").Level);

        ProtectionCheck worst = Find(Healthy with { Hosts = [ad, redirect, security] }, "Adres");
        Assert.Equal(ProtectionLevel.Danger, worst.Level);
        Assert.Same(security, worst.Hosts[0]);
    }

    [Fact]
    public void Vekil_sunucu_adresiyle_gosterilir() =>
        Assert.Contains("127.0.0.1:8080", Find(Healthy with { Proxy = "127.0.0.1:8080" }, "Vekil").Detail, StringComparison.Ordinal);

    [Fact]
    public void Bu_bilgisayarin_ayarlari_hata_vermeden_okunur()
    {
        ProtectionState state = ProtectionState.Read(new HostsFile(Core.Platform.KnownPaths.ForThisComputer()));

        Assert.NotNull(state.DriverSignatures);
        Assert.NotNull(state.MemoryIntegrity);
        Assert.False(state.ElevatesSilently && !Core.Platform.KnownPaths.IsElevated);
        Assert.NotEmpty(ProtectionReport.Create(state, DateTime.Now));
    }

    private static ProtectionCheck Find(ProtectionState state, string titleStart) =>
        Assert.Single(ProtectionReport.Create(state, Now), check => check.Title.StartsWith(titleStart, StringComparison.Ordinal));
}
