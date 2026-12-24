using System.Collections.Frozen;

namespace Tertemiz.Core.Files;

/// <summary>Dosyanın ne işe yaradığı; uzantısından anlaşılır.</summary>
public enum FileKind
{
    Video,
    Audio,
    Picture,
    Archive,
    Installer,
    DiskImage,
    VirtualDisk,
    AiModel,
    Backup,
    Other,
}

/// <summary>Uzantıdan dosya türü bulur.</summary>
public static class FileKinds
{
    private static readonly FrozenDictionary<string, FileKind> ByExtension = new Dictionary<FileKind, string>
    {
        [FileKind.Video] = "mp4 mkv avi mov wmv webm flv m4v ts m2ts mpg mpeg vob",
        [FileKind.Audio] = "wav flac mp3 aac ogg m4a wma aiff",
        [FileKind.Picture] = "psd psb raw cr2 cr3 nef arw dng tif tiff bmp png jpg jpeg heic gif webp",
        [FileKind.Archive] = "zip rar 7z tar gz tgz bz2 xz zst cab",
        [FileKind.Installer] = "exe msi msix msixbundle appx appxbundle",
        [FileKind.DiskImage] = "iso img nrg mdf wim esd",
        [FileKind.VirtualDisk] = "vhd vhdx vmdk vdi qcow2 vmem",
        [FileKind.AiModel] = "safetensors gguf ckpt pt pth onnx",
        [FileKind.Backup] = "bak old dmp mdmp tib vbk",
    }
    .SelectMany(pair => pair.Value.Split(' ').Select(extension => (Extension: "." + extension, Kind: pair.Key)))
    .ToFrozenDictionary(pair => pair.Extension, pair => pair.Kind, StringComparer.OrdinalIgnoreCase);

    public static FileKind Of(string path) => ByExtension.GetValueOrDefault(Path.GetExtension(path), FileKind.Other);

    /// <summary>Kullanıcıya görünen ad.</summary>
    public static string Name(FileKind kind) => kind switch
    {
        FileKind.Video => "Video",
        FileKind.Audio => "Ses",
        FileKind.Picture => "Resim",
        FileKind.Archive => "Arşiv",
        FileKind.Installer => "Program dosyası",
        FileKind.DiskImage => "Disk görüntüsü",
        FileKind.VirtualDisk => "Sanal disk",
        FileKind.AiModel => "Yapay zekâ modeli",
        FileKind.Backup => "Yedek ya da döküm",
        _ => "Diğer",
    };
}
