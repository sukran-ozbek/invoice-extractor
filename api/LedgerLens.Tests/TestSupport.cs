using LedgerLens.Api.Domain;

namespace LedgerLens.Tests;

/// <summary>A clock the tests can set.</summary>
public sealed class TestClock(DateTimeOffset now) : TimeProvider
{
    public DateTimeOffset Now { get; set; } = now;
    public override DateTimeOffset GetUtcNow() => Now;

    public static TestClock At(int year, int month, int day) => new(new DateTimeOffset(year, month, day, 12, 0, 0, TimeSpan.Zero));
}

public static class Docs
{
    /// <summary>A consistent invoice: two lines, 20% tax, totals add up.</summary>
    public static ExtractedDocument Valid() => new()
    {
        DocumentType = DocumentTypes.Invoice,
        VendorName = "Example Supplies Ltd.",
        DocumentNumber = "INV-1",
        IssueDate = new DateOnly(2026, 12, 1),
        DueDate = new DateOnly(2026, 12, 31),
        Currency = "EUR",
        LineItems =
        [
            new LineItem { Description = "Paper", Quantity = 2, UnitPrice = 12.50m, Amount = 25.00m },
            new LineItem { Description = "Toner", Quantity = 1, UnitPrice = 75.00m, Amount = 75.00m },
        ],
        Subtotal = 100.00m,
        TaxRate = 20,
        TaxAmount = 20.00m,
        Total = 120.00m,
    };
}
