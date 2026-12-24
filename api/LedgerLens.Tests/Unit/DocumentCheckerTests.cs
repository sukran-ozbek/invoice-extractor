using LedgerLens.Api.Domain;
using LedgerLens.Api.Review;

namespace LedgerLens.Tests.Unit;

public class DocumentCheckerTests
{
    private readonly DocumentChecker _checker = new(TestClock.At(2026, 12, 24));

    private ReviewResult Check(ExtractedDocument doc) => _checker.Check(doc);

    private static string[] Codes(ReviewResult result) => result.Issues.Select(i => i.Code).ToArray();

    [Fact]
    public void Consistent_document_is_ready()
    {
        var result = Check(Docs.Valid());

        Assert.Empty(result.Issues);
        Assert.Equal("ready", result.Status);
    }

    [Fact]
    public void Missing_vendor_date_and_total_are_errors()
    {
        var result = Check(Docs.Valid() with { VendorName = " ", IssueDate = null, Total = null });

        Assert.Equal("needs_review", result.Status);
        Assert.All(result.Issues.Where(i => i.Code.StartsWith("missing_") && i.Code != "missing_currency"),
            i => Assert.Equal(IssueSeverity.Error, i.Severity));
        Assert.Contains("missing_vendor", Codes(result));
        Assert.Contains("missing_date", Codes(result));
        Assert.Contains("missing_total", Codes(result));
    }

    [Theory]
    [InlineData(null, "missing_currency")]
    [InlineData("eur", "invalid_currency")]
    [InlineData("EURO", "invalid_currency")]
    public void Currency_must_be_a_three_letter_code(string? currency, string code)
    {
        Assert.Contains(code, Codes(Check(Docs.Valid() with { Currency = currency })));
    }

    [Fact]
    public void Totals_that_do_not_add_up_are_flagged_on_the_total()
    {
        var result = Check(Docs.Valid() with { Total = 122.00m });

        var issue = Assert.Single(result.Issues);
        Assert.Equal("total", issue.Field);
        Assert.Equal("total_mismatch", issue.Code);
        Assert.Contains("120.00", issue.Message);
    }

    [Fact]
    public void One_cent_rounding_differences_are_ignored()
    {
        Assert.Empty(Check(Docs.Valid() with { Total = 120.01m }).Issues);
    }

    [Fact]
    public void Lines_that_do_not_add_up_to_the_subtotal_are_flagged()
    {
        var doc = Docs.Valid() with { Subtotal = 90.00m, TaxAmount = 18.00m, Total = 108.00m };

        var issue = Assert.Single(Check(doc).Issues);
        Assert.Equal("subtotal_mismatch", issue.Code);
    }

    [Fact]
    public void Lines_with_tax_included_may_add_up_to_the_total_instead()
    {
        // A café receipt: prices include 10% VAT, the receipt prints the net amount separately.
        var doc = Docs.Valid() with
        {
            LineItems = [new LineItem { Description = "Coffee", Quantity = 2, UnitPrice = 3.30m, Amount = 6.60m }],
            Subtotal = 6.00m, TaxRate = 10, TaxAmount = 0.60m, Total = 6.60m,
        };

        Assert.Empty(Check(doc).Issues);
    }

    [Fact]
    public void Line_where_quantity_times_price_differs_from_amount_points_at_that_line()
    {
        var doc = Docs.Valid();
        doc.LineItems[1] = doc.LineItems[1] with { Quantity = 2 };

        var issue = Assert.Single(Check(doc).Issues);
        Assert.Equal("lineItems[1].amount", issue.Field);
        Assert.Equal("line_mismatch", issue.Code);
    }

    [Fact]
    public void Tax_that_does_not_match_the_printed_rate_is_flagged()
    {
        var doc = Docs.Valid() with { TaxRate = 18 };

        Assert.Equal(["tax_mismatch"], Codes(Check(doc)));
    }

    [Fact]
    public void Future_date_and_due_date_before_issue_are_warnings()
    {
        var doc = Docs.Valid() with { IssueDate = new DateOnly(2027, 2, 1), DueDate = new DateOnly(2027, 1, 1) };

        var codes = Codes(Check(doc));
        Assert.Contains("future_date", codes);
        Assert.Contains("due_before_issue", codes);
    }

    [Fact]
    public void Very_old_date_is_a_warning()
    {
        Assert.Equal(["old_date"], Codes(Check(Docs.Valid() with { IssueDate = new DateOnly(2014, 1, 5), DueDate = null })));
    }

    [Fact]
    public void Low_confidence_fields_are_flagged_by_name()
    {
        var doc = Docs.Valid() with { Confidence = new() { ["total"] = 0.6, ["vendorName"] = 0.95 } };

        var issue = Assert.Single(Check(doc).Issues);
        Assert.Equal(("total", "low_confidence"), (issue.Field, issue.Code));
        Assert.Contains("60%", issue.Message);
    }

    [Fact]
    public void Negative_total_asks_whether_it_is_a_credit_note()
    {
        var doc = Docs.Valid() with { LineItems = [], Subtotal = -100m, TaxAmount = -20m, Total = -120m };

        Assert.Equal(["negative_total"], Codes(Check(doc)));
    }
}
