using System.Buffers.Binary;
using System.Text;

namespace Tertemiz.Core.Scanning.Cheats;

/// <summary>
/// Kimliğini gizleyen program: adı rastgele, içi paketlenmiş. Hile yükleyicileri tanınmamak için her indirmede adını
/// değiştirir ve kendini VMProtect, Themida gibi araçlarla paketler.
/// </summary>
internal static class DisguisedProgram
{
    private static readonly string[] PackerSections =
        [".vmp0", ".vmp1", ".vmp2", ".themida", ".winlice", ".enigma1", ".enigma2", "UPX0", "UPX1", ".mpress1", ".aspack", ".petite"];

    /// <summary>Sürüm ve mimari ekleri de harf-rakam karışıktır; "7z2301x64" rastgele bir ad değildir.</summary>
    private static readonly string[] ArchitectureSuffixes = ["win64", "win32", "amd64", "arm64", "x64", "x86"];

    /// <summary>"XkJd92mNq", "a8f3k1x9dd": harf ve rakam türü sürekli değişen, sözcük içermeyen ad.</summary>
    public static bool HasRandomName(string name)
    {
        if (Array.Find(ArchitectureSuffixes, suffix => name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)) is { } found)
        {
            name = name[..^found.Length];
        }

        const int Shortest = 8;
        const double SwitchRatio = 0.4;
        if (name.Length < Shortest || !name.All(char.IsAsciiLetterOrDigit))
        {
            return false;
        }

        int switches = name.Zip(name.Skip(1)).Count(pair => Kind(pair.First) != Kind(pair.Second));
        return switches >= name.Length * SwitchRatio;
    }

    private static int Kind(char letter) => char.IsAsciiDigit(letter) ? 0 : char.IsAsciiLetterUpper(letter) ? 1 : 2;

    /// <summary>Programın bölüm adlarına bakar. Dosya yalnızca okunur, çalıştırılmaz.</summary>
    public static bool IsPacked(string path)
    {
        const int HeaderSize = 4096;
        const int PeOffsetField = 0x3C;
        const int FileHeaderSize = 24;
        const int SectionSize = 40;
        const int NameSize = 8;

        byte[] header = new byte[HeaderSize];
        int length;
        try
        {
            using FileStream file = File.OpenRead(path);
            length = file.ReadAtLeast(header, HeaderSize, throwOnEndOfStream: false);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return false;
        }

        ReadOnlySpan<byte> data = header.AsSpan(0, length);
        if (length < PeOffsetField + 4 || !data.StartsWith("MZ"u8))
        {
            return false;
        }

        int pe = BinaryPrimitives.ReadInt32LittleEndian(data[PeOffsetField..]);
        if (pe < 0 || pe > length - FileHeaderSize || !data[pe..].StartsWith("PE\0\0"u8))
        {
            return false;
        }

        int sections = BinaryPrimitives.ReadUInt16LittleEndian(data[(pe + 6)..]);
        int table = pe + FileHeaderSize + BinaryPrimitives.ReadUInt16LittleEndian(data[(pe + 20)..]);
        for (int i = 0; i < sections && table + (i * SectionSize) + NameSize <= length; i++)
        {
            string name = Encoding.ASCII.GetString(data.Slice(table + (i * SectionSize), NameSize)).TrimEnd('\0');
            if (PackerSections.Contains(name, StringComparer.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
