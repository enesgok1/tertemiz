using Tertemiz.Core.Model;
using Tertemiz.Core.Safety;

namespace Tertemiz.Core.Scanning.Junk;

/// <summary>Bilinen bir gereksiz dosya kaynağı ve onu temizleme tarifi.</summary>
internal sealed record JunkRule
{
    public required string Id { get; init; }

    public required FindingCategory Category { get; init; }

    public required string Title { get; init; }

    /// <inheritdoc cref="Finding.About"/>
    public required string About { get; init; }

    /// <inheritdoc cref="Finding.Reason"/>
    public required string Reason { get; init; }

    /// <inheritdoc cref="Finding.Effect"/>
    public required string Effect { get; init; }

    public required IReadOnlyList<FolderSweep> Sweeps { get; init; }

    public RiskLevel Risk { get; init; } = RiskLevel.Safe;

    public string? Warning { get; init; }

    public bool Recommended { get; init; } = true;

    public bool RequiresAdmin { get; init; }

    /// <summary>Bu programlar açıkken temizlenmez. Uzantısız program adı: "chrome".</summary>
    public IReadOnlyList<string> BlockingProcesses { get; init; } = [];
}
