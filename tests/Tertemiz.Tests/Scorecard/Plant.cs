using Tertemiz.Core.Model;
using Tertemiz.Core.Safety;
using Tertemiz.Tests.Support;

namespace Tertemiz.Tests.Scorecard;

/// <summary>Deneme bilgisayarına konan bir şeye programın ne demesi gerektiği.</summary>
public enum Verdict
{
    /// <summary>Kalıntı olduğu kesin: önerilmeli ve işaretli gelmeli.</summary>
    Marked,

    /// <summary>Kalıntı ama kararı kullanıcı vermeli: önerilmeli, işaretsiz gelmeli.</summary>
    Offered,

    /// <summary>Kullanılıyor, kişisel ya da korunuyor: hiç önerilmemeli.</summary>
    Untouched,
}

/// <summary>Deneme bilgisayarına bilerek konan tek bir şey.</summary>
/// <param name="Place">Dosyanın yolu; kayıtlarda hizmetin, görevin ya da kaydın adı.</param>
public sealed record Plant(string Group, string Place, Verdict Expected, bool IsRecord = false)
{
    public string Name => IsRecord ? $"{Place} (kayıt)" : string.Join('\\', Place.Split('\\').TakeLast(4));

    /// <summary>Bu öneri seçilip silinseydi buradaki şey gider miydi?</summary>
    internal bool IsRemovedBy(Finding finding) => finding.Targets.Any(target => target switch
    {
        PathsTarget paths => !IsRecord && paths.Items.Any(item => PathGuard.IsSameOrInside(Place, item.Path)),
        SweepTarget sweeps => !IsRecord && sweeps.Sweeps.Any(measured => IsSwept(measured.Sweep)),
        ServiceTarget service => IsRecord && service.ServiceName == Place,
        ScheduledTaskTarget task => IsRecord && task.TaskPath == @"\" + Place,
        RegistryValueTarget value => IsRecord && value.ValueName == Place,
        RegistryKeyTarget key => IsRecord && key.KeyPath.EndsWith(@"\" + Place, StringComparison.Ordinal),
        _ => false,
    });

    private bool IsSwept(FolderSweep sweep)
    {
        var file = new FileInfo(Place);
        return file.Exists
            && PathGuard.IsSameOrInside(Place, sweep.Root)
            && sweep.Matches(file.Name, DirectoryWalker.NewestTimeUtc(file), file.Attributes, sweep.CutoffUtc(Sandbox.Now));
    }
}
