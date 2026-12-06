using System.Text;
using ClosedXML.Excel;
using PropertyCare.Application.Abstractions;
using PropertyCare.Application.Common.Export;
using PropertyCare.Application.Modules.MaintenanceRequests.Queries.ExportForTriage;
using PropertyCare.Application.Modules.MaintenanceRequests.Queries.ListForTriage;
using PropertyCare.Domain.Entities.Maintenance;
using PropertyCare.Infrastructure.Database;
using PropertyCare.Infrastructure.Export;
using PropertyCare.Infrastructure.Reports;
using PropertyCare.Tests.Common;

namespace PropertyCare.Tests.Modules;

public class TriageExportTests
{
    [Fact]
    public async Task Export_UsesTheSameFiltersAndSortingAsTheList_WithoutPaging()
    {
        // Arrange: 3 matching requests in North (priority 2), one in South, one with another priority
        await using var ctx = TestDbContextFactory.Create();
        var reporter = TestData.AddUser(ctx, roleId: 3, email: "rep@test.ba");
        var north = TestData.AddBuilding(ctx, "North");
        var south = TestData.AddBuilding(ctx, "South");
        AddRequest(ctx, north.Id, reporter.Id, "Leaking pipe", priorityId: 2);
        AddRequest(ctx, north.Id, reporter.Id, "Broken lift", priorityId: 2);
        AddRequest(ctx, north.Id, reporter.Id, "Cold radiator", priorityId: 2);
        AddRequest(ctx, south.Id, reporter.Id, "South door", priorityId: 2);
        AddRequest(ctx, north.Id, reporter.Id, "Urgent leak", priorityId: 4);

        var writer = new CapturingWriter();
        var user = new FakeCurrentUser { UserId = 1, TenantId = 1 };

        // Act: export, and the list with the same filters but a page size of 2
        await new ExportTriageRequestsQueryHandler(ctx, user, writer, TimeProvider.System).Handle(
            new ExportTriageRequestsQuery { Format = "xlsx", BuildingId = north.Id, PriorityId = 2, SortBy = "title", SortDesc = false },
            CancellationToken.None);

        var page = await new ListTriageRequestsQueryHandler(ctx, user).Handle(
            new ListTriageRequestsQuery
            {
                BuildingId = north.Id, PriorityId = 2, SortBy = "title", SortDesc = false,
                Paging = new() { Page = 1, PageSize = 2 }
            },
            CancellationToken.None);

        // Assert: all 3 rows in the export (no paging), same order as the list
        var titles = writer.Table!.Rows.Select(r => (string)r[1]!).ToList();
        Assert.Equal(["Broken lift", "Cold radiator", "Leaking pipe"], titles);
        Assert.Equal(page.Items.Select(i => i.Title), titles.Take(2));
        Assert.Equal(3, page.TotalItems);
        Assert.True(writer.XlsxCalled);
        Assert.Equal("ID", writer.Table.Columns[0]);
    }

    [Fact]
    public async Task Export_FileNameAndContentTypeFollowTheFormat()
    {
        await using var ctx = TestDbContextFactory.Create();
        var handler = new ExportTriageRequestsQueryHandler(
            ctx, new FakeCurrentUser { UserId = 1, TenantId = 1 }, new CapturingWriter(), TimeProvider.System);

        var csv = await handler.Handle(new ExportTriageRequestsQuery { Format = "csv" }, CancellationToken.None);
        var xlsx = await handler.Handle(new ExportTriageRequestsQuery { Format = "XLSX" }, CancellationToken.None);

        Assert.EndsWith(".csv", csv.FileName);
        Assert.Equal(ExportTriageRequestsQueryHandler.CsvContentType, csv.ContentType);
        Assert.EndsWith(".xlsx", xlsx.FileName);
        Assert.Equal(ExportTriageRequestsQueryHandler.XlsxContentType, xlsx.ContentType);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("pdf")]
    public void Validator_RejectsMissingOrUnknownFormat(string? format)
    {
        var result = new ExportTriageRequestsQueryValidator().Validate(new ExportTriageRequestsQuery { Format = format! });

        Assert.Contains(result.Errors, e => e.PropertyName == nameof(ExportTriageRequestsQuery.Format));
    }

