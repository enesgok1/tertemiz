using System.Text;
using Tertemiz.Core.Security;
using Tertemiz.Tests.Support;

namespace Tertemiz.Tests.Security;

public sealed class HostsFileTests : IDisposable
{
    private readonly Sandbox _pc = new();

    private string HostsPath => Path.Combine(_pc.Root, "hosts");

    private string Backups => Path.Combine(_pc.Root, "Yedek");

    public void Dispose() => _pc.Dispose();

    [Fact]
    public void Aciklama_ve_bilgisayarin_kendi_adi_gosterilmez()
    {
        HostsFile hosts = Create(
            "# Copyright (c) Microsoft",
            "#\t127.0.0.1       localhost",
            "127.0.0.1 localhost",
            "192.168.1.5 host.docker.internal",
            "",
            "bozuk satır",
            "0.0.0.0\tupdate.microsoft.com  www.update.microsoft.com # hile kurulumu");

        HostsEntry entry = Assert.Single(hosts.Read());

        Assert.Equal(["update.microsoft.com", "www.update.microsoft.com"], entry.Names);
        Assert.True(entry.Blocks);
        Assert.True(entry.TouchesSecurity);
    }

    [Theory]
    [InlineData("microsoft.com", true)]
    [InlineData("definitionupdates.microsoft.com", true)]
    [InlineData("notmicrosoft.com", false)]
    [InlineData("microsoft.com.example", false)]
    public void Guvenlik_adresi_ad_benzerligiyle_karistirilmaz(string name, bool security) =>
        Assert.Equal(security, new HostsEntry(0, "", "0.0.0.0", [name]).TouchesSecurity);

    [Fact]
    public void Kapatilan_satir_aciklamaya_cevrilir_ve_yedek_alinir()
    {
        HostsFile hosts = Create("# başlık", "0.0.0.0 update.microsoft.com", "1.2.3.4 example.com");
        byte[] original = File.ReadAllBytes(HostsPath);

        Assert.True(hosts.Disable(hosts.Read()[0], Sandbox.Now));

        Assert.Equal(["example.com"], Assert.Single(hosts.Read()).Names);
        Assert.Equal("# başlık\r\n# 0.0.0.0 update.microsoft.com\r\n1.2.3.4 example.com\r\n", File.ReadAllText(HostsPath));
        Assert.Equal(original, File.ReadAllBytes(Assert.Single(Directory.GetFiles(Backups))));
    }

    [Fact]
    public void Dosya_bu_arada_degistiyse_yanlis_satir_kapatilmaz()
    {
        HostsFile hosts = Create("0.0.0.0 update.microsoft.com");
        HostsEntry entry = hosts.Read()[0];
        File.WriteAllText(HostsPath, "1.2.3.4 example.com\r\n0.0.0.0 update.microsoft.com\r\n");

        Assert.False(hosts.Disable(entry, Sandbox.Now));
        Assert.Equal(2, hosts.Read().Count);
    }

    [Fact]
    public void Dosya_yoksa_bos_liste_doner() =>
        Assert.Empty(new HostsFile(Path.Combine(_pc.Root, "yok"), Backups).Read());

    private HostsFile Create(params string[] lines)
    {
        File.WriteAllText(HostsPath, string.Join("\r\n", lines) + "\r\n", new UTF8Encoding(false));
        return new HostsFile(HostsPath, Backups);
    }
}
