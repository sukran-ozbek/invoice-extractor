namespace LedgerLens.Api.Extraction;

public enum ExtractionMode
{
    /// <summary>Live when ANTHROPIC_API_KEY is set, otherwise demo.</summary>
    Auto,
    /// <summary>Only the sample documents can be read; no API calls.</summary>
    Demo,
    /// <summary>Every upload is read by Claude.</summary>
    Live,
}

public sealed class ExtractionOptions
{
    public const string Section = "Extraction";

    public ExtractionMode Mode { get; set; } = ExtractionMode.Auto;
    public string Model { get; set; } = "claude-opus-5-6";
    public int MaxFileSizeMb { get; set; } = 5;

    /// <summary>Live extractions per visitor per UTC day.</summary>
    public int DailyLimitPerVisitor { get; set; } = 10;

    /// <summary>Live extractions for the whole site per UTC day.</summary>
    public int DailyLimitGlobal { get; set; } = 100;

    public ExtractionMode ResolveMode(string? apiKey) => Mode switch
    {
        ExtractionMode.Auto => string.IsNullOrWhiteSpace(apiKey) ? ExtractionMode.Demo : ExtractionMode.Live,
        var m => m,
    };
}
