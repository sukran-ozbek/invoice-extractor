using LedgerLens.Api.Extraction;
using LedgerLens.Api.Review;
using LedgerLens.Api.Samples;

namespace LedgerLens.Tests.Unit;

public class SampleLibraryTests
{
    private readonly SampleLibrary _samples = new();
    private readonly DocumentChecker _checker = new(TestClock.At(2026, 12, 24));

    [Fact]
    public void Every_sample_has_a_readable_file_and_an_expected_result()
    {
        Assert.Equal(4, _samples.All.Count);
        foreach (var info in _samples.All)
        {
            var sample = _samples.Find(info.Id)!;
            Assert.Equal(info.MediaType, FileSniffer.Detect(sample.Content));
            Assert.False(string.IsNullOrEmpty(sample.Expected.VendorName));
            Assert.Equal(sample, _samples.FindByContent(sample.Content));
        }
    }

    [Theory]
    [InlineData("studio-invoice")]
    [InlineData("yakamoz-fatura")]
    [InlineData("cafe-receipt")]
    public void Clean_samples_pass_every_check(string id)
    {
        Assert.Empty(_checker.Check(_samples.Find(id)!.Expected).Issues);
    }

    [Fact]
    public void Hardware_receipt_shows_the_review_flow()
    {
        var result = _checker.Check(_samples.Find("hardware-receipt")!.Expected);

        Assert.Equal("needs_review", result.Status);
        Assert.Contains(result.Issues, i => i.Code == "total_mismatch");
        Assert.Contains(result.Issues, i => i.Code == "low_confidence" && i.Field == "total");
    }

    [Fact]
    public async Task Demo_extractor_reads_samples_and_refuses_other_files()
    {
        var demo = new DemoDocumentExtractor(_samples, TimeSpan.Zero);
        var sample = _samples.Find("studio-invoice")!;

        var doc = await demo.ExtractAsync(new IncomingFile("x.pdf", FileSniffer.Pdf, sample.Content), default);
        Assert.Equal("BDS-2026-0147", doc.DocumentNumber);

        var ex = await Assert.ThrowsAsync<ExtractionException>(() =>
            demo.ExtractAsync(new IncomingFile("other.pdf", FileSniffer.Pdf, "%PDF-1.4 other"u8.ToArray()), default));
        Assert.Equal(422, ex.StatusCode);
        Assert.Contains("sample documents", ex.Message);
    }
}
