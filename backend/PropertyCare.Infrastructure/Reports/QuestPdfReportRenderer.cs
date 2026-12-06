using PropertyCare.Application.Abstractions;
using PropertyCare.Application.Modules.Reports;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace PropertyCare.Infrastructure.Reports;

/// <summary>Bound from the "Reports" section of appsettings.</summary>
public sealed class ReportOptions
{
    public const string SectionName = "Reports";

    /// <summary>IANA zone the times are printed in. The database keeps UTC.</summary>
    public string TimeZone { get; init; } = "Europe/Sarajevo";
}

/// <summary>Draws the report PDFs with QuestPDF (A4, header with the tenant name, page numbers in the footer).</summary>
public sealed class QuestPdfReportRenderer : IReportPdfRenderer
{
    private const string Accent = "#1F4E8C";
    private const string Muted = "#6B7280";
    private const string RowLine = "#E5E7EB";

    private readonly TimeZoneInfo _zone;

    public QuestPdfReportRenderer(ReportOptions options)
    {
        _zone = TimeZoneInfo.FindSystemTimeZoneById(options.TimeZone);
    }

    public byte[] RenderInterventions(InterventionsReportData data) =>
        Document.Create(document => document.Page(page =>
        {
            SetUpPage(page, data.TenantName, "Interventions report", data.GeneratedAtUtc);
            page.Size(PageSizes.A4.Landscape());

            page.Content().PaddingVertical(10).Column(column =>
            {
                column.Spacing(12);

                column.Item().Row(row =>
                {
                    row.RelativeItem().Element(c => Fact(c, "Period", $"{data.DateFrom:dd.MM.yyyy} - {data.DateTo:dd.MM.yyyy}"));
                    row.RelativeItem().Element(c => Fact(c, "Building", data.BuildingFilter));
                    row.RelativeItem().Element(c => Fact(c, "Status", data.StatusFilter));
                });

                column.Item().Row(row =>
                {
                    row.RelativeItem().Element(c => Fact(c, "Interventions", data.TotalCount.ToString()));
                    row.RelativeItem().Element(c => Fact(c, "Time logged", FormatMinutes(data.TotalMinutes)));
                    row.RelativeItem().Element(c => Fact(c, "By status",
                        data.CountByStatus.Count == 0
                            ? "-"
                            : string.Join(", ", data.CountByStatus.Select(s => $"{s.StatusName}: {s.Count}"))));
                });

                if (data.Rows.Count == 0)
                {
                    column.Item().PaddingTop(20).AlignCenter()
                        .Text("No interventions match these filters.").FontColor(Muted);
                    return;
                }

                column.Item().Table(table =>
                {
                    table.ColumnsDefinition(columns =>
                    {
                        columns.ConstantColumn(45);  // #
                        columns.ConstantColumn(85);  // created
                        columns.RelativeColumn(3);   // request
                        columns.RelativeColumn(2);   // location
                        columns.RelativeColumn(2);   // technician
                        columns.RelativeColumn(1.3f); // status
                        columns.ConstantColumn(55);  // time
                    });

                    table.Header(header =>
                    {
                        foreach (var title in new[] { "#", "Created", "Request", "Location", "Technician", "Status" })
                            header.Cell().Element(HeaderCell).Text(title);
                        // Right-aligned like the minutes below it.
                        header.Cell().Element(HeaderCell).AlignRight().Text("Time");
                    });

                    foreach (var row in data.Rows)
                    {
                        table.Cell().Element(BodyCell).Text(row.WorkOrderId.ToString());
                        table.Cell().Element(BodyCell).Text(FormatLocal(row.CreatedAtUtc));
                        table.Cell().Element(BodyCell).Text(row.RequestTitle);
                        table.Cell().Element(BodyCell).Text(
                            row.UnitLabel is null ? row.BuildingName : $"{row.BuildingName}, {row.UnitLabel}");
                        table.Cell().Element(BodyCell).Text(row.TechnicianName);
                        table.Cell().Element(BodyCell).Text(row.StatusName);
                        table.Cell().Element(BodyCell).AlignRight().Text(FormatMinutes(row.TotalMinutes));
                    }
                });

                if (data.Rows.Count < data.TotalCount)
                {
                    column.Item().Text($"Showing the first {data.Rows.Count} of {data.TotalCount} interventions. " +
                                       "Narrow the filters to see the rest.").FontColor(Muted);
                }
            });
        })).GeneratePdf();

