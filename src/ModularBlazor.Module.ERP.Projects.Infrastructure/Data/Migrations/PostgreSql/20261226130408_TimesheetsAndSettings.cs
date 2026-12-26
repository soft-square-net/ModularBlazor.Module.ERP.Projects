using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace ModularBlazor.Module.ERP.Projects.Infrastructure.Data.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class TimesheetsAndSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "project_settings",
                schema: "erp_projects",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    TenantId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    WeekStartsOn = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    DailyCapHours = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    Version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_project_settings", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "timesheets",
                schema: "erp_projects",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    TenantId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    EmployeeNumber = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    WeekStart = table.Column<DateOnly>(type: "date", nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    SubmittedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    SubmittedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    DecidedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    DecidedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    RejectedReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    LedgerStatus = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    LedgerAttempt = table.Column<int>(type: "integer", nullable: false),
                    LedgerEntry = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    LedgerCode = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    LedgerReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_timesheets", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "timesheet_lines",
                schema: "erp_projects",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    LineNumber = table.Column<int>(type: "integer", nullable: false),
                    ProjectCode = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    TaskNumber = table.Column<int>(type: "integer", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    Hours = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    Note = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    Billable = table.Column<bool>(type: "boolean", nullable: false),
                    CostRate = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    Cost = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    TimesheetId = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_timesheet_lines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_timesheet_lines_timesheets_TimesheetId",
                        column: x => x.TimesheetId,
                        principalSchema: "erp_projects",
                        principalTable: "timesheets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_project_settings_TenantId",
                schema: "erp_projects",
                table: "project_settings",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_project_settings_TenantId_CompanyCode",
                schema: "erp_projects",
                table: "project_settings",
                columns: new[] { "TenantId", "CompanyCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_timesheet_lines_TimesheetId_LineNumber",
                schema: "erp_projects",
                table: "timesheet_lines",
                columns: new[] { "TimesheetId", "LineNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_timesheets_TenantId",
                schema: "erp_projects",
                table: "timesheets",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_timesheets_TenantId_CompanyCode_EmployeeNumber_WeekStart",
                schema: "erp_projects",
                table: "timesheets",
                columns: new[] { "TenantId", "CompanyCode", "EmployeeNumber", "WeekStart" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_timesheets_TenantId_CompanyCode_Status",
                schema: "erp_projects",
                table: "timesheets",
                columns: new[] { "TenantId", "CompanyCode", "Status" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "project_settings",
                schema: "erp_projects");

            migrationBuilder.DropTable(
                name: "timesheet_lines",
                schema: "erp_projects");

            migrationBuilder.DropTable(
                name: "timesheets",
                schema: "erp_projects");
        }
    }
}
