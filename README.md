# ModularBlazor.Module.ERP.Projects

Projects and timesheets for the ModularBlazor ERP: projects with tasks, hours booked by people and approved by the project manager, costs charged to a project, billing. See `erp-architecture-plan.md`, phase 15 (slices P0 to P6).

**Status: P1 (module version 0.2.0).** Projects with tasks, and the cost and billing rates of people as dated rows, on top of P0's own copies of MasterData's companies (`erp-masterdata.company-changed.v1`) and customers (`erp-masterdata.party-changed.v1`) and of HR's employees (`erp-hr.employee-changed.v1`: who, company, status and department; **never pay**). No hours are booked yet (P2).

- **API** (`/api/erp-projects`), five permissions:
  - `erp-projects.read`: `dashboard/{company}` (header only until P5), `customers?search=&activeOnly=` (up to 500, by code) and `employees/{company}?search=&workingOnly=` (up to 500, by number).
  - `erp-projects.projects.read`: `projects/{company}?status=&search=` and `projects/{company}/{id}`.
  - `erp-projects.projects.write`: `POST projects/{company}`, `PUT` and `DELETE projects/{company}/{id}`, the moves `activate`, `hold`, `resume`, `complete`, `cancel` (with a reason), and the tasks: `POST .../tasks`, `PUT .../tasks/{number}`, `POST .../tasks/{number}/active`. Every change sends the project's `version`; an older one is a 409.
  - `erp-projects.rates.read`: `rates/{company}?employee=&project=` and `rates/{company}/of-the-day?employee=&project=&date=` (the rate that holds that day). Kept apart from reading projects because a cost rate is sensitive.
  - `erp-projects.rates.write`: `POST rates/{company}`, `PUT` (amounts and role) and `DELETE rates/{company}/{id}`.
- **A project** belongs to a company: a code (letters, digits, hyphens; one per company; never changes), names in both languages, a manager (an employee who has not left), dates, the company's currency, and a billing type (*time and materials*, *fixed price* or *internal*: an internal project has no customer, a billed one needs an active customer before it starts). Statuses: draft, active, on hold, completed (end), cancelled (end, with a reason). It starts only with a manager who still works there and at least one active task; only a draft is deleted; the billing type changes only while a draft.
- **A task** is numbered inside its project, may sit under one top task (one level only), has a budget in quarter hours, and is **switched off, never deleted**, so hours booked later always have a task to point to. A started project keeps at least one active task.
- **A rate** is what a person costs and is billed per hour from a date: a row for a project or, with no project, the person's default row. A new rate is a new row with a later date; a row that took effect before today is history (not changed or deleted), and a second row for the same person, project and date is refused. The rate of a day is the latest row on or before it, the project's own before the default. The *role* is only the words an invoice line will use (never the cost rate).
- **Customers and employees:** only a customer that is active can be named on a project; an employee who has left cannot be a manager or book hours. **Rates are typed in this module (P1), never read from Payroll**, so who manages projects still cannot reach salaries.
- **A company, customer or employee the module has not heard of** (made before Projects was installed): the company is asked of MasterData once, as the caller. Customers and employees are not asked for: run HR's replay for each company once after installing Projects (`POST /api/erp-hr/employees/{company}/replay`). **MasterData's replay sends companies and items but not parties yet**, so customers arrive only as they change; adding parties to that replay is a small MasterData change (open).
- **Screens** (menu *Projects*): *Dashboard*, *Projects* (a MudTail data table of the company's projects, a card with the tasks and the moves, forms for the project and its tasks) and *Rates*. MudTail's page header and data table, plain markup for the cards, task table and forms (MudTail has no card, editable grid or form components yet).

## Plan

| Slice | Delivers |
| --- | --- |
| P0 **Done** | This repo: the module, company, customer and employee copies, permission, dashboard, added to the Suite as the fifteenth module |
| P1 **Built (local)** | Projects and tasks: statuses, billing type, manager, task budgets, rates as dated rows |
| P2 | Timesheets: weekly sheet, submit, approve or reject by the manager, caps, the cost entry to Finance |
| P3 | Costs on a project: the project code on Expenses claims and Finance purchase bills |
| P4 | Billing: time and materials runs, fixed-price milestones, invoice requests |
| P5 | Reports, Excel, the Projects tile on Reporting, replay |
| P6 | Run in the Suite end to end |

Assumed until answered: see the plan, phase 15 (rates typed here, approver is the project manager, no percent-of-completion, retention or advances).

## Layout

Same layers as the other ERP modules: `Core` (company, customer and employee copies, projects with tasks, rates), `UseCases`, `Infrastructure` (EF Core, migrations for PostgreSQL, SQL Server, MySQL and Oracle, tested on PostgreSQL only, HTTP to MasterData), `Web` (module entry, endpoints), `Client` (NSwag client from `src/openapi/erp-projects.json`), `Admin` (Blazor screen, Arabic and English). Tests: unit, integration (PostgreSQL in a container), Admin (bUnit).
Module id and route `erp-projects`; settings section `Projects` (`ApiBaseUrl`); schema `erp_projects`; API under `/api/erp-projects`.

## Developing

```powershell
dotnet build ModularBlazor.Module.ERP.Projects.slnx
dotnet run --project tests/ModularBlazor.Module.ERP.Projects.UnitTests
dotnet run --project tests/ModularBlazor.Module.ERP.Projects.IntegrationTests   # needs Docker
dotnet run --project tests/ModularBlazor.Module.ERP.Projects.Admin.Tests
```
