using Tertemiz.Core.Platform;

namespace Tertemiz.Core.Security;

/// <summary>Yakalanan tehdide ne olduğu.</summary>
public enum ThreatOutcome
{
    /// <summary>Dosyanın içindeki zararlı kısım temizlendi, dosya yerinde kaldı.</summary>
    Cleaned,

    Removed,

    /// <summary>Windows'un kendi karantinasında, Tertemiz'inkinde değil.</summary>
    Quarantined,

    Blocked,

    /// <summary>Kullanıcı ya da bir program izin verdi: Defender onu artık durdurmaz.</summary>
    Allowed,

    /// <summary>Windows işi bitirdiğini bildirmedi.</summary>
    Unfinished,
}

/// <summary>Microsoft Defender'ın bir kez yakaladığı tehdit.</summary>
/// <param name="Name">Microsoft'un verdiği ad: "Trojan:Win32/Wacatac.B!ml".</param>
/// <param name="Time">Yakalandığı an, yerel saatle. Windows tespitin ayrıntısını silmişse null.</param>
/// <param name="IsActive">Windows'a göre tehdit bilgisayarda hâlâ etkin. Aynı tehdit birkaç kez yakalandıysa yalnızca sonuncusunda.</param>
/// <param name="Files">Bulunduğu dosyalar. Çalışan bir komutta ya da kayıt defterinde yakalandıysa boş.</param>
/// <param name="Remaining">Bu dosyalardan aynı yerde hâlâ duranlar.</param>
public sealed record CaughtThreat(
    string Name, DateTime? Time, ThreatOutcome Outcome, bool IsActive, IReadOnlyList<string> Files, IReadOnlyList<string> Remaining)
{
    /// <summary>
    /// Adın başındaki türün Türkçesi. Türler Microsoft'un listesinden:
    /// https://learn.microsoft.com/en-us/defender-xdr/malware-naming
    /// </summary>
    public string Kind => Name.Split(':')[0] switch
    {
        "Adware" or "PUAAdvertising" or "PUAMarketing" => "Reklam yazılımı",
        "Backdoor" => "Bilgisayarı uzaktan yönetmeye yarayan yazılım",
        "Behavior" => "Şüpheli davranış",
        "BrowserModifier" => "Tarayıcı ayarlarını değiştiren yazılım",
        "Exploit" => "Güvenlik açığından yararlanan yazılım",
        "HackTool" or "VirTool" or "Constructor" => "Korsan araç (crack, hile, anahtar üretici)",
        "MonitoringTool" => "Gizlice izleme programı",
        "PUAMiner" => "Gizlice kripto para üreten yazılım",
        "PWS" => "Şifre çalan yazılım",
        "Ransom" => "Fidye yazılımı",
        "SettingsModifier" => "Windows ayarlarını değiştiren yazılım",
        "TrojanSpy" => "Casus yazılım",
        "Virus" => "Virüs",
        "Vulnerable" or "VulnerableDriver" => "Açığı bilinen sürücü ya da program",
        "Worm" => "Solucan (kendini yayan yazılım)",
        "App" or "Misleading" or "Program" or "SoftwareBundler" or "UwS" => "İstenmeyen program",
        var type when type.StartsWith("Trojan", StringComparison.Ordinal) => "Truva atı",
        var type when type.StartsWith("PUA", StringComparison.Ordinal) => "İstenmeyen program",
        var type when type.EndsWith("Tampering", StringComparison.Ordinal) => "Korumayı kapatmaya çalışan yazılım",
        _ => "Zararlı yazılım",
    };
}

/// <summary>Microsoft Defender'ın bu bilgisayarda yakaladıkları. Yalnızca okunur.</summary>
public static class ThreatHistory
{
    private const string DetectionTime = "InitialDetectionTime";

    /// <summary>En yenisi önde. Defender cevap vermiyorsa (kapalıysa ya da yerine başka program geçtiyse) null.</summary>
    public static IReadOnlyList<CaughtThreat>? Read()
    {
        const string Scope = @"root\Microsoft\Windows\Defender";
        return WindowsManagement.Query(Scope, "SELECT ThreatID, ThreatName, IsActive, Resources FROM MSFT_MpThreat") is { } threats
            && WindowsManagement.Query(Scope, $"SELECT ThreatID, {DetectionTime}, ThreatStatusID, Resources FROM MSFT_MpThreatDetection") is { } detections
                ? Combine(threats, detections)
                : null;
    }

    internal static IReadOnlyList<CaughtThreat> Combine(IReadOnlyList<ManagementRow> threats, IReadOnlyList<ManagementRow> detections)
    {
        var found = new List<CaughtThreat>();
        foreach (ManagementRow threat in threats)
        {
            string name = threat.Text("ThreatName") ?? "";
            bool isActive = threat.Flag("IsActive") == true;
            ManagementRow[] own =
            [
                .. detections.Where(detection => detection.Number("ThreatID") == threat.Number("ThreatID"))
                    .OrderByDescending(detection => detection.Time(DetectionTime)),
            ];
            found.AddRange(own.Select((detection, index) => Describe(name, isActive && index == 0, detection)));

            // Windows tespitin ayrıntısını silmiş olsa da hâlâ etkin görünen tehdit listeden düşmez.
            if (own.Length == 0 && isActive)
            {
                found.Add(Describe(name, isActive, threat));
            }
        }

        return [.. found.OrderByDescending(threat => threat.Time ?? DateTime.MaxValue)];
    }

    private static CaughtThreat Describe(string name, bool isActive, ManagementRow detection)
    {
        // https://learn.microsoft.com/en-us/previous-versions/windows/desktop/defender/msft-mpthreatdetection
        ThreatOutcome outcome = detection.Number("ThreatStatusID") switch
        {
            2 => ThreatOutcome.Cleaned,
            3 => ThreatOutcome.Quarantined,
            4 => ThreatOutcome.Removed,
            5 => ThreatOutcome.Allowed,
            6 => ThreatOutcome.Blocked,
            _ => ThreatOutcome.Unfinished,
        };
        string[] files = [.. detection.Texts("Resources").Select(FileOf).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase)];
        return new CaughtThreat(
            name, detection.Time(DetectionTime), outcome, isActive, files, [.. files.Where(file => LocalFile.Check(file) == Presence.Exists)]);
    }

    /// <summary>
    /// Defender'ın "tür:_yer" biçiminde yazdığı kaynaktan dosya yolu. İndirilen dosyada yolun ardından gelen adres (içinde kişisel
    /// bilgi olabilir) ve arşivin içindeki ad atılır.
    /// </summary>
    internal static string? FileOf(string resource)
    {
        string? path = ((string[])["file:_", "webfile:_", "containerfile:_"])
            .Where(kind => resource.StartsWith(kind, StringComparison.OrdinalIgnoreCase))
            .Select(kind => resource[kind.Length..])
            .FirstOrDefault();
        return path?.Split('|')[0].Split("->")[0];
    }
}
