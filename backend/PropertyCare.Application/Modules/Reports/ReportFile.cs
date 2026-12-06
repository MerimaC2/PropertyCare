namespace PropertyCare.Application.Modules.Reports;

/// <summary>A generated file, returned by the controller as a download.</summary>
public sealed class ReportFile
{
    public const string PdfContentType = "application/pdf";

    public string FileName { get; init; } = null!;
    public string ContentType { get; init; } = PdfContentType;
    public byte[] Content { get; init; } = [];
}
