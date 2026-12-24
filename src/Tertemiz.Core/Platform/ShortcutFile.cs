using System.Buffers.Binary;
using System.Text;

namespace Tertemiz.Core.Platform;

/// <summary>
/// Kısayol (.lnk) dosyasını okur. Windows'un kısayol bileşeni yerine doğrudan dosya biçimi (MS-SHLLINK) çözülür:
/// kayıp hedefi aramaya kalkmaz, ağa çıkmaz ve hiçbir şeyi değiştirmez.
/// </summary>
/// <param name="Target">Hedef dosya. Özel kabuk öğelerinde (Denetim Masası, Store uygulaması) null.</param>
/// <param name="IsAdvertised">Windows Installer'ın yönettiği kısayol: hedefi yalnızca simge dosyasını gösterebilir.</param>
public sealed record ShortcutFile(string? Target, string? Arguments, bool IsAdvertised)
{
    private const int HeaderSize = 0x4C;
    private const uint HasIdList = 1 << 0;
    private const uint HasLinkInfo = 1 << 1;
    private const uint HasName = 1 << 2;
    private const uint HasRelativePath = 1 << 3;
    private const uint HasWorkingDirectory = 1 << 4;
    private const uint HasArguments = 1 << 5;
    private const uint HasIconLocation = 1 << 6;
    private const uint IsUnicode = 1 << 7;
    private const uint HasDarwinId = 1 << 12;
    private const uint EnvironmentBlock = 0xA000_0001;
    private const int MaximumFileSize = 1024 * 1024;

    /// <summary>Windows'un eski (ANSI) metin kodlaması; Türkçe Windows'ta 1254.</summary>
    private static readonly Encoding Ansi = CodePagesEncodingProvider.Instance.GetEncoding(0) ?? Encoding.Latin1;

    /// <summary>Dosya okunamıyorsa ya da geçerli bir kısayol değilse null.</summary>
    public static ShortcutFile? Read(string path)
    {
        try
        {
            if (new FileInfo(path).Length > MaximumFileSize)
            {
                return null;
            }

            return Parse(File.ReadAllBytes(path));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentOutOfRangeException)
        {
            return null;
        }
    }

    private static ShortcutFile? Parse(ReadOnlySpan<byte> data)
    {
        if (data.Length < HeaderSize || ReadInt32(data) != HeaderSize)
        {
            return null;
        }

        uint flags = BinaryPrimitives.ReadUInt32LittleEndian(data[0x14..]);
        ReadOnlySpan<byte> rest = data[HeaderSize..];

        if ((flags & HasIdList) != 0)
        {
            rest = rest[(2 + BinaryPrimitives.ReadUInt16LittleEndian(rest))..];
        }

        string? localTarget = null;
        if ((flags & HasLinkInfo) != 0)
        {
            int size = ReadInt32(rest);
            localTarget = ReadLocalPath(rest[..size]);
            rest = rest[size..];
        }

        string? arguments = null;
        foreach (uint field in (uint[])[HasName, HasRelativePath, HasWorkingDirectory, HasArguments, HasIconLocation])
        {
            if ((flags & field) == 0)
            {
                continue;
            }

            int count = BinaryPrimitives.ReadUInt16LittleEndian(rest);
            int bytes = (flags & IsUnicode) != 0 ? count * 2 : count;
            ReadOnlySpan<byte> text = rest.Slice(2, bytes);
            if (field == HasArguments)
            {
                arguments = (flags & IsUnicode) != 0 ? Encoding.Unicode.GetString(text) : Ansi.GetString(text);
            }

            rest = rest[(2 + bytes)..];
        }

        // Ortam değişkenli hedef (%ProgramFiles%\...) varsa Windows önce onu kullanır. 32 bit bir kurulumun yazdığı değişken
        // 64 bit programda başka klasöre açıldığı için, o yol yoksa ve ikinci yol yerindeyse ikinci yol geçerlidir.
        string? environmentTarget = ReadEnvironmentTarget(rest);
        string? target = environmentTarget is null
            || (LocalFile.Check(environmentTarget) != Presence.Exists && LocalFile.Check(localTarget) == Presence.Exists)
                ? localTarget
                : environmentTarget;
        return new ShortcutFile(target, arguments, (flags & HasDarwinId) != 0);
    }

    private static string? ReadLocalPath(ReadOnlySpan<byte> info)
    {
        int headerSize = ReadInt32(info[4..]);
        int infoFlags = ReadInt32(info[8..]);
        const int HasLocalPath = 1;
        if ((infoFlags & HasLocalPath) == 0)
        {
            return null;
        }

        string basePath = ReadAnsi(info[ReadInt32(info[16..])..]);
        string suffix = ReadAnsi(info[ReadInt32(info[24..])..]);
        const int HeaderWithUnicode = 0x24;
        if (headerSize >= HeaderWithUnicode)
        {
            basePath = ReadUnicode(info[ReadInt32(info[28..])..]);
            suffix = ReadUnicode(info[ReadInt32(info[32..])..]);
        }

        string path = basePath + suffix;
        return path.Length > 0 ? path : null;
    }

    private static string? ReadEnvironmentTarget(ReadOnlySpan<byte> blocks)
    {
        const int UnicodeOffset = 8 + 260;
        while (blocks.Length >= 8)
        {
            int size = ReadInt32(blocks);
            if (size < 8 || size > blocks.Length)
            {
                return null;
            }

            if (BinaryPrimitives.ReadUInt32LittleEndian(blocks[4..]) == EnvironmentBlock && size > UnicodeOffset)
            {
                string raw = ReadUnicode(blocks[UnicodeOffset..size]);
                return raw.Length > 0 ? Environment.ExpandEnvironmentVariables(raw) : null;
            }

            blocks = blocks[size..];
        }

        return null;
    }

    private static int ReadInt32(ReadOnlySpan<byte> data) => BinaryPrimitives.ReadInt32LittleEndian(data);

    private static string ReadAnsi(ReadOnlySpan<byte> data)
    {
        int end = data.IndexOf((byte)0);
        return Ansi.GetString(end < 0 ? data : data[..end]);
    }

    private static string ReadUnicode(ReadOnlySpan<byte> data)
    {
        int length = 0;
        while (length + 1 < data.Length && (data[length] != 0 || data[length + 1] != 0))
        {
            length += 2;
        }

        return Encoding.Unicode.GetString(data[..length]);
    }
}
