using System.Globalization;
using System.Text;

namespace QuaziNote.Core;

/// <summary>The encodings QuaziNote can read and write, matching Notepad's Save As list.</summary>
public enum EncodingKind
{
    Utf8,
    Utf8Bom,
    Unicode,           // UTF-16 little endian with BOM ("Unicode" in Notepad)
    UnicodeBigEndian,  // UTF-16 big endian with BOM
    Utf32LittleEndian, // read-only support, detected from BOM
    Ansi,
}

public sealed record DecodedText(string Text, EncodingKind Encoding, bool HadBom)
{
    public string EncodingLabel => EncodingLabels.Get(Encoding);
}

/// <summary>Labels shown in the status bar and Save As dialog.</summary>
public static class EncodingLabels
{
    public const string Utf8 = "UTF-8";
    public const string Utf8Bom = "UTF-8 BOM";
    public const string Unicode = "Unicode";
    public const string UnicodeBigEndian = "Unicode (Big Endian)";
    public const string Utf32LittleEndian = "Unicode (UTF-32)";
    public const string Ansi = "ANSI";

    public static string Get(EncodingKind kind) => kind switch
    {
        EncodingKind.Utf8 => Utf8,
        EncodingKind.Utf8Bom => Utf8Bom,
        EncodingKind.Unicode => Unicode,
        EncodingKind.UnicodeBigEndian => UnicodeBigEndian,
        EncodingKind.Utf32LittleEndian => Utf32LittleEndian,
        _ => Ansi,
    };

    /// <summary>Encodings offered in Save As, in Notepad's order.</summary>
    public static IReadOnlyList<EncodingKind> SaveAsOptions { get; } =
        new[] { EncodingKind.Utf8, EncodingKind.Utf8Bom, EncodingKind.Unicode, EncodingKind.Ansi };

    public static EncodingKind Parse(string label) => label switch
    {
        Utf8 => EncodingKind.Utf8,
        Utf8Bom => EncodingKind.Utf8Bom,
        Unicode => EncodingKind.Unicode,
        UnicodeBigEndian => EncodingKind.UnicodeBigEndian,
        Utf32LittleEndian => EncodingKind.Utf32LittleEndian,
        Ansi => EncodingKind.Ansi,
        _ => EncodingKind.Utf8,
    };
}

public static class TextEncodingService
{
    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
    private static readonly UTF8Encoding LenientUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: false);

    static TextEncodingService()
    {
        // Needed on .NET to resolve legacy ANSI code pages (Windows-1252 and friends).
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }

    /// <summary>The system ANSI code page (used for the "ANSI" option, like Notepad).</summary>
    public static Encoding Ansi
    {
        get
        {
            try
            {
                int cp = CultureInfo.CurrentCulture.TextInfo.ANSICodePage;
                if (cp > 0)
                {
                    return Encoding.GetEncoding(cp);
                }
            }
            catch
            {
                // Fall through to Latin-1 below.
            }

            return Encoding.Latin1;
        }
    }

    public static Encoding Resolve(EncodingKind kind) => kind switch
    {
        EncodingKind.Utf8 => LenientUtf8,
        EncodingKind.Utf8Bom => new UTF8Encoding(true),
        EncodingKind.Unicode => Encoding.Unicode,
        EncodingKind.UnicodeBigEndian => Encoding.BigEndianUnicode,
        EncodingKind.Utf32LittleEndian => Encoding.UTF32,
        _ => Ansi,
    };

    /// <summary>Detect the encoding of raw bytes exactly like Notepad does: BOM first, then strict UTF-8, then ANSI.</summary>
    public static DecodedText Detect(ReadOnlySpan<byte> bytes)
    {
        if (StartsWith(bytes, [0xEF, 0xBB, 0xBF]))
        {
            return new DecodedText(LenientUtf8.GetString(bytes[3..]), EncodingKind.Utf8Bom, true);
        }

        if (StartsWith(bytes, [0xFF, 0xFE, 0x00, 0x00]))
        {
            return new DecodedText(Encoding.UTF32.GetString(bytes[4..]), EncodingKind.Utf32LittleEndian, true);
        }

        if (StartsWith(bytes, [0x00, 0x00, 0xFE, 0xFF]))
        {
            return new DecodedText(Encoding.BigEndianUnicode.GetString(bytes[4..]), EncodingKind.UnicodeBigEndian, true);
        }

        if (StartsWith(bytes, [0xFF, 0xFE]))
        {
            return new DecodedText(Encoding.Unicode.GetString(bytes[2..]), EncodingKind.Unicode, true);
        }

        if (StartsWith(bytes, [0xFE, 0xFF]))
        {
            return new DecodedText(Encoding.BigEndianUnicode.GetString(bytes[2..]), EncodingKind.UnicodeBigEndian, true);
        }

        if (ContainsNullByte(bytes))
        {
            // Binary-ish payload with no BOM: keep the bytes intact so the file survives a round-trip.
            return new DecodedText(LenientUtf8.GetString(bytes), EncodingKind.Ansi, false);
        }

        try
        {
            return new DecodedText(StrictUtf8.GetString(bytes), EncodingKind.Utf8, false);
        }
        catch (DecoderFallbackException)
        {
            return new DecodedText(Ansi.GetString(bytes), EncodingKind.Ansi, false);
        }
    }

    /// <summary>Encode text for saving. UTF-8 without BOM is the Notepad default.</summary>
    public static byte[] Encode(string text, EncodingKind kind)
    {
        Encoding encoding = Resolve(kind);
        byte[] body = kind == EncodingKind.Utf8 ? StrictUtf8.GetBytes(text) : encoding.GetBytes(text);

        byte[] preamble = kind switch
        {
            EncodingKind.Utf8Bom => [0xEF, 0xBB, 0xBF],
            EncodingKind.Unicode => [0xFF, 0xFE],
            EncodingKind.Utf32LittleEndian => [0xFF, 0xFE, 0x00, 0x00],
            EncodingKind.UnicodeBigEndian => [0xFE, 0xFF],
            _ => [],
        };

        if (preamble.Length == 0)
        {
            return body;
        }

        byte[] result = new byte[preamble.Length + body.Length];
        preamble.CopyTo(result, 0);
        body.CopyTo(result, preamble.Length);
        return result;
    }

    private static bool StartsWith(ReadOnlySpan<byte> bytes, ReadOnlySpan<byte> prefix) =>
        bytes.Length >= prefix.Length && bytes[..prefix.Length].SequenceEqual(prefix);

    private static bool ContainsNullByte(ReadOnlySpan<byte> bytes) => bytes.Contains((byte)0);
}
