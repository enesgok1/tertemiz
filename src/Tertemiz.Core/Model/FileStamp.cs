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
            return file.Exists ? new FileStamp(path, file.Length, file.LastWriteTimeUtc) : null;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public bool IsUnchanged() => Read(Path) == this;
}
