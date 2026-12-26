using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ModularBlazor.Module.ERP.Projects.Infrastructure.Data.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "erp_projects_companies",
                columns: table => new
                {
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    TenantId = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    Code = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    NameEn = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    NameAr = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    BaseCurrency = table.Column<string>(type: "NVARCHAR2(3)", maxLength: 3, nullable: false),
                    IsActive = table.Column<bool>(type: "BOOLEAN", nullable: false),
                    SourceVersion = table.Column<int>(type: "NUMBER(10)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_projects_companies", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "erp_projects_employees",
                columns: table => new
                {
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    TenantId = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    Number = table.Column<string>(type: "NVARCHAR2(30)", maxLength: 30, nullable: false),
                    NameEn = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    NameAr = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    Status = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    LeftOn = table.Column<string>(type: "NVARCHAR2(10)", nullable: true),
                    DepartmentPath = table.Column<string>(type: "NVARCHAR2(500)", maxLength: 500, nullable: true),
                    SourceVersion = table.Column<int>(type: "NUMBER(10)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_projects_employees", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "erp_projects_integration_inbox",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    Type = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    Source = table.Column<string>(type: "NVARCHAR2(100)", maxLength: 100, nullable: false),
                    ProcessedAt = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_projects_integration_inbox", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "erp_projects_integration_outbox",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    Type = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    TenantId = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    Envelope = table.Column<string>(type: "NVARCHAR2(2000)", nullable: false),
                    OccurredAt = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: false),
                    SentAt = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: true),
                    Attempts = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    LastError = table.Column<string>(type: "NVARCHAR2(1000)", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_projects_integration_outbox", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "erp_projects_parties",
                columns: table => new
                {
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    TenantId = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    Code = table.Column<string>(type: "NVARCHAR2(30)", maxLength: 30, nullable: false),
                    NameEn = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    NameAr = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    IsCustomer = table.Column<bool>(type: "BOOLEAN", nullable: false),
                    IsActive = table.Column<bool>(type: "BOOLEAN", nullable: false),
                    SourceVersion = table.Column<int>(type: "NUMBER(10)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_projects_parties", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_erp_projects_companies_TenantId",
                table: "erp_projects_companies",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_erp_projects_companies_TenantId_Code",
                table: "erp_projects_companies",
                columns: new[] { "TenantId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_erp_projects_employees_TenantId",
                table: "erp_projects_employees",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_erp_projects_employees_TenantId_CompanyCode_Number",
                table: "erp_projects_employees",
                columns: new[] { "TenantId", "CompanyCode", "Number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_erp_projects_integration_inbox_ProcessedAt",
                table: "erp_projects_integration_inbox",
                column: "ProcessedAt");

            migrationBuilder.CreateIndex(
                name: "IX_erp_projects_integration_outbox_SentAt_OccurredAt",
                table: "erp_projects_integration_outbox",
                columns: new[] { "SentAt", "OccurredAt" });

            migrationBuilder.CreateIndex(
                name: "IX_erp_projects_parties_TenantId",
                table: "erp_projects_parties",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_erp_projects_parties_TenantId_Code",
                table: "erp_projects_parties",
                columns: new[] { "TenantId", "Code" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "erp_projects_companies");

            migrationBuilder.DropTable(
                name: "erp_projects_employees");

            migrationBuilder.DropTable(
                name: "erp_projects_integration_inbox");

            migrationBuilder.DropTable(
                name: "erp_projects_integration_outbox");

            migrationBuilder.DropTable(
                name: "erp_projects_parties");
        }
    }
}
