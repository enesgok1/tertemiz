using Tertemiz.Core.Platform;
using Tertemiz.Core.Text;

namespace Tertemiz.App.Pages;

/// <summary>Şu an çalışan bir program ve bilgisayara yükü.</summary>
/// <param name="mostMemory">Listede en çok bellek kullananın belleği; çubuklar ona göre çizilir.</param>
public sealed class ProgramLoad(ProgramUsage program, long mostMemory)
{
    /// <summary>İşlemcinin bundan azını kullananın yüzdesi yazılmaz.</summary>
    private const double NotableCpu = 0.01;

    public string Name { get; } = program.Name;

    /// <summary>Windows'un parçasıysa bunu söyler ki kullanıcı kapatmaya uğraşmasın.</summary>
    public string? BadgeText { get; } = program.IsWindows ? "Windows" : null;

    public string Text { get; } = Format.Size(program.Memory)
        + (program.Cpu < NotableCpu ? "" : $" · işlemci {Format.Percent(program.Cpu)}");

    public double Share { get; } = mostMemory == 0 ? 0 : (double)program.Memory / mostMemory;
}
