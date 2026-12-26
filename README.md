# ModularBlazor.Module.ERP.Projects

Projects and timesheets for the ModularBlazor ERP: projects with tasks, hours booked by people and approved by the project manager, costs charged to a project, billing. See `erp-architecture-plan.md`, phase 15 (slices P0 to P6).

**Status: P3 (module version 0.4.0).** Weekly timesheets with approval and their cost entry to Finance, projects with tasks, and the cost and billing rates of people as dated rows, on top of P0's own copies of MasterData's companies (`erp-masterdata.company-changed.v1`) and customers (`erp-masterdata.party-changed.v1`) and of HR's employees (`erp-hr.employee-changed.v1`: who, company, status and department; **never pay**). **Costs on a project** (P3): the claims and supplier bills that name a project, with the hours, as totals per project and month. Billing (P4) is not built yet.

- **API** (`/api/erp-projects`), ten permissions:
  - `erp-projects.read`: `dashboard/{company}` (header only until P5), `customers?search=&activeOnly=` (up to 500, by code) and `employees/{company}?search=&workingOnly=` (up to 500, by number).
  - `erp-projects.projects.read`: `projects/{company}?status=&search=` and `projects/{company}/{id}`.
  - `erp-projects.projects.write`: `POST projects/{company}`, `PUT` and `DELETE projects/{company}/{id}`, the moves `activate`, `hold`, `resume`, `complete`, `cancel` (with a reason), and the tasks: `POST .../tasks`, `PUT .../tasks/{number}`, `POST .../tasks/{number}/active`. Every change sends the project's `version`; an older one is a 409.
  - `erp-projects.rates.read`: `rates/{company}?employee=&project=` and `rates/{company}/of-the-day?employee=&project=&date=` (the rate that holds that day). Kept apart from reading projects because a cost rate is sensitive.
  - `erp-projects.rates.write`: `POST rates/{company}`, `PUT` (amounts and role) and `DELETE rates/{company}/{id}`.
  - `erp-projects.timesheets.read`: `timesheets/{company}?employee=&status=&from=&to=` and `timesheets/{company}/{id}`. **A timesheet carries hours and who handled it, never a rate or a cost.**
  - `erp-projects.timesheets.write`: `POST timesheets/{company}/open` (the draft of the week a date falls in, for a person; the same sheet if it is already there), `PUT timesheets/{company}/{id}` (all the lines of a draft), `DELETE` (a draft), `POST .../submit` and `.../reopen`.
  - `erp-projects.timesheets.approve`: `POST .../approve`, `.../reject` (with a reason) and `.../send-to-ledger`.
  - `erp-projects.read` also reads `settings/{company}`; `erp-projects.settings.write` changes it (`PUT settings/{company}`).