    public byte[] RenderWorkOrder(WorkOrderReportData data) =>
        Document.Create(document => document.Page(page =>
        {
            SetUpPage(page, data.TenantName, $"Work order #{data.WorkOrderId}", data.GeneratedAtUtc);
            page.Size(PageSizes.A4);

            page.Content().PaddingVertical(10).Column(column =>
            {
                column.Spacing(14);

                column.Item().Row(row =>
                {
                    row.RelativeItem().Element(c => Fact(c, "Status", data.StatusName));
                    row.RelativeItem().Element(c => Fact(c, "Technician", data.TechnicianName));
                    row.RelativeItem().Element(c => Fact(c, "Assigned", FormatLocal(data.CreatedAtUtc)));
                    row.RelativeItem().Element(c => Fact(c, "Time logged", FormatMinutes(data.TotalMinutes)));
                });

                column.Item().Element(c => Section(c, "Request"));
                column.Item().Text($"#{data.RequestId}  {data.RequestTitle}").Bold();
                column.Item().Row(row =>
                {
                    row.RelativeItem().Element(c => Fact(c, "Priority", data.PriorityName));
                    row.RelativeItem().Element(c => Fact(c, "Reported by", data.ReportedBy));
                });
                column.Item().Text(data.RequestDescription);

                column.Item().Element(c => Section(c, "Location"));
                column.Item().Row(row =>
                {
                    row.RelativeItem().Element(c => Fact(c, "Building", data.BuildingName));
                    row.RelativeItem().Element(c => Fact(c, "Address", data.BuildingAddress ?? "-"));
                    row.RelativeItem().Element(c => Fact(c, "Unit", data.UnitLabel ?? "-"));
                    row.RelativeItem().Element(c => Fact(c, "Asset", data.AssetName ?? "-"));
                });

                if (!string.IsNullOrWhiteSpace(data.AssignmentNote))
                {
                    column.Item().Element(c => Section(c, "Assignment note"));
                    column.Item().Text(data.AssignmentNote);
                }

                column.Item().Element(c => Section(c, "Work log"));
                if (data.Logs.Count == 0)
                {
                    column.Item().Text("No work logged yet.").FontColor(Muted);
                }
                else
                {
                    column.Item().Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.ConstantColumn(95);
                            columns.RelativeColumn();
                            columns.ConstantColumn(60);
                        });

                        table.Header(header =>
                        {
                            header.Cell().Element(HeaderCell).Text("When");
                            header.Cell().Element(HeaderCell).Text("Note");
                            header.Cell().Element(HeaderCell).AlignRight().Text("Time");
                        });

                        foreach (var log in data.Logs)
                        {
                            table.Cell().Element(BodyCell).Text(FormatLocal(log.CreatedAtUtc));
                            table.Cell().Element(BodyCell).Text(log.Note);
                            table.Cell().Element(BodyCell).AlignRight().Text(FormatMinutes(log.MinutesSpent));
                        }
                    });
                }
            });
        })).GeneratePdf();

    private void SetUpPage(PageDescriptor page, string tenantName, string title, DateTime generatedAtUtc)
    {
        page.Margin(30);
        page.DefaultTextStyle(style => style.FontSize(9));

        page.Header().BorderBottom(1).BorderColor(Accent).PaddingBottom(6).Row(row =>
        {
            row.RelativeItem().Column(column =>
            {
                column.Item().Text("PropertyCare").FontSize(9).FontColor(Muted);
                column.Item().Text(title).FontSize(16).Bold().FontColor(Accent);
            });
            row.ConstantItem(200).AlignRight().Column(column =>
            {
                column.Item().AlignRight().Text(tenantName).Bold();
                column.Item().AlignRight().Text($"Generated {FormatLocal(generatedAtUtc)}").FontColor(Muted);
            });
        });

        page.Footer().AlignCenter().Text(text =>
        {
            text.DefaultTextStyle(style => style.FontColor(Muted));
            text.Span("Page ");
            text.CurrentPageNumber();
            text.Span(" of ");
            text.TotalPages();
        });
    }

    private static void Fact(IContainer container, string label, string value) =>
        container.Column(column =>
        {
            column.Item().Text(label).FontSize(8).FontColor(Muted);
            column.Item().Text(value).SemiBold();
        });

    private static void Section(IContainer container, string title) =>
        container.PaddingTop(4).BorderBottom(0.5f).BorderColor(RowLine).PaddingBottom(2)
            .Text(title).FontSize(11).Bold().FontColor(Accent);

    private static IContainer HeaderCell(IContainer container) =>
        container.Background("#F3F4F6").PaddingVertical(4).PaddingHorizontal(4).DefaultTextStyle(s => s.SemiBold());

    private static IContainer BodyCell(IContainer container) =>
        container.BorderBottom(0.5f).BorderColor(RowLine).PaddingVertical(3).PaddingHorizontal(4);

    private string FormatLocal(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), _zone).ToString("dd.MM.yyyy HH:mm");

    private static string FormatMinutes(int minutes) =>
        minutes < 60 ? $"{minutes} min" : $"{minutes / 60} h {minutes % 60:00} min";
}