    [Fact]
    public void Csv_HasBom_QuotesSpecialCharacters_AndBlocksFormulas()
    {
        var writer = new TableExportWriter(new ReportOptions());
        var table = new ExportTable
        {
            Title = "Triage",
            Columns = ["ID", "Title", "Created"],
            Rows =
            [
                [1, "Pipe, \"main\" valve", new DateTime(2026, 12, 6, 10, 0, 0, DateTimeKind.Utc)],
                [2, "=HYPERLINK(\"http://evil\")", null],
                [3, "Kvar u kuhinji: čćšžđ\nnovi red", null]
            ]
        };

        var bytes = writer.WriteCsv(table);
        var text = Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);

        Assert.Equal(Encoding.UTF8.GetPreamble(), bytes.Take(3));
        var lines = text.Split("\r\n");
        Assert.Equal("ID,Title,Created", lines[0]);
        // Comma and quotes -> quoted, inner quotes doubled; UTC 10:00 -> 11:00 in Sarajevo (winter)
        Assert.Equal("1,\"Pipe, \"\"main\"\" valve\",2026-12-06 11:00", lines[1]);
        // A leading = gets an apostrophe, so Excel shows it as text instead of running it
        Assert.StartsWith("2,\"'=HYPERLINK", lines[2]);
        // Letters with diacritics stay intact, a line break inside a value is quoted
        Assert.Contains("\"Kvar u kuhinji: čćšžđ\nnovi red\"", text);
    }

    [Fact]
    public void Xlsx_HasHeaderDateCellsAndText()
    {
        var writer = new TableExportWriter(new ReportOptions());
        var bytes = writer.WriteXlsx(new ExportTable
        {
            Title = "Triage",
            Columns = ["ID", "Title", "Created"],
            Rows = [[7, "=1+1 čć", new DateTime(2026, 7, 1, 10, 0, 0, DateTimeKind.Utc)]]
        });

        using var workbook = new XLWorkbook(new MemoryStream(bytes));
        var sheet = workbook.Worksheet("Triage");

        Assert.Equal("ID", sheet.Cell(1, 1).GetString());
        Assert.True(sheet.Cell(1, 1).Style.Font.Bold);
        Assert.Equal(XLColor.FromHtml("#1F4E8C"), sheet.Cell(1, 3).Style.Fill.BackgroundColor);
        Assert.Equal(XLColor.White, sheet.Cell(1, 3).Style.Font.FontColor);
        Assert.Equal(7, sheet.Cell(2, 1).GetValue<int>());
        Assert.False(sheet.Cell(2, 2).HasFormula);
        Assert.Equal("=1+1 čć", sheet.Cell(2, 2).GetString());
        Assert.Equal(XLDataType.DateTime, sheet.Cell(2, 3).DataType);
        Assert.Equal(new DateTime(2026, 7, 1, 12, 0, 0), sheet.Cell(2, 3).GetDateTime()); // summer: UTC+2
    }

    private static void AddRequest(DatabaseContext ctx, int buildingId, int reporterId, string title, int priorityId)
    {
        ctx.MaintenanceRequests.Add(new MaintenanceRequestEntity
        {
            TenantId = 1,
            BuildingId = buildingId,
            CreatedByUserId = reporterId,
            PriorityId = priorityId,
            StatusId = 1,
            Title = title,
            Description = "Test"
        });
        ctx.SaveChanges();
    }

    private sealed class CapturingWriter : ITableExportWriter
    {
        public ExportTable? Table { get; private set; }
        public bool XlsxCalled { get; private set; }

        public byte[] WriteCsv(ExportTable table)
        {
            Table = table;
            return [1];
        }

        public byte[] WriteXlsx(ExportTable table)
        {
            Table = table;
            XlsxCalled = true;
            return [1];
        }
    }
}
