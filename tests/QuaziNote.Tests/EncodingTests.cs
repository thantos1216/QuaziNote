using System.Text;
using QuaziNote.Core;
using Xunit;

namespace QuaziNote.Tests;

/// <summary>
/// Encoding detection and writing, matching what Notepad reports in its status bar:
/// UTF-8, UTF-8 BOM, Unicode (UTF-16 LE), Unicode (Big Endian), Unicode (UTF-32) and ANSI.
/// </summary>
public class EncodingTests
{
    [Fact]
    public void Detects_utf8_without_bom()
    {
        // "ab" + U+00E9
        DecodedText decoded = TextEncodingService.Detect(new byte[] { 0x61, 0x62, 0xC3, 0xA9 });

        Assert.Equal(EncodingKind.Utf8, decoded.Encoding);
        Assert.False(decoded.HadBom);
        Assert.Equal("ab\u00E9", decoded.Text);
        Assert.Equal("UTF-8", decoded.EncodingLabel);
    }

    [Fact]
    public void Detects_utf8_with_bom()
    {
        byte[] bytes = [0xEF, 0xBB, 0xBF, 0x61];
        DecodedText decoded = TextEncodingService.Detect(bytes);

        Assert.Equal(EncodingKind.Utf8Bom, decoded.Encoding);
        Assert.True(decoded.HadBom);
        Assert.Equal("a", decoded.Text);
        Assert.Equal(EncodingLabels.Utf8Bom, decoded.EncodingLabel);
    }

    [Fact]
    public void Detects_utf16_little_endian()
    {
        byte[] bytes = [0xFF, 0xFE, 0x61, 0x00, 0x62, 0x00];
        DecodedText decoded = TextEncodingService.Detect(bytes);

        Assert.Equal(EncodingKind.Unicode, decoded.Encoding);
        Assert.True(decoded.HadBom);
        Assert.Equal("ab", decoded.Text);
        Assert.Equal(EncodingLabels.Unicode, decoded.EncodingLabel);
    }

    [Fact]
    public void Detects_utf16_big_endian()
    {
        byte[] bytes = [0xFE, 0xFF, 0x00, 0x61];
        DecodedText decoded = TextEncodingService.Detect(bytes);

        Assert.Equal(EncodingKind.UnicodeBigEndian, decoded.Encoding);
        Assert.Equal("a", decoded.Text);
    }

    [Fact]
    public void Detects_utf32_little_endian_before_utf16()
    {
        // FF FE is also the UTF-16 LE marker, so the four-byte prefix has to win.
        byte[] bytes = [0xFF, 0xFE, 0x00, 0x00, 0x61, 0x00, 0x00, 0x00];
        DecodedText decoded = TextEncodingService.Detect(bytes);

        Assert.Equal(EncodingKind.Utf32LittleEndian, decoded.Encoding);
        Assert.Equal("a", decoded.Text);
    }

    [Fact]
    public void Falls_back_to_ansi_for_invalid_utf8()
    {
        // 0xFF is never valid in UTF-8.
        byte[] bytes = [0x41, 0xFF, 0x42];
        DecodedText decoded = TextEncodingService.Detect(bytes);

        Assert.Equal(EncodingKind.Ansi, decoded.Encoding);
        Assert.False(decoded.HadBom);
    }

    [Fact]
    public void Falls_back_to_ansi_for_null_bearing_text_without_bom()
    {
        byte[] bytes = [0x61, 0x00, 0x62, 0x00];
        DecodedText decoded = TextEncodingService.Detect(bytes);

        Assert.Equal(EncodingKind.Ansi, decoded.Encoding);
    }

    [Fact]
    public void Writes_the_expected_byte_order_marks()
    {
        Assert.Equal(new byte[] { 0x61 }, TextEncodingService.Encode("a", EncodingKind.Utf8));
        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF, 0x61 }, TextEncodingService.Encode("a", EncodingKind.Utf8Bom));
        Assert.Equal(new byte[] { 0xFF, 0xFE, 0x61, 0x00 }, TextEncodingService.Encode("a", EncodingKind.Unicode));
        Assert.Equal(new byte[] { 0xFE, 0xFF, 0x00, 0x61 }, TextEncodingService.Encode("a", EncodingKind.UnicodeBigEndian));
        Assert.Equal(new byte[] { 0xFF, 0xFE, 0x00, 0x00, 0x61, 0x00, 0x00, 0x00 }, TextEncodingService.Encode("a", EncodingKind.Utf32LittleEndian));
    }

    [Theory]
    [InlineData(EncodingKind.Utf8)]
    [InlineData(EncodingKind.Utf8Bom)]
    [InlineData(EncodingKind.Unicode)]
    [InlineData(EncodingKind.UnicodeBigEndian)]
    [InlineData(EncodingKind.Utf32LittleEndian)]
    public void Round_trips_text_through_every_unicode_encoding(EncodingKind kind)
    {
        const string Text = "The quick brown fox \u2014 jumps \u00E9\u00E8 over the lazy dog \u65E5\u672C\u8A9E \u03B1\u03B2\u03B3";

        byte[] bytes = TextEncodingService.Encode(Text, kind);
        DecodedText decoded = TextEncodingService.Detect(bytes);

        Assert.Equal(Text, decoded.Text);
        Assert.Equal(EncodingLabels.Get(kind), decoded.EncodingLabel);
    }

    [Fact]
    public void Ansi_bytes_survive_an_ascii_round_trip()
    {
        byte[] bytes = TextEncodingService.Encode("plain ascii only", EncodingKind.Ansi);

        Assert.Equal(EncodingKind.Utf8, TextEncodingService.Detect(bytes).Encoding);
        Assert.False(TextEncodingService.Detect(bytes).HadBom);
        Assert.Equal("plain ascii only", TextEncodingService.Ansi.GetString(bytes));
    }

    [Fact]
    public void Save_as_offers_the_notepad_encoding_list()
    {
        Assert.Equal(new[] { EncodingKind.Utf8, EncodingKind.Utf8Bom, EncodingKind.Unicode, EncodingKind.Ansi },
            EncodingLabels.SaveAsOptions);
    }

    [Fact]
    public void Labels_parse_back_to_the_same_kind()
    {
        foreach (EncodingKind kind in Enum.GetValues<EncodingKind>())
        {
            Assert.Equal(kind, EncodingLabels.Parse(EncodingLabels.Get(kind)));
        }
    }

    [Fact]
    public void Resolve_returns_the_matching_dotnet_encoding()
    {
        Assert.Equal(UnicodeEncoding.UTF8.CodePage, TextEncodingService.Resolve(EncodingKind.Utf8).CodePage);
        Assert.Equal(Encoding.Unicode.CodePage, TextEncodingService.Resolve(EncodingKind.Unicode).CodePage);
        Assert.Equal(Encoding.BigEndianUnicode.CodePage, TextEncodingService.Resolve(EncodingKind.UnicodeBigEndian).CodePage);
    }

    [Fact]
    public void Empty_file_reads_as_empty_utf8()
    {
        DecodedText decoded = TextEncodingService.Detect(ReadOnlySpan<byte>.Empty);

        Assert.Equal(string.Empty, decoded.Text);
        Assert.Equal(EncodingKind.Utf8, decoded.Encoding);
        Assert.False(decoded.HadBom);
    }
}
