# ModularBlazor.Module.ERP.Projects

Projects and timesheets for the ModularBlazor ERP: projects with tasks, hours booked by people and approved by the project manager, costs charged to a project, billing. See `erp-architecture-plan.md`, phase 15 (slices P0 to P6).

**Status: P0 (module version 0.1.0).** The module itself: its own copies of MasterData's companies (`erp-masterdata.company-changed.v1`) and customers (`erp-masterdata.party-changed.v1`) and of HR's employees (`erp-hr.employee-changed.v1`: who, company, status and department; **never pay**), one permission, an empty dashboard and the lists a project may pick from. No project yet.

- **API** (`/api/erp-projects`): `dashboard/{company}` (header only until P5), `customers?search=&activeOnly=` (up to 500 customers, by code) and `employees/{company}?search=&workingOnly=` (up to 500, by number). Needs `erp-projects.read`.
- **Customers and employees:** only a customer that is active can be named on a project; an employee who has left cannot be a manager or book hours. **Rates are typed in this module (P1), never read from Payroll**, so who manages projects still cannot reach salaries.
- **A company, customer or employee the module has not heard of** (made before Projects was installed): the company is asked of MasterData once, as the caller. Customers and employees are not asked for: run HR's replay for each company once after installing Projects (`POST /api/erp-hr/employees/{company}/replay`). **MasterData's replay sends companies and items but not parties yet**, so customers arrive only as they change; adding parties to that replay is a small MasterData change (open).
- **Screen** (menu *Projects*): *Dashboard*, MudTail's page header and plain markup for the company picker and the cards (MudTail has no card or form components yet).

## Plan

| Slice | Delivers |
| --- | --- |
| P0 **Built (local)** | This repo: the module, company, customer and employee copies, permission, dashboard, added to the Suite as the fifteenth module |
| P1 | Projects and tasks: statuses, billing type, manager, task budgets, rates as dated rows |
| P2 | Timesheets: weekly sheet, submit, approve or reject by the manager, caps, the cost entry to Finance |
| P3 | Costs on a project: the project code on Expenses claims and Finance purchase bills |
| P4 | Billing: time and materials runs, fixed-price milestones, invoice requests |
| P5 | Reports, Excel, the Projects tile on Reporting, replay |
| P6 | Run in the Suite end to end |

Assumed until answered: see the plan, phase 15 (rates typed here, approver is the project manager, no percent-of-completion, retention or advances).

## Layout

Same layers as the other ERP modules: `Core` (company, customer and employee copies), `UseCases`, `Infrastructure` (EF Core, migrations for PostgreSQL, SQL Server, MySQL and Oracle, tested on PostgreSQL only, HTTP to MasterData), `Web` (module entry, endpoints), `Client` (NSwag client from `src/openapi/erp-projects.json`), `Admin` (Blazor screen, Arabic and English). Tests: unit, integration (PostgreSQL in a container), Admin (bUnit).
Module id and route `erp-projects`; settings section `Projects` (`ApiBaseUrl`); schema `erp_projects`; API under `/api/erp-projects`.

## Developing

```powershell
dotnet build ModularBlazor.Module.ERP.Projects.slnx
dotnet run --project tests/ModularBlazor.Module.ERP.Projects.UnitTests
dotnet run --project tests/ModularBlazor.Module.ERP.Projects.IntegrationTests   # needs Docker
dotnet run --project tests/ModularBlazor.Module.ERP.Projects.Admin.Tests
```
