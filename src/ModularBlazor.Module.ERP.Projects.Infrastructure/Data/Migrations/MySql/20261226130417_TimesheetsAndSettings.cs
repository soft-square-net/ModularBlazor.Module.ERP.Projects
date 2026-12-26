using System;
using Microsoft.EntityFrameworkCore.Migrations;
using MySql.EntityFrameworkCore.Metadata;

#nullable disable

namespace ModularBlazor.Module.ERP.Projects.Infrastructure.Data.Migrations.MySql
{
    /// <inheritdoc />
    public partial class TimesheetsAndSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "erp_projects_project_settings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    TenantId = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    WeekStartsOn = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    DailyCapHours = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    Version = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_projects_project_settings", x => x.Id);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "erp_projects_timesheets",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    TenantId = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    EmployeeNumber = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false),
                    WeekStart = table.Column<DateOnly>(type: "date", nullable: false),
                    Status = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    CreatedBy = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: true),
                    SubmittedAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    SubmittedBy = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: true),
                    DecidedAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    DecidedBy = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: true),
                    RejectedReason = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true),
                    LedgerStatus = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    LedgerAttempt = table.Column<int>(type: "int", nullable: false),
                    LedgerEntry = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: true),
                    LedgerCode = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: true),
                    LedgerReason = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true),
                    Version = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_projects_timesheets", x => x.Id);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "timesheet_lines",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    LineNumber = table.Column<int>(type: "int", nullable: false),
                    ProjectCode = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    TaskNumber = table.Column<int>(type: "int", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    Hours = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    Note = table.Column<string>(type: "varchar(300)", maxLength: 300, nullable: true),
                    Billable = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    CostRate = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    Cost = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    TimesheetId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_timesheet_lines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_timesheet_lines_erp_projects_timesheets_TimesheetId",
                        column: x => x.TimesheetId,
                        principalTable: "erp_projects_timesheets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_erp_projects_project_settings_TenantId",
                table: "erp_projects_project_settings",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_erp_projects_project_settings_TenantId_CompanyCode",
                table: "erp_projects_project_settings",
                columns: new[] { "TenantId", "CompanyCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_erp_projects_timesheets_TenantId",
                table: "erp_projects_timesheets",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_erp_projects_timesheets_TenantId_CompanyCode_EmployeeNumber_~",
                table: "erp_projects_timesheets",
                columns: new[] { "TenantId", "CompanyCode", "EmployeeNumber", "WeekStart" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_erp_projects_timesheets_TenantId_CompanyCode_Status",
                table: "erp_projects_timesheets",
                columns: new[] { "TenantId", "CompanyCode", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_timesheet_lines_TimesheetId_LineNumber",
                table: "timesheet_lines",
                columns: new[] { "TimesheetId", "LineNumber" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "erp_projects_project_settings");

            migrationBuilder.DropTable(
                name: "timesheet_lines");

            migrationBuilder.DropTable(
                name: "erp_projects_timesheets");
        }
    }
}
