using System.Text;
using LedgerLens.Api.Extraction;

namespace LedgerLens.Tests.Unit;

public class FileSnifferTests
{
    [Theory]
    [InlineData(new byte[] { 0x25, 0x50, 0x44, 0x46, 0x2D, 0x31, 0x2E, 0x37 }, FileSniffer.Pdf)]
    [InlineData(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00 }, FileSniffer.Png)]
    [InlineData(new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0x00 }, FileSniffer.Jpeg)]
    public void Detects_supported_types_from_their_first_bytes(byte[] data, string expected)
    {
        Assert.Equal(expected, FileSniffer.Detect(data));
    }

    [Fact]
    public void Detects_webp()
    {
        var data = Encoding.ASCII.GetBytes("RIFF\0\0\0\0WEBPVP8 ");
        Assert.Equal(FileSniffer.Webp, FileSniffer.Detect(data));
    }

    [Theory]
    [InlineData("<html><body>invoice</body></html>")]
    [InlineData("GIF89a")]
    [InlineData("")]
    public void Rejects_anything_else(string text)
    {
        Assert.Null(FileSniffer.Detect(Encoding.ASCII.GetBytes(text)));
    }
}
