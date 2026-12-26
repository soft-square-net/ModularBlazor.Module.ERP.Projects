using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ModularBlazor.Module.ERP.Projects.Infrastructure.Data.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class Billing : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "BillingRevenueAccount",
                schema: "erp_projects",
                table: "project_settings",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BillingTaxCode",
                schema: "erp_projects",
                table: "project_settings",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "billing_runs",
                schema: "erp_projects",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TenantId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Number = table.Column<int>(type: "int", nullable: false),
                    ProjectCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    CustomerCode = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    PeriodFrom = table.Column<DateOnly>(type: "date", nullable: true),
                    PeriodTo = table.Column<DateOnly>(type: "date", nullable: true),
                    InvoiceDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Reference = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Net = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    FinanceDocumentId = table.Column<int>(type: "int", nullable: true),
                    InvoiceNumber = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    InvoicedNet = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    CreditedNet = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    SentAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    SentBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ReleasedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ReleasedReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Version = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_billing_runs", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "milestones",
                schema: "erp_projects",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TenantId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    ProjectCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Number = table.Column<int>(type: "int", nullable: false),
                    NameEn = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    NameAr = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    DueDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    DoneAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    DoneBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Version = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_milestones", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "billing_run_credits",
                schema: "erp_projects",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Number = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Net = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    RunId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_billing_run_credits", x => x.Id);
                    table.ForeignKey(
                        name: "FK_billing_run_credits_billing_runs_RunId",
                        column: x => x.RunId,
                        principalSchema: "erp_projects",
                        principalTable: "billing_runs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "billing_run_items",
                schema: "erp_projects",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Source = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    SourceId = table.Column<int>(type: "int", nullable: false),
                    RunId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_billing_run_items", x => x.Id);
                    table.ForeignKey(
                        name: "FK_billing_run_items_billing_runs_RunId",
                        column: x => x.RunId,
                        principalSchema: "erp_projects",
                        principalTable: "billing_runs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "billing_run_lines",
                schema: "erp_projects",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    LineNumber = table.Column<int>(type: "int", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Quantity = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    UnitPrice = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Net = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    RunId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_billing_run_lines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_billing_run_lines_billing_runs_RunId",
                        column: x => x.RunId,
                        principalSchema: "erp_projects",
                        principalTable: "billing_runs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_billing_run_credits_RunId_Number",
                schema: "erp_projects",
                table: "billing_run_credits",
                columns: new[] { "RunId", "Number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_billing_run_items_RunId",
                schema: "erp_projects",
                table: "billing_run_items",
                column: "RunId");

            migrationBuilder.CreateIndex(
                name: "IX_billing_run_items_Source_SourceId",
                schema: "erp_projects",
                table: "billing_run_items",
                columns: new[] { "Source", "SourceId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_billing_run_lines_RunId_LineNumber",
                schema: "erp_projects",
                table: "billing_run_lines",
                columns: new[] { "RunId", "LineNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_billing_runs_TenantId",
                schema: "erp_projects",
                table: "billing_runs",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_billing_runs_TenantId_CompanyCode_Number",
                schema: "erp_projects",
                table: "billing_runs",
                columns: new[] { "TenantId", "CompanyCode", "Number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_billing_runs_TenantId_CompanyCode_ProjectCode",
                schema: "erp_projects",
                table: "billing_runs",
                columns: new[] { "TenantId", "CompanyCode", "ProjectCode" });

            migrationBuilder.CreateIndex(
                name: "IX_billing_runs_TenantId_CompanyCode_Reference",
                schema: "erp_projects",
                table: "billing_runs",
                columns: new[] { "TenantId", "CompanyCode", "Reference" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_milestones_TenantId",
                schema: "erp_projects",
                table: "milestones",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_milestones_TenantId_CompanyCode_ProjectCode_Number",
                schema: "erp_projects",
                table: "milestones",
                columns: new[] { "TenantId", "CompanyCode", "ProjectCode", "Number" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "billing_run_credits",
                schema: "erp_projects");

            migrationBuilder.DropTable(
                name: "billing_run_items",
                schema: "erp_projects");

            migrationBuilder.DropTable(
                name: "billing_run_lines",
                schema: "erp_projects");

            migrationBuilder.DropTable(
                name: "milestones",
                schema: "erp_projects");

            migrationBuilder.DropTable(
                name: "billing_runs",
                schema: "erp_projects");

            migrationBuilder.DropColumn(
                name: "BillingRevenueAccount",
                schema: "erp_projects",
                table: "project_settings");

            migrationBuilder.DropColumn(
                name: "BillingTaxCode",
                schema: "erp_projects",
                table: "project_settings");
        }
    }
}
