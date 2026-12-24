using Tertemiz.Core.Inventory;
using Tertemiz.Core.Model;
using Tertemiz.Core.Platform;

namespace Tertemiz.Core.Scanning;

/// <summary>Taramanın kullanıcı ayarlarından gelen eşikleri.</summary>
public sealed record ScanOptions
{
    /// <summary>Bir klasörün "eski kalıntı" sayılması için kaç gündür dokunulmamış olması gerektiği.</summary>
    public int LeftoverAgeDays { get; init; } = 30;

    /// <summary>İndirilenler'deki kurulum dosyası kaç gün sonra önerilsin?</summary>
    public int DownloadAgeDays { get; init; } = 30;

    /// <summary>Kullanıcının "bir daha önerme" dediği bulgular.</summary>
    public IReadOnlySet<string> IgnoredKeys { get; init; } = new HashSet<string>();
}

/// <summary>Bir taramanın bütün tarayıcılara verilen bilgisi.</summary>
public sealed record ScanContext(KnownPaths Paths, SystemInventory Inventory, DateTime NowUtc, ScanOptions Options);

/// <summary>Bilgisayarın bir bölümünü inceleyip öneri üretir. Hiçbir şeyi değiştirmez.</summary>
public interface IScanner
{
    /// <summary>İlerleme ekranında görünen iş, ör. "Hile kalıntıları aranıyor".</summary>
    string Activity { get; }

    IEnumerable<Finding> Scan(ScanContext context, CancellationToken cancellation);
}
