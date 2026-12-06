namespace PropertyCare.Application.Common.Export;

/// <summary>
/// A plain table to export: column titles and rows of values. Values are string, int or DateTime (UTC);
/// the writer decides how each is shown in CSV or Excel.
/// </summary>
public sealed class ExportTable
{
    public string Title { get; init; } = null!;
    public IReadOnlyList<string> Columns { get; init; } = [];
    public IReadOnlyList<object?[]> Rows { get; init; } = [];
}

/// <summary>The supported export formats, as given in the query string.</summary>
public static class ExportFormats
{
    public const string Csv = "csv";
    public const string Xlsx = "xlsx";

    public static readonly string[] All = [Csv, Xlsx];
}
