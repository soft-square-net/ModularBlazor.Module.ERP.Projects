using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ModularBlazor.Module.ERP.Projects.Infrastructure.Data.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class ProjectCosts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "erp_projects_project_costs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    TenantId = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    ProjectCode = table.Column<string>(type: "NVARCHAR2(30)", maxLength: 30, nullable: false),
                    Source = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    DocumentNumber = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: false),
                    Date = table.Column<string>(type: "NVARCHAR2(10)", nullable: false),
                    Amount = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: false),
                    SourceVersion = table.Column<int>(type: "NUMBER(10)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_projects_project_costs", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_erp_projects_project_costs_TenantId",
                table: "erp_projects_project_costs",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_erp_projects_project_costs_TenantId_CompanyCode_ProjectCode_Date",
                table: "erp_projects_project_costs",
                columns: new[] { "TenantId", "CompanyCode", "ProjectCode", "Date" });

            migrationBuilder.CreateIndex(
                name: "IX_erp_projects_project_costs_TenantId_CompanyCode_Source_DocumentNumber_ProjectCode",
                table: "erp_projects_project_costs",
                columns: new[] { "TenantId", "CompanyCode", "Source", "DocumentNumber", "ProjectCode" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "erp_projects_project_costs");
        }
    }
}
