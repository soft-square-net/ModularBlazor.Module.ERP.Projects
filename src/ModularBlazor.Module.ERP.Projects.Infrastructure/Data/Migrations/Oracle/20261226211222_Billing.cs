using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ModularBlazor.Module.ERP.Projects.Infrastructure.Data.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class Billing : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "BillingRevenueAccount",
                table: "erp_projects_project_settings",
                type: "NVARCHAR2(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BillingTaxCode",
                table: "erp_projects_project_settings",
                type: "NVARCHAR2(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "erp_projects_billing_runs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    TenantId = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    Number = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ProjectCode = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    CustomerCode = table.Column<string>(type: "NVARCHAR2(30)", maxLength: 30, nullable: false),
                    PeriodFrom = table.Column<string>(type: "NVARCHAR2(10)", nullable: true),
                    PeriodTo = table.Column<string>(type: "NVARCHAR2(10)", nullable: true),
                    InvoiceDate = table.Column<string>(type: "NVARCHAR2(10)", nullable: false),
                    Status = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    Reference = table.Column<string>(type: "NVARCHAR2(100)", maxLength: 100, nullable: false),
                    Net = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: false),
                    FinanceDocumentId = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    InvoiceNumber = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: true),
                    InvoicedNet = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: true),
                    CreditedNet = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: false),
                    CreatedBy = table.Column<string>(type: "NVARCHAR2(100)", maxLength: 100, nullable: true),
                    SentAt = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: true),
                    SentBy = table.Column<string>(type: "NVARCHAR2(100)", maxLength: 100, nullable: true),
                    ReleasedAt = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: true),
                    ReleasedReason = table.Column<string>(type: "NVARCHAR2(500)", maxLength: 500, nullable: true),
                    Version = table.Column<int>(type: "NUMBER(10)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_projects_billing_runs", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "erp_projects_milestones",
                columns: table => new
                {
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    TenantId = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    ProjectCode = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    Number = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    NameEn = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    NameAr = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    Amount = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: false),
                    DueDate = table.Column<string>(type: "NVARCHAR2(10)", nullable: false),
                    Status = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    DoneAt = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: true),
                    DoneBy = table.Column<string>(type: "NVARCHAR2(100)", maxLength: 100, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: false),
                    CreatedBy = table.Column<string>(type: "NVARCHAR2(100)", maxLength: 100, nullable: true),
                    Version = table.Column<int>(type: "NUMBER(10)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_projects_milestones", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "billing_run_credits",
                columns: table => new
                {
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    Number = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: false),
                    Net = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: false),
                    RunId = table.Column<int>(type: "NUMBER(10)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_billing_run_credits", x => x.Id);
                    table.ForeignKey(
                        name: "FK_billing_run_credits_erp_projects_billing_runs_RunId",
                        column: x => x.RunId,
                        principalTable: "erp_projects_billing_runs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "billing_run_items",
                columns: table => new
                {
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    Source = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    SourceId = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    RunId = table.Column<int>(type: "NUMBER(10)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_billing_run_items", x => x.Id);
                    table.ForeignKey(
                        name: "FK_billing_run_items_erp_projects_billing_runs_RunId",
                        column: x => x.RunId,
                        principalTable: "erp_projects_billing_runs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "billing_run_lines",
                columns: table => new
                {
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    LineNumber = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    Description = table.Column<string>(type: "NVARCHAR2(500)", maxLength: 500, nullable: false),
                    Quantity = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: false),
                    UnitPrice = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: false),
                    Net = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: false),
                    RunId = table.Column<int>(type: "NUMBER(10)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_billing_run_lines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_billing_run_lines_erp_projects_billing_runs_RunId",
                        column: x => x.RunId,
                        principalTable: "erp_projects_billing_runs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_billing_run_credits_RunId_Number",
                table: "billing_run_credits",
                columns: new[] { "RunId", "Number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_billing_run_items_RunId",
                table: "billing_run_items",
                column: "RunId");

            migrationBuilder.CreateIndex(
                name: "IX_billing_run_items_Source_SourceId",
                table: "billing_run_items",
                columns: new[] { "Source", "SourceId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_billing_run_lines_RunId_LineNumber",
                table: "billing_run_lines",
                columns: new[] { "RunId", "LineNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_erp_projects_billing_runs_TenantId",
                table: "erp_projects_billing_runs",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_erp_projects_billing_runs_TenantId_CompanyCode_Number",
                table: "erp_projects_billing_runs",
                columns: new[] { "TenantId", "CompanyCode", "Number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_erp_projects_billing_runs_TenantId_CompanyCode_ProjectCode",
                table: "erp_projects_billing_runs",
                columns: new[] { "TenantId", "CompanyCode", "ProjectCode" });

            migrationBuilder.CreateIndex(
                name: "IX_erp_projects_billing_runs_TenantId_CompanyCode_Reference",
                table: "erp_projects_billing_runs",
                columns: new[] { "TenantId", "CompanyCode", "Reference" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_erp_projects_milestones_TenantId",
                table: "erp_projects_milestones",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_erp_projects_milestones_TenantId_CompanyCode_ProjectCode_Number",
                table: "erp_projects_milestones",
                columns: new[] { "TenantId", "CompanyCode", "ProjectCode", "Number" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "billing_run_credits");

            migrationBuilder.DropTable(
                name: "billing_run_items");

            migrationBuilder.DropTable(
                name: "billing_run_lines");

            migrationBuilder.DropTable(
                name: "erp_projects_milestones");

            migrationBuilder.DropTable(
                name: "erp_projects_billing_runs");

            migrationBuilder.DropColumn(
                name: "BillingRevenueAccount",
                table: "erp_projects_project_settings");

            migrationBuilder.DropColumn(
                name: "BillingTaxCode",
                table: "erp_projects_project_settings");
        }
    }
}
