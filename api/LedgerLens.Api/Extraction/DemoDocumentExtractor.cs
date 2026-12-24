using LedgerLens.Api.Domain;
using LedgerLens.Api.Samples;

namespace LedgerLens.Api.Extraction;

/// <summary>Demo mode: returns the prepared result for a sample document, with a short pause
/// so the UI behaves as it does with the real AI. Other files are refused with a clear message.</summary>
public sealed class DemoDocumentExtractor(SampleLibrary samples, TimeSpan? delay = null) : IDocumentExtractor
{
    private readonly TimeSpan _delay = delay ?? TimeSpan.FromMilliseconds(900);

    public string Source => "demo";

    public async Task<ExtractedDocument> ExtractAsync(IncomingFile file, CancellationToken cancellationToken)
    {
        var sample = samples.FindByContent(file.Content)
                     ?? throw new ExtractionException(
                         "This demo runs without an AI key, so it can only read the sample documents. " +
                         "Run it with your own ANTHROPIC_API_KEY to read any invoice or receipt.", 422);

        if (_delay > TimeSpan.Zero) await Task.Delay(_delay, cancellationToken);
        return sample.Expected;
    }
}
