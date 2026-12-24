using System.Text.Json;
using LedgerLens.Api.Domain;
using LedgerLens.Api.Extraction;

namespace LedgerLens.Tests.Unit;

public class ModelOutputNormalizerTests
{
    private static ExtractedDocument FromJson(string json) =>
        ModelOutputNormalizer.Normalize(JsonSerializer.Deserialize<ModelOutput>(json)!);

    [Fact]
    public void Maps_snake_case_answer_to_document()
    {
        var doc = FromJson("""
            {
              "document_type": "invoice", "vendor_name": "  Example Co  ", "vendor_tax_id": null,
              "vendor_address": "", "customer_name": null, "document_number": "A-1",
              "issue_date": "2026-12-15", "due_date": null, "currency": "try",
              "line_items": [{ "description": "Hosting", "quantity": 1, "unit_price": 99.999, "amount": 100.005 }],
              "subtotal": 100.005, "tax_rate_percent": 20, "tax_amount": 20.001, "total": 120.006,
              "payment_method": null,
              "confidence": { "vendor_name": 0.9, "total": 1.4, "issue_date": 0.8, "document_number": 0.9,
                              "due_date": 0.5, "currency": 0.9, "subtotal": 0.9, "tax_amount": 0.9 },
              "notes": ["  ", "Stamp covers the address."]
            }
            """);

        Assert.Equal(DocumentTypes.Invoice, doc.DocumentType);
        Assert.Equal("Example Co", doc.VendorName);
        Assert.Null(doc.VendorAddress);
        Assert.Equal("TRY", doc.Currency);
        Assert.Equal(new DateOnly(2026, 12, 15), doc.IssueDate);
        Assert.Equal(100.01m, doc.Subtotal);
        Assert.Equal(120.01m, doc.Total);
        Assert.Equal(99.999m, doc.LineItems[0].UnitPrice);
        Assert.Equal(100.01m, doc.LineItems[0].Amount);
        Assert.Equal(1.0, doc.Confidence["total"]);
        Assert.Equal(0.9, doc.Confidence["vendorName"]);
        Assert.Equal(["Stamp covers the address."], doc.Notes);
    }

    [Fact]
    public void Invalid_dates_are_dropped_with_a_note()
    {
        var doc = FromJson("""{ "issue_date": "31/12/2026", "due_date": "2026-02-30" }""");

        Assert.Null(doc.IssueDate);
        Assert.Null(doc.DueDate);
        Assert.Equal(2, doc.Notes.Count);
        Assert.Contains("31/12/2026", doc.Notes[0]);
    }

    [Fact]
    public void Unknown_document_type_becomes_other_and_empty_lines_are_removed()
    {
        var doc = FromJson("""
            { "document_type": "Quote",
              "line_items": [{ "description": " ", "quantity": null, "unit_price": null, "amount": null },
                             { "description": "Delivery", "quantity": null, "unit_price": null, "amount": 5 }] }
            """);

        Assert.Equal(DocumentTypes.Other, doc.DocumentType);
        Assert.Equal("Delivery", Assert.Single(doc.LineItems).Description);
    }
}
