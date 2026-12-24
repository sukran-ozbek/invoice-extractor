using System.Globalization;
using LedgerLens.Api.Domain;

namespace LedgerLens.Api.Review;

/// <summary>
/// Checks an extracted document for gaps and for numbers that don't add up, so the review
/// screen can point a person at the fields worth a second look. The checks never change the
/// document: a person decides what is right.
/// </summary>
public sealed class DocumentChecker(TimeProvider clock)
{
    /// <summary>Rounding differences up to this amount are not reported.</summary>
    public const decimal Tolerance = 0.02m;

    /// <summary>Fields with a lower confidence than this are flagged for review.</summary>
    public const double ConfidenceThreshold = 0.75;

    public ReviewResult Check(ExtractedDocument doc)
    {
        var issues = new List<ReviewIssue>();
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);

        if (string.IsNullOrWhiteSpace(doc.VendorName))
            issues.Add(Error("vendorName", "missing_vendor", "The vendor name is missing."));
        if (doc.IssueDate is null)
            issues.Add(Error("issueDate", "missing_date", "The document date is missing."));
        if (doc.Total is null)
            issues.Add(Error("total", "missing_total", "The total amount is missing."));

        if (string.IsNullOrWhiteSpace(doc.Currency))
            issues.Add(Warning("currency", "missing_currency", "The currency is missing."));
        else if (!IsCurrencyCode(doc.Currency))
            issues.Add(Warning("currency", "invalid_currency", $"\"{doc.Currency}\" is not a three-letter currency code."));

        CheckDates(doc, today, issues);
        CheckLineItems(doc, issues);
        CheckTotals(doc, issues);
        CheckConfidence(doc, issues);

        return new ReviewResult(issues);
    }

    private static void CheckDates(ExtractedDocument doc, DateOnly today, List<ReviewIssue> issues)
    {
        if (doc.IssueDate is { } issued)
        {
            if (issued > today)
                issues.Add(Warning("issueDate", "future_date", "The document date is in the future."));
            else if (issued < today.AddYears(-10))
                issues.Add(Warning("issueDate", "old_date", "The document date is more than 10 years ago."));
        }

        if (doc.IssueDate is { } from && doc.DueDate is { } due && due < from)
            issues.Add(Warning("dueDate", "due_before_issue", "The due date is before the document date."));
    }

    private static void CheckLineItems(ExtractedDocument doc, List<ReviewIssue> issues)
    {
        for (var i = 0; i < doc.LineItems.Count; i++)
        {
            var item = doc.LineItems[i];
            if (item is { Quantity: { } qty, UnitPrice: { } price, Amount: { } amount }
                && Math.Abs(Math.Round(qty * price, 2) - amount) > Tolerance)
            {
                issues.Add(Warning($"lineItems[{i}].amount", "line_mismatch",
                    $"Line {i + 1}: {Num(qty)} × {Num(price)} is {Num(qty * price)}, not {Num(amount)}."));
            }
            if (item.Amount is null)
                issues.Add(Warning($"lineItems[{i}].amount", "line_missing_amount", $"Line {i + 1} has no amount."));
        }
    }

    private static void CheckTotals(ExtractedDocument doc, List<ReviewIssue> issues)
    {
        var amounts = doc.LineItems.Where(l => l.Amount is not null).Select(l => l.Amount!.Value).ToList();
        if (amounts.Count > 0 && amounts.Count == doc.LineItems.Count && doc.Subtotal is { } subtotal)
        {
            var sum = amounts.Sum();
            // Receipts often print prices with tax included, so the lines add up to the total instead.
            var matchesGrossTotal = doc.Total is { } gross && Math.Abs(sum - gross) <= Tolerance;
            if (Math.Abs(sum - subtotal) > Tolerance && !matchesGrossTotal)
                issues.Add(Warning("subtotal", "subtotal_mismatch",
                    $"The lines add up to {Num(sum)}, but the subtotal is {Num(subtotal)}."));
        }

        if (doc.Subtotal is { } net && doc.TaxAmount is { } tax && doc.Total is { } total)
        {
            if (Math.Abs(net + tax - total) > Tolerance)
                issues.Add(Warning("total", "total_mismatch",
                    $"Subtotal plus tax is {Num(net + tax)}, but the total is {Num(total)}."));

            if (doc.TaxRate is { } rate && net != 0)
            {
                var expected = Math.Round(net * rate / 100m, 2);
                // Allow one cent per line for per-line rounding.
                var allowed = Tolerance + 0.01m * Math.Max(1, doc.LineItems.Count);
                if (Math.Abs(expected - tax) > allowed)
                    issues.Add(Warning("taxAmount", "tax_mismatch",
                        $"{Num(rate)}% of {Num(net)} is {Num(expected)}, but the tax is {Num(tax)}."));
            }
        }

        if (doc.Total is < 0)
            issues.Add(Warning("total", "negative_total", "The total is negative. Is this a credit note or refund?"));
    }

    private static void CheckConfidence(ExtractedDocument doc, List<ReviewIssue> issues)
    {
        foreach (var field in ConfidenceFields.All)
        {
            if (doc.Confidence.TryGetValue(field, out var score) && score < ConfidenceThreshold)
                issues.Add(Warning(field, "low_confidence",
                    $"The AI was not sure about this value ({Math.Round(score * 100):0}% confident). Please compare it with the document."));
        }
    }

    private static bool IsCurrencyCode(string value) =>
        value.Length == 3 && value.All(c => c is >= 'A' and <= 'Z');

    private static string Num(decimal value) => value.ToString("0.00##", CultureInfo.InvariantCulture);

    private static ReviewIssue Error(string field, string code, string message) =>
        new(field, code, IssueSeverity.Error, message);

    private static ReviewIssue Warning(string field, string code, string message) =>
        new(field, code, IssueSeverity.Warning, message);
}
