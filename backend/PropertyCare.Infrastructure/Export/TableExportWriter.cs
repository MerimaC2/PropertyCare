using System.Text;
using ClosedXML.Excel;
using PropertyCare.Application.Abstractions;
using PropertyCare.Application.Common.Export;
using PropertyCare.Infrastructure.Reports;

namespace PropertyCare.Infrastructure.Export;

/// <summary>
/// Writes export tables as CSV (RFC 4180, written by hand) or Excel (.xlsx, with ClosedXML).
/// UTC times are converted to the same zone the PDF reports use.
/// </summary>
public sealed class TableExportWriter : ITableExportWriter
{
    private const string DateFormat = "yyyy-MM-dd HH:mm";
    private const double MaxColumnWidth = 60;

    /// <summary>The accent blue of the PDF reports, so exports and reports look like one product.</summary>
    private const string HeaderColor = "#1F4E8C";

    private readonly TimeZoneInfo _zone;

    public TableExportWriter(ReportOptions options)
    {
        _zone = TimeZoneInfo.FindSystemTimeZoneById(options.TimeZone);
    }

    public byte[] WriteCsv(ExportTable table)
    {
        var csv = new StringBuilder();
        csv.Append(string.Join(',', table.Columns.Select(Escape))).Append("\r\n");

        foreach (var row in table.Rows)
        {
            csv.Append(string.Join(',', row.Select(value => Escape(FormatForCsv(value))))).Append("\r\n");
        }

        // UTF-8 with a BOM: without it Excel opens the file as ANSI and č, ć, š, ž, đ come out broken.
        return Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv.ToString())).ToArray();
    }

    public byte[] WriteXlsx(ExportTable table)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add(table.Title);

        for (var c = 0; c < table.Columns.Count; c++)
        {
            sheet.Cell(1, c + 1).Value = table.Columns[c];
        }

        for (var r = 0; r < table.Rows.Count; r++)
        {
            var row = table.Rows[r];
            for (var c = 0; c < row.Length; c++)
            {
                var cell = sheet.Cell(r + 2, c + 1);
                switch (row[c])
                {
                    case null:
                        break;
                    case int number:
                        cell.Value = number;
                        break;
                    case DateTime utc:
                        // A real date cell, so Excel can sort and filter it as a date.
                        cell.Value = ToLocal(utc);
                        cell.Style.DateFormat.Format = DateFormat;
                        break;
                    default:
                        // Set as text: ClosedXML never turns a text value into a formula.
                        cell.Value = row[c]!.ToString();
                        break;
                }
            }
        }

        // Only the used header cells, not the whole row, in the same blue as the PDF reports.
        var header = sheet.Range(1, 1, 1, table.Columns.Count);
        header.Style.Font.Bold = true;
        header.Style.Font.FontColor = XLColor.White;
        header.Style.Fill.BackgroundColor = XLColor.FromHtml(HeaderColor);
        header.Style.Border.BottomBorder = XLBorderStyleValues.Medium;
        header.Style.Border.BottomBorderColor = XLColor.FromHtml("#163A69");
        sheet.Row(1).Height = 20;
        header.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        sheet.SheetView.FreezeRows(1);

        if (table.Rows.Count > 0)
        {
            sheet.Range(1, 1, table.Rows.Count + 1, table.Columns.Count).SetAutoFilter();
        }

        sheet.Columns().AdjustToContents();
        foreach (var column in sheet.ColumnsUsed())
        {
            if (column.Width > MaxColumnWidth)
                column.Width = MaxColumnWidth;
        }

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    private string FormatForCsv(object? value) => value switch
    {
        null => string.Empty,
        DateTime utc => ToLocal(utc).ToString(DateFormat),
        _ => value.ToString() ?? string.Empty
    };

    /// <summary>
    /// RFC 4180 quoting, plus protection against CSV (formula) injection: a text cell that starts with
    /// =, +, - or @ would run as a formula when opened in Excel, so it gets a leading apostrophe.
    /// </summary>
    internal static string Escape(string value)
    {
        if (value.Length > 0 && "=+-@\t\r".Contains(value[0]))
            value = "'" + value;

        var needsQuotes = value.IndexOfAny([',', '"', '\r', '\n']) >= 0;
        return needsQuotes ? $"\"{value.Replace("\"", "\"\"")}\"" : value;
    }

    private DateTime ToLocal(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), _zone);
}
