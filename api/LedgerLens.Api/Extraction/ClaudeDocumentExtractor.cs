using System.Text.Json;
using System.Text.RegularExpressions;
using Anthropic;
using Anthropic.Exceptions;
using Anthropic.Models.Beta.Messages;
using LedgerLens.Api.Domain;
using Microsoft.Extensions.Options;

namespace LedgerLens.Api.Extraction;

/// <summary>Reads a PDF or image with Claude's vision and structured outputs. The response is
/// constrained to <see cref="ExtractionPrompt.Schema"/>, so it always parses as JSON.</summary>
public sealed partial class ClaudeDocumentExtractor(
    AnthropicClient client,
    IOptions<ExtractionOptions> options,
    ILogger<ClaudeDocumentExtractor> logger) : IDocumentExtractor
{
    private const string FallbackBeta = "server-side-fallback-2026-07-01";

    public string Source => "claude";

    public async Task<ExtractedDocument> ExtractAsync(IncomingFile file, CancellationToken cancellationToken)
    {
        var model = options.Value.Model;

        // A response that breaks the schema is rare and a resend usually works, so try twice.
        for (var attempt = 1; ; attempt++)
        {
            BetaMessage response;
            try
            {
                response = await client.Beta.Messages.Create(BuildRequest(file, model), cancellationToken);
            }
            catch (AnthropicUnauthorizedException ex)
            {
                throw new ExtractionException(
                    "The server has no valid Claude API key. Set ANTHROPIC_API_KEY, or run in demo mode.", 503, ex);
            }
            catch (AnthropicRateLimitException ex)
            {
                throw new ExtractionException("The AI service is busy right now. Please try again in a minute.", 503, ex);
            }
            catch (AnthropicBadRequestException ex)
            {
                logger.LogWarning(ex, "Claude rejected the request for {FileName}", file.FileName);
                throw new ExtractionException(
                    "The AI service couldn't open this file. Try a clearer photo or a smaller PDF.", 422, ex);
            }
            catch (AnthropicServiceException ex)
            {
                logger.LogError(ex, "Claude request failed");
                throw new ExtractionException("The AI service returned an error. Please try again.", 502, ex);
            }

            switch (response.StopReason?.Raw())
            {
                case "refusal":
                    throw new ExtractionException("The AI declined to read this document.", 422);
                case "max_tokens":
                    throw new ExtractionException("The document has too many lines to read in one go.", 422);
                case "schema_enforcement_failed" when attempt < 2:
                    logger.LogInformation("Schema enforcement failed, retrying once");
                    continue;
                case "schema_enforcement_failed":
                    throw new ExtractionException("The AI answer came back in an unexpected format. Please try again.");
            }

            return Parse(response);
        }
    }

    internal static MessageCreateParams BuildRequest(IncomingFile file, string model)
    {
        var data = Convert.ToBase64String(file.Content);
        BetaContentBlockParam documentBlock = file.MediaType == FileSniffer.Pdf
            ? new BetaRequestDocumentBlock { Source = new BetaBase64PdfSource { Data = data } }
            : new BetaImageBlockParam
            {
                Source = new BetaBase64ImageSource { Data = data, MediaType = ImageMediaType(file.MediaType) },
            };

        var request = new MessageCreateParams
        {
            Model = model,
            MaxTokens = 16000,
            System = ExtractionPrompt.System,
            OutputConfig = new BetaOutputConfig
            {
                // Reading a document carefully is worth more than speed here.
                Effort = Effort.Medium,
                Format = new BetaJsonOutputFormat { Schema = ExtractionPrompt.Schema },
            },
            Messages =
            [
                new BetaUserMessageParam
                {
                    Content = new List<BetaContentBlockParam>
                    {
                        documentBlock,
                        new BetaTextBlockParam { Text = ExtractionPrompt.UserInstruction },
                    },
                },
            ],
        };

        // Newer models can re-serve a rare false-positive refusal on another model in the same call.
        return SupportsFallback(model)
            ? request with { Betas = [FallbackBeta], Fallbacks = new Default() }
            : request;
    }

    internal static bool SupportsFallback(string model) => FallbackModels().IsMatch(model);

    internal static ExtractedDocument Parse(BetaMessage response)
    {
        // The last text block holds the JSON; earlier blocks can be thinking or progress notes.
        var text = response.Content
            .Select(b => b.TryPickText(out var t) ? t.Text : null)
            .LastOrDefault(t => !string.IsNullOrWhiteSpace(t));
        if (text is null)
            throw new ExtractionException("The AI returned an empty answer. Please try again.");

        try
        {
            var raw = JsonSerializer.Deserialize<ModelOutput>(text)
                      ?? throw new ExtractionException("The AI returned an empty answer. Please try again.");
            return ModelOutputNormalizer.Normalize(raw);
        }
        catch (JsonException ex)
        {
            throw new ExtractionException("The AI answer came back in an unexpected format. Please try again.", 502, ex);
        }
    }

    private static MediaType ImageMediaType(string mediaType) => mediaType switch
    {
        FileSniffer.Png => MediaType.ImagePng,
        FileSniffer.Jpeg => MediaType.ImageJpeg,
        FileSniffer.Webp => MediaType.ImageWebP,
        _ => throw new ArgumentException($"Unsupported image type {mediaType}", nameof(mediaType)),
    };

    [GeneratedRegex("^claude-(opus-5|sonnet-5-[56]|fable-5)")]
    private static partial Regex FallbackModels();
}
