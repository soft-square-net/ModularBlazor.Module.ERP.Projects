using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace ModularBlazor.Module.ERP.Projects.Infrastructure.Data.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class ProjectCosts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "project_costs",
                schema: "erp_projects",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    TenantId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    ProjectCode = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Source = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    DocumentNumber = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    SourceVersion = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_project_costs", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_project_costs_TenantId",
                schema: "erp_projects",
                table: "project_costs",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_project_costs_TenantId_CompanyCode_ProjectCode_Date",
                schema: "erp_projects",
                table: "project_costs",
                columns: new[] { "TenantId", "CompanyCode", "ProjectCode", "Date" });

            migrationBuilder.CreateIndex(
                name: "IX_project_costs_TenantId_CompanyCode_Source_DocumentNumber_Pr~",
                schema: "erp_projects",
                table: "project_costs",
                columns: new[] { "TenantId", "CompanyCode", "Source", "DocumentNumber", "ProjectCode" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "project_costs",
                schema: "erp_projects");
        }
    }
}
