using System.ComponentModel;
using System.Diagnostics;
using System.Numerics;

namespace Tertemiz.Core.Platform;

/// <summary>
/// Düşük öncelik: program işlemciyi ve diski yalnızca başkası kullanmıyorken kullanır, en çok iki mantıksal çekirdeği
/// meşgul eder. Hatırlatma taraması böyle çalışır; o sırada açık olan programlar yavaşlamaz. Kapatılınca eski hız geri gelir.
/// </summary>
/// <remarks>
/// Windows'un hazır arka plan kipi (PROCESS_MODE_BACKGROUND_BEGIN) bilerek kullanılmıyor: programın belleğini 32 MB ile
/// sınırladığı için aynı tarama işlemciyi en az iki kat fazla yoruyor (ölçüm, 24.12.2026: 14 saniye yerine 31-51 saniye).
/// </remarks>
public sealed class BackgroundMode : IDisposable
{
    private const int LowestDiskPriority = 0;
    private const int NormalDiskPriority = 2;
    private const int MostProcessors = 2;

    private readonly Process _self = Process.GetCurrentProcess();
    private readonly ProcessPriorityClass _priority;
    private readonly nint _processors;
    private bool _isLeft;

    public BackgroundMode()
    {
        _priority = _self.PriorityClass;
        _processors = _self.ProcessorAffinity;
        Apply(ProcessPriorityClass.Idle, LowestDiskPriority, LastOf(_processors));
    }

    public void Dispose()
    {
        if (_isLeft)
        {
            return;
        }

        _isLeft = true;
        Apply(_priority, NormalDiskPriority, _processors);
        _self.Dispose();
    }

    /// <summary>Sondaki iki mantıksal çekirdek. Karma işlemcilerde verimlilik çekirdekleri sondadır, oyunlar baştakileri kullanır.</summary>
    internal static nint LastOf(nint processors)
    {
        ulong left = unchecked((ulong)processors);
        ulong chosen = 0;
        for (int count = 0; count < MostProcessors && left != 0; count++)
        {
            ulong last = 1UL << BitOperations.Log2(left);
            chosen |= last;
            left &= ~last;
        }

        return unchecked((nint)chosen);
    }

    private void Apply(ProcessPriorityClass priority, int diskPriority, nint processors)
    {
        try
        {
            _self.PriorityClass = priority;
            _self.ProcessorAffinity = processors;
        }
        catch (Win32Exception)
        {
            // Windows izin vermediyse program normal hızda sürer.
        }

        _ = Win32.NtSetInformationProcess(_self.SafeHandle, Win32.ProcessIoPriority, in diskPriority, sizeof(int));
    }
}
