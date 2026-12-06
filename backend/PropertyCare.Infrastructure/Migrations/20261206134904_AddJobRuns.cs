using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PropertyCare.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddJobRuns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "BuildingId",
                table: "ScheduledJobs",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "LastRunAtUtc",
                table: "ScheduledJobs",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "NextRunAtUtc",
                table: "ScheduledJobs",
                type: "datetime2",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "JobRuns",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TenantId = table.Column<int>(type: "int", nullable: false),
                    ScheduledJobId = table.Column<int>(type: "int", nullable: false),
                    Trigger = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    TriggeredByUserId = table.Column<int>(type: "int", nullable: true),
                    StartedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    FinishedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Message = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ModifiedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_JobRuns", x => x.Id);
                    table.ForeignKey(
                        name: "FK_JobRuns_AppUsers_TriggeredByUserId",
                        column: x => x.TriggeredByUserId,
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_JobRuns_ScheduledJobs_ScheduledJobId",
                        column: x => x.ScheduledJobId,
                        principalTable: "ScheduledJobs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_JobRuns_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "JobTypes",
                columns: new[] { "Id", "Abrv", "CreatedAtUtc", "IsDeleted", "ModifiedAtUtc", "Name", "TenantId" },
                values: new object[] { 3, "STALE_REQUESTS", new DateTime(2026, 1, 15, 8, 0, 0, 0, DateTimeKind.Utc), false, null, "Stale request reminder", 1 });

            migrationBuilder.CreateIndex(
                name: "IX_ScheduledJobs_BuildingId",
                table: "ScheduledJobs",
                column: "BuildingId");

            migrationBuilder.CreateIndex(
                name: "IX_JobRuns_ScheduledJobId_StartedAtUtc",
                table: "JobRuns",
                columns: new[] { "ScheduledJobId", "StartedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_JobRuns_TenantId",
                table: "JobRuns",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_JobRuns_TriggeredByUserId",
                table: "JobRuns",
                column: "TriggeredByUserId");

            migrationBuilder.AddForeignKey(
                name: "FK_ScheduledJobs_Buildings_BuildingId",
                table: "ScheduledJobs",
                column: "BuildingId",
                principalTable: "Buildings",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            // Existing databases: the two seeded jobs get a building to work on (inspection the
            // tenant's first building, preventive maintenance its second, or the first when there is
            // only one), and tenant 1 gets the daily stale request reminder. A fresh database has no
            // users yet at this point; the seeder adds the same jobs there.
            migrationBuilder.Sql("""
                UPDATE sj SET BuildingId = COALESCE(
                    (SELECT b.Id FROM Buildings b WHERE b.TenantId = sj.TenantId AND b.IsDeleted = 0
                     ORDER BY b.Id OFFSET CASE WHEN sj.JobTypeId = 2 THEN 1 ELSE 0 END ROWS FETCH NEXT 1 ROWS ONLY),
                    (SELECT TOP 1 b.Id FROM Buildings b WHERE b.TenantId = sj.TenantId AND b.IsDeleted = 0 ORDER BY b.Id))
                FROM ScheduledJobs sj
                WHERE sj.JobTypeId IN (1, 2) AND sj.BuildingId IS NULL;

                IF EXISTS (SELECT 1 FROM AppUsers WHERE TenantId = 1)
                   AND NOT EXISTS (SELECT 1 FROM ScheduledJobs WHERE TenantId = 1 AND JobTypeId = 3)
                    INSERT INTO ScheduledJobs (TenantId, JobTypeId, Schedule, IsDeleted, CreatedAtUtc)
                    VALUES (1, 3, '0 8 * * *', 0, SYSUTCDATETIME());
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ScheduledJobs_Buildings_BuildingId",
                table: "ScheduledJobs");

            migrationBuilder.DropTable(
                name: "JobRuns");

            migrationBuilder.DropIndex(
                name: "IX_ScheduledJobs_BuildingId",
                table: "ScheduledJobs");

            migrationBuilder.DeleteData(
                table: "JobTypes",
                keyColumn: "Id",
                keyValue: 3);

            migrationBuilder.DropColumn(
                name: "BuildingId",
                table: "ScheduledJobs");

            migrationBuilder.DropColumn(
                name: "LastRunAtUtc",
                table: "ScheduledJobs");

            migrationBuilder.DropColumn(
                name: "NextRunAtUtc",
                table: "ScheduledJobs");
        }
    }
}
