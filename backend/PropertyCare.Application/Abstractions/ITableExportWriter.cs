using PropertyCare.Application.Common.Export;

namespace PropertyCare.Application.Abstractions;

/// <summary>Writes an <see cref="ExportTable"/> as a file. Implemented in Infrastructure (CSV by hand, Excel with ClosedXML).</summary>
public interface ITableExportWriter
{
    byte[] WriteCsv(ExportTable table);
    byte[] WriteXlsx(ExportTable table);
}
