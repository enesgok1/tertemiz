namespace Tertemiz.Core.Model;

/// <summary>Bir dosyanın taramadaki hali. Silmeden hemen önce "hâlâ aynı dosya mı?" diye karşılaştırılır.</summary>
public sealed record FileStamp(string Path, long Length, DateTime WrittenUtc)
{
    /// <summary>Dosyanın şu anki hali. Yoksa ya da okunamıyorsa null.</summary>
    public static FileStamp? Read(string path)
    {
        try
        {
            var file = new FileInfo(path);
            return file.Exists ? new FileStamp(path, file.Length, WrittenAt(file)) : null;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public bool IsUnchanged() => Read(Path) == this;

    private static DateTime WrittenAt(FileInfo file)
    {
        try
        {
            return file.LastWriteTimeUtc;
        }
        catch (ArgumentOutOfRangeException)
        {
            // Bozuk tarih (9999'dan sonrası): hep aynı değer dönsün ki dosya yine karşılaştırılabilsin.
            return DateTime.MaxValue;
        }
    }
}
