using System.Globalization;
using System.Text;
using ClosedXML.Excel;
using LedgerLens.Api.Domain;

namespace LedgerLens.Api.Export;

/// <summary>Writes approved documents to Excel (a Documents sheet and a Line items sheet) or CSV.</summary>
public static class SpreadsheetExporter
{
    private static readonly string[] DocumentHeaders =
    [
        "File", "Type", "Vendor", "Vendor tax ID", "Customer", "Document no.", "Date", "Due date",
        "Currency", "Subtotal", "Tax rate %", "Tax", "Total", "Payment method",
    ];

    private static readonly string[] LineHeaders =
        ["File", "Vendor", "Document no.", "Line", "Description", "Quantity", "Unit price", "Amount", "Currency"];

    public static byte[] ToXlsx(IReadOnlyList<ExportItem> items)
    {
        using var workbook = new XLWorkbook();

        var docs = workbook.AddWorksheet("Documents");
        WriteHeader(docs, DocumentHeaders);
        for (var i = 0; i < items.Count; i++)
        {
            var (file, d) = (items[i].FileName, items[i].Document);
            var row = docs.Row(i + 2);
            row.Cell(1).Value = file;
            row.Cell(2).Value = d.DocumentType;
            row.Cell(3).Value = d.VendorName;
            row.Cell(4).Value = d.VendorTaxId;
            row.Cell(5).Value = d.CustomerName;
            row.Cell(6).Value = d.DocumentNumber;
            SetDate(row.Cell(7), d.IssueDate);
            SetDate(row.Cell(8), d.DueDate);
            row.Cell(9).Value = d.Currency;
            SetMoney(row.Cell(10), d.Subtotal);
            SetNumber(row.Cell(11), d.TaxRate);
            SetMoney(row.Cell(12), d.TaxAmount);
            SetMoney(row.Cell(13), d.Total);
            row.Cell(14).Value = d.PaymentMethod;
        }
        Finish(docs, items.Count + 1);

        var lines = workbook.AddWorksheet("Line items");
        WriteHeader(lines, LineHeaders);
        var r = 2;
        foreach (var (file, d) in items)
        {
            for (var n = 0; n < d.LineItems.Count; n++, r++)
            {
                var item = d.LineItems[n];
                var row = lines.Row(r);
                row.Cell(1).Value = file;
                row.Cell(2).Value = d.VendorName;
                row.Cell(3).Value = d.DocumentNumber;
                row.Cell(4).Value = n + 1;
                row.Cell(5).Value = item.Description;
                SetNumber(row.Cell(6), item.Quantity);
                SetMoney(row.Cell(7), item.UnitPrice);
                SetMoney(row.Cell(8), item.Amount);
                row.Cell(9).Value = d.Currency;
            }
        }
        Finish(lines, r - 1);

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    /// <summary>One row per document, UTF-8 with a byte order mark so Excel shows Turkish letters correctly.</summary>
    public static byte[] ToCsv(IReadOnlyList<ExportItem> items)
    {
        var sb = new StringBuilder();
        sb.AppendLine(string.Join(",", DocumentHeaders.Select(Escape)));
        foreach (var (file, d) in items)
        {
            string?[] cells =
            [
                file, d.DocumentType, d.VendorName, d.VendorTaxId, d.CustomerName, d.DocumentNumber,
                d.IssueDate?.ToString("yyyy-MM-dd"), d.DueDate?.ToString("yyyy-MM-dd"), d.Currency,
                Money(d.Subtotal), Rate(d.TaxRate), Money(d.TaxAmount), Money(d.Total), d.PaymentMethod,
            ];
            sb.AppendLine(string.Join(",", cells.Select(Escape)));
        }
        return [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(sb.ToString())];
    }

    private static string? Money(decimal? value) => value?.ToString("0.00", CultureInfo.InvariantCulture);

    private static string? Rate(decimal? value) => value?.ToString("0.###", CultureInfo.InvariantCulture);

    /// <summary>Quotes a CSV cell and defuses values a spreadsheet would run as a formula.</summary>
    internal static string Escape(string? value)
    {
        if (string.IsNullOrEmpty(value)) return "";
        if (value[0] is '=' or '+' or '-' or '@' or '\t' or '\r' && !decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out _))
            value = "'" + value;
        return value.IndexOfAny([',', '"', '\n', '\r']) >= 0 ? $"\"{value.Replace("\"", "\"\"")}\"" : value;
    }

    private static void WriteHeader(IXLWorksheet sheet, string[] headers)
    {
        for (var i = 0; i < headers.Length; i++) sheet.Cell(1, i + 1).Value = headers[i];
        var header = sheet.Row(1);
        header.Style.Font.Bold = true;
        header.Style.Fill.BackgroundColor = XLColor.FromHtml("#E0E7FF");
    }

    private static void Finish(IXLWorksheet sheet, int lastRow)
    {
        sheet.SheetView.FreezeRows(1);
        if (lastRow > 1) sheet.Range(1, 1, lastRow, sheet.LastColumnUsed()!.ColumnNumber()).SetAutoFilter();
        sheet.Columns().AdjustToContents(1, Math.Min(lastRow, 200));
    }

    private static void SetDate(IXLCell cell, DateOnly? value)
    {
        if (value is not { } d) return;
        cell.Value = d.ToDateTime(TimeOnly.MinValue);
        cell.Style.DateFormat.Format = "yyyy-mm-dd";
    }

    private static void SetMoney(IXLCell cell, decimal? value)
    {
        if (value is not { } v) return;
        cell.Value = v;
        cell.Style.NumberFormat.Format = "#,##0.00";
    }

    private static void SetNumber(IXLCell cell, decimal? value)
    {
        if (value is { } v) cell.Value = v;
    }
}
