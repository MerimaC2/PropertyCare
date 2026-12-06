using PropertyCare.Application.Modules.Reports;

namespace PropertyCare.Application.Abstractions;

/// <summary>
/// Turns report data into a PDF. The handlers collect the data; how the PDF is drawn (and with which
/// library) is an Infrastructure detail behind this interface.
/// </summary>
public interface IReportPdfRenderer
{
    byte[] RenderInterventions(InterventionsReportData data);
    byte[] RenderWorkOrder(WorkOrderReportData data);
}
