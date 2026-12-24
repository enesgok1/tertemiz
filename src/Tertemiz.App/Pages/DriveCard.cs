using Tertemiz.Core.Platform;
using Tertemiz.Core.Text;

namespace Tertemiz.App.Pages;

/// <summary>Ana sayfadaki disk doluluğu.</summary>
public sealed class DriveCard(DriveUsage drive)
{
    /// <summary>Bu orandan sonra Windows yavaşlamaya, güncellemeler yer bulamamaya başlar.</summary>
    private const double NearlyFull = 0.9;

    public string Name { get; } = string.IsNullOrWhiteSpace(drive.Label) ? $"Disk {drive.Name}" : $"{drive.Label} ({drive.Name})";

    public double Ratio { get; } = drive.UsedRatio;

    public string Text { get; } = $"{Format.Size(drive.FreeBytes)} boş / {Format.Size(drive.TotalBytes)}";

    public bool IsNearlyFull { get; } = drive.UsedRatio >= NearlyFull;

    /// <summary>Ekran okuyucunun çubuk için okuduğu.</summary>
    public string Announcement => $"{Name}, {Format.Percent(Ratio)} dolu, {Text}";
}