- **A project** belongs to a company: a code (letters, digits, hyphens; one per company; never changes), names in both languages, a manager (an employee who has not left), dates, the company's currency, and a billing type (*time and materials*, *fixed price* or *internal*: an internal project has no customer, a billed one needs an active customer before it starts). Statuses: draft, active, on hold, completed (end), cancelled (end, with a reason). It starts only with a manager who still works there and at least one active task; only a draft is deleted; the billing type changes only while a draft.
- **A task** is numbered inside its project, may sit under one top task (one level only), has a budget in quarter hours, and is **switched off, never deleted**, so hours booked later always have a task to point to. A started project keeps at least one active task.
- **A timesheet** is one person's week of one company (one per person per week): lines of project, task, day, quarter hours, an optional note, billable or not. The week starts on the company's day (Saturday unless its settings say otherwise, and not changed once the company has timesheets); every line falls in the week, on an **active** project and an **active** task, hours on an internal project are not billable, and no day goes over the company's cap (12 hours unless said otherwise, 24 at most). Draft, submitted, approved or rejected (with a reason; a rejected sheet is reopened as a draft). **The person who submitted a sheet cannot approve or reject it**; submitting checks the projects again. Approving costs every line at the person's cost rate **of its day** (the project's own row before the default) and keeps that rate on the line; a day with no rate refuses the approval and names the day. An approved sheet is never changed.
- **Cost entry to Finance** (`erp-projects.posting-requested.v1`, document type `timesheet-cost`, id `company:employee:week start`): one `project-cost` line per project (the project code as cost centre) and one `labour-applied` line for the total. Sent by hand (*Send the cost to Finance*), answered by `erp-finance.entry-posted.v1` or `posting-rejected.v1`; a refused entry shows the reason and is sent again as the next version. **Owner step:** the accountant adds the two posting rules for `timesheet-cost` in each company (the starter chart has no project cost or labour applied account).
- **Costs on a project** (P3, `erp-projects.costs.read`, kept apart as it shows what hours cost): `GET costs/{company}/totals?year=&project=` gives, per project and month, the **hours** (approved timesheet lines at the cost rate of their day, by the day worked), the **expense claims** and the **supplier bills**, and `GET costs/{company}/documents?from=&to=&project=` lists the claims and bills behind them. The two modules put a `ProjectCode` on a line (an Expenses claim line, a Finance bill line) and say it in their posted events (`erp-expenses.claim-posted.v1` and `erp-finance.purchase-posted.v1`, a new optional `Projects` list of project code and amount); this module keeps its own copy, one row per document and project (`project_costs`), and ignores an older version of a document. Amounts are **without tax** (a claim: without the VAT it reclaims); a debit note takes back, so it counts negative. Neither module checks the code, so a code that is not a project here shows by its code. The same line also carries the project as the **cost centre** of the posting line in Finance (Finance's trial balance and ledger already filter by cost centre). A bill line matched to a Purchasing order takes no project.
- **Who approves:** the plan said the project's manager. The module does not know which user is which employee (HR's event does not carry it), so approval is any holder of `erp-projects.timesheets.approve` other than the submitter. Tying it to the manager needs HR to send the person's user id (open).
- **A rate** is what a person costs and is billed per hour from a date: a row for a project or, with no project, the person's default row. A new rate is a new row with a later date; a row that took effect before today is history (not changed or deleted), and a second row for the same person, project and date is refused. The rate of a day is the latest row on or before it, the project's own before the default. The *role* is only the words an invoice line will use (never the cost rate).
- **Customers and employees:** only a customer that is active can be named on a project; an employee who has left cannot be a manager or book hours. **Rates are typed in this module (P1), never read from Payroll**, so who manages projects still cannot reach salaries.
- **A company, customer or employee the module has not heard of** (made before Projects was installed): the company is asked of MasterData once, as the caller. Customers and employees are not asked for: run HR's replay for each company once after installing Projects (`POST /api/erp-hr/employees/{company}/replay`). **MasterData's replay sends companies and items but not parties yet**, so customers arrive only as they change; adding parties to that replay is a small MasterData change (open).
- **Screens** (menu *Projects*): *Dashboard*, *Projects* (a MudTail data table of the company's projects, a card with the tasks and the moves, forms for the project and its tasks), *Rates*, *Timesheets* (a MudTail data table of the sheets and the week as an editable table), *Costs* (a MudTail data table of the totals per project and month, plain markup for the cards and the document table) and *Settings*. MudTail's page header and data table, plain markup for the cards, task table and forms (MudTail has no card, editable grid or form components yet).

## Plan

| Slice | Delivers |
| --- | --- |
| P0 **Done** | This repo: the module, company, customer and employee copies, permission, dashboard, added to the Suite as the fifteenth module |
| P1 **Done** | Projects and tasks: statuses, billing type, manager, task budgets, rates as dated rows |
| P2 **Done** | Timesheets: weekly sheet, submit, approve or reject, daily cap, the cost entry to Finance |
| P3 **Built (local)** | Costs on a project: the project code on Expenses claims and Finance purchase bills, totals per project and month (Expenses 0.6.0, Finance 0.3.0, Projects 0.4.0) |
| P4 | Billing: time and materials runs, fixed-price milestones, invoice requests |
| P5 | Reports, Excel, the Projects tile on Reporting, replay |
| P6 | Run in the Suite end to end |

Assumed until answered: see the plan, phase 15 (rates typed here, approver is the project manager, no percent-of-completion, retention or advances).

## Layout

Same layers as the other ERP modules: `Core` (company, customer and employee copies, projects with tasks, rates, timesheets, settings), `UseCases`, `Infrastructure` (EF Core, migrations for PostgreSQL, SQL Server, MySQL and Oracle, tested on PostgreSQL only, HTTP to MasterData), `Web` (module entry, endpoints), `Client` (NSwag client from `src/openapi/erp-projects.json`), `Admin` (Blazor screen, Arabic and English). Tests: unit, integration (PostgreSQL in a container), Admin (bUnit).
Module id and route `erp-projects`; settings section `Projects` (`ApiBaseUrl`); schema `erp_projects`; API under `/api/erp-projects`.

## Developing

```powershell
dotnet build ModularBlazor.Module.ERP.Projects.slnx
dotnet run --project tests/ModularBlazor.Module.ERP.Projects.UnitTests
dotnet run --project tests/ModularBlazor.Module.ERP.Projects.IntegrationTests   # needs Docker
dotnet run --project tests/ModularBlazor.Module.ERP.Projects.Admin.Tests
```
