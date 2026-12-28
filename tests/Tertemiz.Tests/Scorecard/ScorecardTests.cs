using System.Globalization;
using System.Text;
using Tertemiz.Core.Cleaning;
using Tertemiz.Core.Model;
using Tertemiz.Core.Platform;
using Tertemiz.Core.Scanning;
using Tertemiz.Core.Scanning.Broken;
using Tertemiz.Core.Scanning.Cheats;
using Tertemiz.Core.Scanning.Junk;
using Tertemiz.Core.Scanning.Leftovers;
using Tertemiz.Core.Scanning.Personal;
using Tertemiz.Tests.Cleaning;
using Tertemiz.Tests.Support;
using Xunit.Abstractions;

namespace Tertemiz.Tests.Scorecard;

/// <summary>
/// Başarı karnesi: ne olduğu önceden bilinen bir bilgisayarda programın neyi yakaladığını ve neyi yanlış önerdiğini
/// ölçer. Bütün bölümler gerçekteki gibi birlikte çalışır.
/// </summary>
public sealed class ScorecardTests : IDisposable
{
    private readonly Sandbox _pc = new();
    private readonly TestRegistry _registry = new();
    private readonly ITestOutputHelper _output;
    private readonly UsedPc _used;
    private readonly ScanResult _result;

    public ScorecardTests(ITestOutputHelper output)
    {
        _output = output;
        _used = new UsedPc(_pc);
        IScanner[] scanners =
        [
            new CheatScanner(_ => false), new LeftoverScanner(), new BrokenEntriesScanner(), new JunkScanner(), new OldDownloadsScanner(),
            new RecycleBinScanner(() => (0, 0)),
        ];
        _result = new ScanEngine(_pc.Paths, _pc.Guard, scanners).Run(Scans.Context(_pc, _used.Sources));
    }

    public void Dispose()
    {
        _registry.Dispose();
        _pc.Dispose();
    }

    [Fact]
    public void Her_kalıntı_bulunur_masum_hiçbir_şey_önerilmez()
    {
        var mistakes = new List<string>();
        foreach (Plant plant in _used.Plants)
        {
            Finding[] findings = [.. _result.Findings.Where(plant.IsRemovedBy)];
            Verdict actual = findings.Length == 0 ? Verdict.Untouched
                : findings.Any(finding => finding.Recommended) ? Verdict.Marked
                : Verdict.Offered;
            if (actual != plant.Expected)
            {
                string titles = findings.Length == 0 ? "öneri yok" : string.Join(", ", findings.Select(finding => finding.Title));
                mistakes.Add($"{plant.Group}: {plant.Name} → {actual}, beklenen {plant.Expected} ({titles})");
            }
        }

        mistakes.AddRange(_result.Findings
            .Where(finding => !_used.Plants.Any(plant => plant.Expected != Verdict.Untouched && plant.IsRemovedBy(finding)))
            .Select(finding => $"Beklenmeyen öneri: {finding.Title} ({finding.Location})"));

        _output.WriteLine(Summary());
        Assert.Empty(_result.FailedActivities);
        Assert.True(mistakes.Count == 0, $"{mistakes.Count} yanlış:\n{string.Join('\n', mistakes)}\n\n{Summary()}");
    }

    /// <summary>En kötü durum: kullanıcı bakmadan her şeyi seçip siler.</summary>
    [Fact]
    public void Önerilenlerin_hepsi_silinse_de_masum_dosyalar_yerinde_kalır()
    {
        // Sahte hizmet ve görevler gerçek Windows'ta aranmasın diye yalnızca dosyalar silinir.
        Finding[] files =
        [
            .. from finding in _result.Findings
               let targets = finding.Targets.Where(target => target is PathsTarget or SweepTarget).ToArray()
               where targets.Length > 0
               select finding with { Targets = targets },
        ];
        var engine = new CleanupEngine(
            _pc.Guard,
            new QuarantineStore(_pc.Paths, _pc.Guard, QuarantineStoreTests.TestGuard(_registry), isElevated: false),
            () => new RunningProcesses([], []),
            () => true,
            path =>
            {
                File.Delete(path);
                return 0;
            });

        CleanupReport report = engine.Run(CleanupPlan.Create(files, isElevated: true, (_, _) => RecycleBinFit.Fits));

        Assert.All(report.Outcomes, outcome => Assert.Equal(CleanupStatus.Done, outcome.Status));
        ILookup<bool, string> isResidue = _used.Plants.Where(plant => !plant.IsRecord)
            .ToLookup(plant => plant.Expected != Verdict.Untouched, plant => plant.Place);
        Assert.DoesNotContain(isResidue[true], Path.Exists);
        Assert.All(isResidue[false], path => Assert.True(Path.Exists(path), path));
    }

    private string Summary()
    {
        var text = new StringBuilder("Başarı karnesi\n");
        foreach (IGrouping<string, Plant> group in _used.Plants.GroupBy(plant => plant.Group))
        {
            Plant[] residue = [.. group.Where(plant => plant.Expected != Verdict.Untouched)];
            Plant[] innocent = [.. group.Where(plant => plant.Expected == Verdict.Untouched)];
            text.Append(CultureInfo.InvariantCulture,
                $"{group.Key}: {residue.Count(IsOffered)}/{residue.Length} kalıntı bulundu, {innocent.Count(IsOffered)}/{innocent.Length} masum önerildi\n");
        }

        Plant[] all = [.. _used.Plants.Where(plant => plant.Expected != Verdict.Untouched)];
        Plant[] clean = [.. _used.Plants.Where(plant => plant.Expected == Verdict.Untouched)];
        return text.Append(CultureInfo.InvariantCulture,
            $"Toplam: {all.Count(IsOffered)}/{all.Length} kalıntı bulundu, {clean.Count(IsOffered)}/{clean.Length} masum önerildi").ToString();
    }

    private bool IsOffered(Plant plant) => _result.Findings.Any(plant.IsRemovedBy);
}
