using LedgerLens.Api.Domain;
using LedgerLens.Api.Export;
using LedgerLens.Api.Extraction;
using LedgerLens.Api.Infrastructure;
using LedgerLens.Api.Review;
using LedgerLens.Api.Samples;
using Microsoft.Extensions.Options;

namespace LedgerLens.Api.Endpoints;

public sealed record ExtractionResponse(
    string Source,
    string? FileName,
    ExtractedDocument Document,
    string Status,
    IReadOnlyList<ReviewIssue> Issues,
    int? RemainingToday);

public sealed record StatusResponse(
    string Mode,
    string? Model,
    int MaxFileSizeMb,
    int? DailyLimitPerVisitor,
    int? RemainingToday,
    IReadOnlyList<string> SupportedTypes);

public static class ApiEndpoints
{
    public const int MaxExportDocuments = 500;

    public static void MapApi(this WebApplication app)
    {
        var api = app.MapGroup("/api");

        api.MapGet("/status", (HttpContext http, IDocumentExtractor extractor, DailyQuota quota,
            IOptions<ExtractionOptions> options) =>
        {
            var live = extractor.Source != "demo";
            return new StatusResponse(
                live ? "live" : "demo",
                live ? options.Value.Model : null,
                options.Value.MaxFileSizeMb,
                live ? quota.PerVisitor : null,
                live ? quota.Remaining(Visitor(http)) : null,
                FileSniffer.Supported);
        });

        api.MapGet("/samples", (SampleLibrary samples) => samples.All);

        api.MapGet("/samples/{id}/file", (string id, SampleLibrary samples) =>
            samples.Find(id) is { } s
                ? Results.File(s.Content, s.Info.MediaType, s.Info.FileName)
                : Error(404, "Sample not found."));

        // Samples are always read from the prepared results, so trying them costs nothing.
        api.MapPost("/samples/{id}/extract", async (string id, SampleLibrary samples, DocumentChecker checker,
            CancellationToken ct) =>
        {
            if (samples.Find(id) is not { } sample) return Error(404, "Sample not found.");
            await Task.Delay(600, ct);
            return Results.Ok(Respond("demo", sample.Info.FileName, sample.Expected, checker, null));
        });

        api.MapPost("/extract", ExtractUpload).DisableAntiforgery();

        api.MapPost("/check", (ExtractedDocument document, DocumentChecker checker) =>
        {
            var result = checker.Check(document);
            return Results.Ok(new { status = result.Status, issues = result.Issues });
        });

        api.MapPost("/export", (ExportRequest request, string? format) =>
        {
            if (request.Documents is not { Count: > 0 } docs) return Error(400, "There is nothing to export yet.");
            if (docs.Count > MaxExportDocuments) return Error(400, $"Export at most {MaxExportDocuments} documents at a time.");

            var stamp = DateTime.UtcNow.ToString("yyyy-MM-dd");
            return format?.ToLowerInvariant() == "csv"
                ? Results.File(SpreadsheetExporter.ToCsv(docs), "text/csv; charset=utf-8", $"ledgerlens-{stamp}.csv")
                : Results.File(SpreadsheetExporter.ToXlsx(docs),
                    "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"ledgerlens-{stamp}.xlsx");
        });
    }

    private static async Task<IResult> ExtractUpload(
        HttpContext http, IFormFile? file, IDocumentExtractor extractor, DocumentChecker checker,
        DailyQuota quota, IOptions<ExtractionOptions> options, CancellationToken ct)
    {
        if (file is null || file.Length == 0) return Error(400, "Choose a PDF or an image to upload.");

        var maxBytes = options.Value.MaxFileSizeMb * 1024L * 1024L;
        if (file.Length > maxBytes) return Error(413, $"The file is larger than {options.Value.MaxFileSizeMb} MB.");

        byte[] content;
        using (var buffer = new MemoryStream((int)file.Length))
        {
            await file.CopyToAsync(buffer, ct);
            content = buffer.ToArray();
        }

        var mediaType = FileSniffer.Detect(content);
        if (mediaType is null) return Error(415, "Only PDF, PNG, JPEG and WebP files can be read.");

        var incoming = new IncomingFile(Path.GetFileName(file.FileName), mediaType, content);
        var live = extractor.Source != "demo";
        var visitor = Visitor(http);
        int? remaining = null;

        if (live)
        {
            var take = quota.TryTake(visitor);
            if (!take.Allowed)
            {
                return Error(429, take.HitLimit == QuotaLimit.Global
                    ? "The demo has reached today's total limit. Please try again tomorrow."
                    : "You've used today's free extractions. Please try again tomorrow.");
            }
            remaining = take.Remaining;
        }

        try
        {
            var document = await extractor.ExtractAsync(incoming, ct);
            return Results.Ok(Respond(extractor.Source, incoming.FileName, document, checker, remaining));
        }
        catch (ExtractionException ex)
        {
            // A failed read doesn't count against the visitor's limit.
            if (live) quota.Refund(visitor);
            return Error(ex.StatusCode, ex.Message);
        }
        catch (OperationCanceledException)
        {
            if (live) quota.Refund(visitor);
            throw;
        }
    }

    private static ExtractionResponse Respond(string source, string? fileName, ExtractedDocument doc,
        DocumentChecker checker, int? remaining)
    {
        var result = checker.Check(doc);
        return new ExtractionResponse(source, fileName, doc, result.Status, result.Issues, remaining);
    }

    /// <summary>The client's IP address. Behind a proxy this relies on UseForwardedHeaders.</summary>
    public static string Visitor(HttpContext http) => http.Connection.RemoteIpAddress?.ToString() ?? "unknown";

    private static IResult Error(int status, string message) => Results.Json(new { error = message }, statusCode: status);
}
