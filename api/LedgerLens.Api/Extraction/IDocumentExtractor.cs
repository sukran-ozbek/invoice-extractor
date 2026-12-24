using LedgerLens.Api.Domain;

namespace LedgerLens.Api.Extraction;

public interface IDocumentExtractor
{
    /// <summary>"claude" or "demo", shown in the response so the UI can label the result.</summary>
    string Source { get; }

    Task<ExtractedDocument> ExtractAsync(IncomingFile file, CancellationToken cancellationToken);
}

/// <summary>The document could not be read. The message is safe to show to the user.</summary>
public class ExtractionException(string message, int statusCode = StatusCodes.Status502BadGateway, Exception? inner = null)
    : Exception(message, inner)
{
    public int StatusCode { get; } = statusCode;
}
