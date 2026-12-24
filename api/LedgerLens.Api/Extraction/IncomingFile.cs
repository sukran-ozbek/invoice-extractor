namespace LedgerLens.Api.Extraction;

/// <summary>A file to read, kept in memory only. Nothing is written to disk.</summary>
public sealed record IncomingFile(string FileName, string MediaType, byte[] Content);

/// <summary>Recognises the supported file types from their first bytes, not from the name
/// or the browser's content type, which a client can set to anything.</summary>
public static class FileSniffer
{
    public const string Pdf = "application/pdf";
    public const string Png = "image/png";
    public const string Jpeg = "image/jpeg";
    public const string Webp = "image/webp";

    public static readonly string[] Supported = [Pdf, Png, Jpeg, Webp];

    /// <returns>The media type, or null when the file is not a PDF, PNG, JPEG or WebP.</returns>
    public static string? Detect(ReadOnlySpan<byte> data)
    {
        if (data.StartsWith("%PDF-"u8)) return Pdf;
        if (data.StartsWith((byte[])[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A])) return Png;
        if (data.StartsWith((byte[])[0xFF, 0xD8, 0xFF])) return Jpeg;
        if (data.Length >= 12 && data[..4].SequenceEqual("RIFF"u8) && data[8..12].SequenceEqual("WEBP"u8)) return Webp;
        return null;
    }
}
