using Tertemiz.Core.Platform;

namespace Tertemiz.Core.Space;

/// <summary>Bir diskin doluluğu ve zamanla değişimi.</summary>
/// <param name="Change">Karşılaştırılacak eski kayıt yoksa null.</param>
public sealed record DriveTrend(DriveUsage Usage, UsageChange? Change);

/// <summary>Harita çıkarmadan bilinenler.</summary>
public sealed record SpaceOverview(IReadOnlyList<DriveTrend> Drives, IReadOnlyList<DiskHealth> Disks, WindowsSpace Windows);

/// <summary>Yeni harita ve karşılaştırıldığı eski harita.</summary>
/// <param name="Before">İlk haritada null.</param>
public sealed record ComparedMap(SpaceMap Map, PastMap? Before);
