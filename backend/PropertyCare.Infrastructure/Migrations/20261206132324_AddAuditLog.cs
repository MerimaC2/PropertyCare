using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PropertyCare.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddAuditLog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AuditLogs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TenantId = table.Column<int>(type: "int", nullable: false),
                    UserId = table.Column<int>(type: "int", nullable: true),
                    EntityType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    EntityId = table.Column<int>(type: "int", nullable: false),
                    Action = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Changes = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ModifiedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuditLogs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AuditLogs_AppUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AuditLogs_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_EntityType_EntityId",
                table: "AuditLogs",
                columns: new[] { "EntityType", "EntityId" });

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_TenantId_CreatedAtUtc",
                table: "AuditLogs",
                columns: new[] { "TenantId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_UserId",
                table: "AuditLogs",
                column: "UserId");

            // One-time backfill from what the database already knows, so the log does not start empty
            // on a database that has data: who created each request, every status change from the
            // status history, and each work order with its technician (who assigned it was never stored).
            migrationBuilder.Sql("""
                INSERT INTO AuditLogs (TenantId, UserId, EntityType, EntityId, Action, Changes, IsDeleted, CreatedAtUtc)
                SELECT r.TenantId, r.CreatedByUserId, 'MaintenanceRequest', r.Id, 'Created',
                    CONCAT('[{"field":"Title","from":null,"to":"', STRING_ESCAPE(r.Title, 'json'),
                        '"},{"field":"Building","from":null,"to":"', STRING_ESCAPE(b.Name, 'json'),
                        '"},{"field":"Priority","from":null,"to":"', STRING_ESCAPE(p.Name, 'json'), '"}]'),
                    0, r.CreatedAtUtc
                FROM MaintenanceRequests r
                JOIN Buildings b ON b.Id = r.BuildingId
                JOIN RequestPriorities p ON p.Id = r.PriorityId;

                INSERT INTO AuditLogs (TenantId, UserId, EntityType, EntityId, Action, Changes, IsDeleted, CreatedAtUtc)
                SELECT r.TenantId, h.ChangedByUserId, 'MaintenanceRequest', h.RequestId, 'Updated',
                    CONCAT('[{"field":"Status","from":"', STRING_ESCAPE(fs.Name, 'json'),
                        '","to":"', STRING_ESCAPE(ts.Name, 'json'), '"}]'),
                    0, h.CreatedAtUtc
                FROM RequestStatusHistories h
                JOIN MaintenanceRequests r ON r.Id = h.RequestId
                JOIN RequestStatuses fs ON fs.Id = h.FromStatusId
                JOIN RequestStatuses ts ON ts.Id = h.ToStatusId;

                INSERT INTO AuditLogs (TenantId, UserId, EntityType, EntityId, Action, Changes, IsDeleted, CreatedAtUtc)
                SELECT w.TenantId, NULL, 'WorkOrder', w.Id, 'Created',
                    CONCAT('[{"field":"Request","from":null,"to":"#', w.RequestId, ' ', STRING_ESCAPE(r.Title, 'json'),
                        '"},{"field":"Technician","from":null,"to":"', STRING_ESCAPE(CONCAT(u.FirstName, ' ', u.LastName), 'json'), '"}]'),
                    0, w.CreatedAtUtc
                FROM WorkOrders w
                JOIN MaintenanceRequests r ON r.Id = w.RequestId
                JOIN AppUsers u ON u.Id = w.AssignedToUserId;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AuditLogs");
        }
    }
}
