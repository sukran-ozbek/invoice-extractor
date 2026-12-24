using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using ClosedXML.Excel;
using LedgerLens.Api;
using LedgerLens.Api.Endpoints;

namespace LedgerLens.Tests.Integration;

public class ApiTests : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client;

    public ApiTests(ApiFactory factory) => _client = factory.CreateClient();

    [Fact]
    public async Task Status_reports_demo_mode_without_an_api_key()
    {
        var status = await _client.GetFromJsonAsync<StatusResponse>("/api/status", Json.Options);

        Assert.Equal("demo", status!.Mode);
        Assert.Null(status.Model);
        Assert.Null(status.RemainingToday);
        Assert.Contains("application/pdf", status.SupportedTypes);
    }

    [Fact]
    public async Task Lists_samples_and_serves_their_files()
    {
        var samples = await _client.GetFromJsonAsync<JsonElement>("/api/samples");
        Assert.Equal(4, samples.GetArrayLength());

        var response = await _client.GetAsync("/api/samples/studio-invoice/file");
        Assert.Equal("application/pdf", response.Content.Headers.ContentType!.MediaType);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync("/api/samples/nope/file")).StatusCode);
    }

    [Fact]
    public async Task Sample_extraction_returns_document_status_and_issues()
    {
        var response = await _client.PostAsync("/api/samples/hardware-receipt/extract", null);
        var result = await response.Content.ReadFromJsonAsync<ExtractionResponse>(Json.Options);

        Assert.Equal("demo", result!.Source);
        Assert.Equal("Northgate Hardware Depot", result.Document.VendorName);
        Assert.Equal("needs_review", result.Status);
        Assert.Contains(result.Issues, i => i.Code == "total_mismatch");
    }

    [Fact]
    public async Task Uploading_a_sample_in_demo_mode_works()
    {
        var sample = await _client.GetByteArrayAsync("/api/samples/cafe-receipt/file");

        var response = await _client.PostAsync("/api/extract", Upload(sample, "my-receipt.png"));
        var result = await response.Content.ReadFromJsonAsync<ExtractionResponse>(Json.Options);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("my-receipt.png", result!.FileName);
        Assert.Equal("ready", result.Status);
    }

    [Fact]
    public async Task Other_documents_are_refused_in_demo_mode_with_a_clear_message()
    {
        var response = await _client.PostAsync("/api/extract", Upload("%PDF-1.4 something else"u8.ToArray(), "x.pdf"));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Contains("sample documents", await ErrorOf(response));
    }

    [Fact]
    public async Task Unsupported_file_types_are_refused_by_content_not_name()
    {
        var response = await _client.PostAsync("/api/extract", Upload("<html>not a pdf</html>"u8.ToArray(), "invoice.pdf"));

        Assert.Equal(HttpStatusCode.UnsupportedMediaType, response.StatusCode);
    }

    [Fact]
    public async Task Files_over_the_size_limit_are_refused()
    {
        var big = new byte[5 * 1024 * 1024 + 10];
        "%PDF-"u8.CopyTo(big);

        var response = await _client.PostAsync("/api/extract", Upload(big, "big.pdf"));

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
    }

    [Fact]
    public async Task Missing_file_is_a_bad_request()
    {
        var response = await _client.PostAsync("/api/extract", new MultipartFormDataContent());
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Check_endpoint_revalidates_an_edited_document()
    {
        var edited = Docs.Valid() with { Total = 99m };

        var response = await _client.PostAsJsonAsync("/api/check", edited, Json.Options);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal("needs_review", body.GetProperty("status").GetString());
        Assert.Equal("total_mismatch", body.GetProperty("issues")[0].GetProperty("code").GetString());
        Assert.Equal("warning", body.GetProperty("issues")[0].GetProperty("severity").GetString());
    }

    [Fact]
    public async Task Exports_xlsx_and_csv()
    {
        var request = new { documents = new[] { new { fileName = "a.pdf", document = Docs.Valid() } } };

        var xlsx = await _client.PostAsJsonAsync("/api/export", request, Json.Options);
        Assert.Equal(HttpStatusCode.OK, xlsx.StatusCode);
        using (var workbook = new XLWorkbook(await xlsx.Content.ReadAsStreamAsync()))
            Assert.Equal("Example Supplies Ltd.", workbook.Worksheet("Documents").Cell(2, 3).GetString());

        var csv = await _client.PostAsJsonAsync("/api/export?format=csv", request, Json.Options);
        Assert.Equal("text/csv", csv.Content.Headers.ContentType!.MediaType);
        Assert.Contains("Example Supplies Ltd.", await csv.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Empty_export_is_a_bad_request()
    {
        var response = await _client.PostAsJsonAsync("/api/export", new { documents = Array.Empty<object>() });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Unknown_api_paths_return_json_404_not_the_app()
    {
        var response = await _client.GetAsync("/api/does-not-exist");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType!.MediaType);
    }

    internal static MultipartFormDataContent Upload(byte[] data, string name)
    {
        var file = new ByteArrayContent(data);
        file.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        return new MultipartFormDataContent { { file, "file", name } };
    }

    internal static async Task<string> ErrorOf(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("error").GetString()!;
}

public class LiveModeTests
{
    private static readonly byte[] Pdf = "%PDF-1.7 any invoice"u8.ToArray();

    [Fact]
    public async Task Live_mode_counts_extractions_and_stops_at_the_daily_limit()
    {
        var extractor = new FakeLiveExtractor();
        await using var factory = new ApiFactory { LiveExtractor = extractor, PerVisitorLimit = 2 };
        var client = factory.CreateClient();

        var first = await client.PostAsync("/api/extract", ApiTests.Upload(Pdf, "a.pdf"));
        var result = await first.Content.ReadFromJsonAsync<ExtractionResponse>(Json.Options);
        Assert.Equal("claude", result!.Source);
        Assert.Equal(1, result.RemainingToday);

        await client.PostAsync("/api/extract", ApiTests.Upload(Pdf, "b.pdf"));
        var third = await client.PostAsync("/api/extract", ApiTests.Upload(Pdf, "c.pdf"));

        Assert.Equal(HttpStatusCode.TooManyRequests, third.StatusCode);
        Assert.Contains("tomorrow", await ApiTests.ErrorOf(third));
        Assert.Equal(2, extractor.Calls);

        var status = await client.GetFromJsonAsync<StatusResponse>("/api/status", Json.Options);
        Assert.Equal("live", status!.Mode);
        Assert.Equal(0, status.RemainingToday);
    }

    [Fact]
    public async Task Failed_extractions_do_not_use_up_the_limit()
    {
        var extractor = new FakeLiveExtractor { Fail = true };
        await using var factory = new ApiFactory { LiveExtractor = extractor, PerVisitorLimit = 1 };
        var client = factory.CreateClient();

        var failed = await client.PostAsync("/api/extract", ApiTests.Upload(Pdf, "a.pdf"));
        Assert.Equal(HttpStatusCode.BadGateway, failed.StatusCode);

        extractor.Fail = false;
        var ok = await client.PostAsync("/api/extract", ApiTests.Upload(Pdf, "a.pdf"));
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
    }

    [Fact]
    public async Task Sample_extraction_never_uses_the_live_extractor_or_the_limit()
    {
        var extractor = new FakeLiveExtractor();
        await using var factory = new ApiFactory { LiveExtractor = extractor, PerVisitorLimit = 1 };
        var client = factory.CreateClient();

        for (var i = 0; i < 3; i++)
            Assert.Equal(HttpStatusCode.OK, (await client.PostAsync("/api/samples/studio-invoice/extract", null)).StatusCode);

        Assert.Equal(0, extractor.Calls);
    }
}
