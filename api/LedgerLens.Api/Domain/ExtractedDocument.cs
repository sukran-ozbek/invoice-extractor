namespace LedgerLens.Api.Domain;

/// <summary>The data read from one invoice or receipt. Every field can be empty: the
/// extractor leaves a value out rather than guessing it.</summary>
public sealed record ExtractedDocument
{
    /// <summary>"invoice", "receipt" or "other".</summary>
    public string DocumentType { get; init; } = "other";
    public string? VendorName { get; init; }
    public string? VendorTaxId { get; init; }
    public string? VendorAddress { get; init; }
    public string? CustomerName { get; init; }
    public string? DocumentNumber { get; init; }
    public DateOnly? IssueDate { get; init; }
    public DateOnly? DueDate { get; init; }
    /// <summary>ISO 4217 code such as USD, EUR or TRY.</summary>
    public string? Currency { get; init; }
    public List<LineItem> LineItems { get; init; } = [];
    public decimal? Subtotal { get; init; }
    /// <summary>Tax rate in percent, for example 20 for 20%.</summary>
    public decimal? TaxRate { get; init; }
    public decimal? TaxAmount { get; init; }
    public decimal? Total { get; init; }
    public string? PaymentMethod { get; init; }
    /// <summary>The extractor's confidence per field, 0 to 1. Fields missing here count as certain.</summary>
    public Dictionary<string, double> Confidence { get; init; } = [];
    /// <summary>Anything the extractor wants a person to know, such as an unreadable area.</summary>
    public List<string> Notes { get; init; } = [];
}

public sealed record LineItem
{
    public string Description { get; init; } = "";
    public decimal? Quantity { get; init; }
    public decimal? UnitPrice { get; init; }
    public decimal? Amount { get; init; }
}

public static class DocumentTypes
{
    public const string Invoice = "invoice";
    public const string Receipt = "receipt";
    public const string Other = "other";

    public static readonly string[] All = [Invoice, Receipt, Other];
}

/// <summary>The fields the extractor reports a confidence for.</summary>
public static class ConfidenceFields
{
    public static readonly string[] All =
        ["vendorName", "documentNumber", "issueDate", "dueDate", "currency", "subtotal", "taxAmount", "total"];
}
