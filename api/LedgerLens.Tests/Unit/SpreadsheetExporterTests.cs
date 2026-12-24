using System.Text;
using ClosedXML.Excel;
using LedgerLens.Api.Export;

namespace LedgerLens.Tests.Unit;

public class SpreadsheetExporterTests
{
    private static readonly ExportItem[] Items =
    [
        new("one.pdf", Docs.Valid()),
        new("two.png", Docs.Valid() with { VendorName = "Örnek Kırtasiye", DocumentNumber = "INV-2", LineItems = [] }),
    ];

    [Fact]
    public void Xlsx_has_a_documents_sheet_and_a_line_items_sheet()
    {
        using var workbook = new XLWorkbook(new MemoryStream(SpreadsheetExporter.ToXlsx(Items)));

        var docs = workbook.Worksheet("Documents");
        Assert.Equal("Vendor", docs.Cell(1, 3).GetString());
        Assert.Equal("Example Supplies Ltd.", docs.Cell(2, 3).GetString());
        Assert.Equal("Örnek Kırtasiye", docs.Cell(3, 3).GetString());
        Assert.Equal(120.00m, docs.Cell(2, 13).GetValue<decimal>());
        Assert.Equal(new DateTime(2026, 12, 1), docs.Cell(2, 7).GetDateTime());

        var lines = workbook.Worksheet("Line items");
        Assert.Equal("Toner", lines.Cell(3, 5).GetString());
        Assert.Equal(75m, lines.Cell(3, 8).GetValue<decimal>());
        Assert.True(lines.Cell(4, 1).IsEmpty()); // the second document has no lines
    }

    [Fact]
    public void Csv_is_utf8_with_bom_and_one_row_per_document()
    {
        var bytes = SpreadsheetExporter.ToCsv(Items);

        Assert.Equal(Encoding.UTF8.GetPreamble(), bytes[..3]);
        var lines = Encoding.UTF8.GetString(bytes[3..]).TrimEnd().Split(Environment.NewLine);
        Assert.Equal(3, lines.Length);
        Assert.StartsWith("one.pdf,invoice,Example Supplies Ltd.,", lines[1]);
        Assert.Contains(",100.00,20,20.00,120.00,", lines[1]);
        Assert.Contains("Örnek Kırtasiye", lines[2]);
    }

    [Theory]
    [InlineData("Acme, Inc.", "\"Acme, Inc.\"")]
    [InlineData("Say \"hi\"", "\"Say \"\"hi\"\"\"")]
    [InlineData("=HYPERLINK(\"x\")", "\"'=HYPERLINK(\"\"x\"\")\"")]
    [InlineData("@SUM(A1)", "'@SUM(A1)")]
    [InlineData("-12.50", "-12.50")]
    [InlineData(null, "")]
    public void Csv_cells_are_quoted_and_formulas_defused(string? input, string expected)
    {
        Assert.Equal(expected, SpreadsheetExporter.Escape(input));
    }
}
