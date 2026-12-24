using System.Globalization;
using System.Text.Json.Serialization;
using LedgerLens.Api.Domain;

namespace LedgerLens.Api.Extraction;

/// <summary>The JSON shape the model is asked to return (see <see cref="ExtractionPrompt.Schema"/>).
/// Dates arrive as strings and are checked in <see cref="ModelOutputNormalizer"/>.</summary>
public sealed class ModelOutput
{
    [JsonPropertyName("document_type")] public string? DocumentType { get; set; }
    [JsonPropertyName("vendor_name")] public string? VendorName { get; set; }
    [JsonPropertyName("vendor_tax_id")] public string? VendorTaxId { get; set; }
    [JsonPropertyName("vendor_address")] public string? VendorAddress { get; set; }
    [JsonPropertyName("customer_name")] public string? CustomerName { get; set; }
    [JsonPropertyName("document_number")] public string? DocumentNumber { get; set; }
    [JsonPropertyName("issue_date")] public string? IssueDate { get; set; }
    [JsonPropertyName("due_date")] public string? DueDate { get; set; }
    [JsonPropertyName("currency")] public string? Currency { get; set; }
    [JsonPropertyName("line_items")] public List<ModelLineItem>? LineItems { get; set; }
    [JsonPropertyName("subtotal")] public decimal? Subtotal { get; set; }
    [JsonPropertyName("tax_rate_percent")] public decimal? TaxRate { get; set; }
    [JsonPropertyName("tax_amount")] public decimal? TaxAmount { get; set; }
    [JsonPropertyName("total")] public decimal? Total { get; set; }
    [JsonPropertyName("payment_method")] public string? PaymentMethod { get; set; }
    [JsonPropertyName("confidence")] public Dictionary<string, double>? Confidence { get; set; }
    [JsonPropertyName("notes")] public List<string>? Notes { get; set; }
}

public sealed class ModelLineItem
{
    [JsonPropertyName("description")] public string? Description { get; set; }
    [JsonPropertyName("quantity")] public decimal? Quantity { get; set; }
    [JsonPropertyName("unit_price")] public decimal? UnitPrice { get; set; }
    [JsonPropertyName("amount")] public decimal? Amount { get; set; }
}

/// <summary>Turns the model's raw answer into a clean <see cref="ExtractedDocument"/>: trims
/// text, upper-cases the currency, rounds money to cents, maps confidence keys and drops
/// dates that aren't real dates (with a note, so the reviewer knows why the field is empty).</summary>
public static class ModelOutputNormalizer
{
    private static readonly Dictionary<string, string> ConfidenceKeys = new()
    {
        ["vendor_name"] = "vendorName",
        ["document_number"] = "documentNumber",
        ["issue_date"] = "issueDate",
        ["due_date"] = "dueDate",
        ["currency"] = "currency",
        ["subtotal"] = "subtotal",
        ["tax_amount"] = "taxAmount",
        ["total"] = "total",
    };

    public static ExtractedDocument Normalize(ModelOutput raw)
    {
        var notes = (raw.Notes ?? []).Select(n => n.Trim()).Where(n => n.Length > 0).ToList();

        var type = Text(raw.DocumentType)?.ToLowerInvariant();
        if (type is null || !DocumentTypes.All.Contains(type)) type = DocumentTypes.Other;

        var confidence = new Dictionary<string, double>();
        foreach (var (key, value) in raw.Confidence ?? [])
        {
            var name = ConfidenceKeys.GetValueOrDefault(key, key);
            if (ConfidenceFields.All.Contains(name)) confidence[name] = Math.Clamp(value, 0, 1);
        }

        return new ExtractedDocument
        {
            DocumentType = type,
            VendorName = Text(raw.VendorName),
            VendorTaxId = Text(raw.VendorTaxId),
            VendorAddress = Text(raw.VendorAddress),
            CustomerName = Text(raw.CustomerName),
            DocumentNumber = Text(raw.DocumentNumber),
            IssueDate = Date(raw.IssueDate, "document date", notes),
            DueDate = Date(raw.DueDate, "due date", notes),
            Currency = Text(raw.Currency)?.ToUpperInvariant(),
            LineItems = (raw.LineItems ?? [])
                .Where(l => Text(l.Description) is not null || l.Amount is not null)
                .Select(l => new LineItem
                {
                    Description = Text(l.Description) ?? "",
                    Quantity = l.Quantity,
                    UnitPrice = Money(l.UnitPrice, 4),
                    Amount = Money(l.Amount),
                })
                .ToList(),
            Subtotal = Money(raw.Subtotal),
            TaxRate = raw.TaxRate is { } r ? Math.Round(r, 3) : null,
            TaxAmount = Money(raw.TaxAmount),
            Total = Money(raw.Total),
            PaymentMethod = Text(raw.PaymentMethod),
            Confidence = confidence,
            Notes = notes,
        };
    }

    private static string? Text(string? value)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }

    private static decimal? Money(decimal? value, int decimals = 2) =>
        value is { } v ? Math.Round(v, decimals, MidpointRounding.AwayFromZero) : null;

    private static DateOnly? Date(string? value, string label, List<string> notes)
    {
        var text = Text(value);
        if (text is null) return null;
        if (DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            return date;
        notes.Add($"The {label} \"{text}\" could not be read as a date and was left empty.");
        return null;
    }
}
