using soft.square.net.WebApi.Contracts.Messaging;
using ModularBlazor.Module.ERP.Projects.Core;
using ModularBlazor.Module.ERP.Projects.Core.BillingAggregate;
using ModularBlazor.Module.ERP.Projects.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Projects.Core.CostAggregate;
using ModularBlazor.Module.ERP.Projects.Core.ProjectAggregate;
using ModularBlazor.Module.ERP.Projects.Core.TimesheetAggregate;
using ModularBlazor.Module.ERP.Projects.UseCases.Companies;
using ModularBlazor.Module.ERP.Projects.UseCases.Projects;

namespace ModularBlazor.Module.ERP.Projects.UseCases.Reports;

/// <summary>One month of a project: what it cost (hours at their cost rate, claims and bills) and what was billed (invoices less credit notes, by the invoice's date).</summary>
public sealed record ProjectMonth(int Year, int Month, decimal Cost, decimal Billed);

/// <summary>
/// <c>erp-projects.project-changed.v1</c>: a project as it is now, for Reporting's tile. Totals only: never a person, a rate, a timesheet line or an invoice line.
/// <c>Version</c> is the moment it was worked out (UTC ticks), so a receiver ignores an older or repeated send. Money is in the company's currency.
/// </summary>
public sealed record ProjectChanged(
    string CompanyCode, string ProjectCode, string NameEn, string NameAr, string Status, string BillingType, string Currency, long Version, IReadOnlyList<ProjectMonth> Months);

/// <summary>A document's cost rows as they will be once the handler's changes are saved: the project, the date and the amount of each.</summary>
public sealed record CostDocument(string Source, string Number, IReadOnlyList<(string Project, DateOnly Date, decimal Amount)> Rows);

/// <summary>
/// What a handler has changed in memory and not saved yet, so the figures sent are those after the save (the event is published before the save, which writes it with the change).
/// </summary>
public sealed record PendingChange(Project? Project = null, Timesheet? Sheet = null, BillingRun? Run = null, CostDocument? Document = null);

/// <summary>Works out a project's months and publishes <see cref="ProjectChanged"/> (the platform saves it with the caller's change).</summary>
public sealed class ProjectSnapshots(
    IReadRepository<Project> projects, IReadRepository<Timesheet> sheets, IReadRepository<ProjectCost> costs, IReadRepository<BillingRun> runs, IIntegrationEvents events, TimeProvider clock)
{
    public async Task PublishAsync(string company, IEnumerable<string> codes, PendingChange? pending, CancellationToken ct)
    {
        company = Rules.PartyCode(company);
        foreach (var code in codes.Select(Rules.PartyCode).Where(c => c.Length > 0).Distinct())
        {
            var project = pending?.Project is { } p && p.Code == code ? p : await projects.FirstOrDefaultAsync(new ProjectByCodeSpec(company, code), ct);
            if (project is null) continue;   // a code on a claim or bill that is not a project here
            var months = new SortedDictionary<(int Year, int Month), (decimal Cost, decimal Billed)>();
            void Add(DateOnly date, decimal cost, decimal billed)
            {
                months.TryGetValue((date.Year, date.Month), out var m);
                months[(date.Year, date.Month)] = (m.Cost + cost, m.Billed + billed);
            }

            foreach (var sheet in await sheets.ListAsync(new ApprovedTimesheetsOfProjectSpec(company, code), ct))
            {
                if (pending?.Sheet is { Id: > 0 } held && held.Id == sheet.Id) continue;   // the in-memory one replaces it
                foreach (var line in sheet.Lines.Where(l => l.ProjectCode == code && l.Cost is not null)) Add(line.Date, line.Cost!.Value, 0);
            }
            if (pending?.Sheet is { Status: TimesheetStatus.Approved } approved && approved.CompanyCode == company)
                foreach (var line in approved.Lines.Where(l => l.ProjectCode == code && l.Cost is not null)) Add(line.Date, line.Cost!.Value, 0);

            foreach (var row in await costs.ListAsync(new ProjectCostsSpec(company, code, DateOnly.MinValue, DateOnly.MaxValue), ct))
            {
                if (pending?.Document is { } doc && doc.Source == row.Source && doc.Number == row.DocumentNumber) continue;
                Add(row.Date, row.Amount, 0);
            }
            if (pending?.Document is { } document)
                foreach (var row in document.Rows.Where(r => Rules.PartyCode(r.Project) == code)) Add(row.Date, row.Amount, 0);

            foreach (var run in await runs.ListAsync(new InvoicedRunsSpec(company, code, null, null), ct))
            {
                if (pending?.Run is { } held && held.Number == run.Number && held.CompanyCode == company) continue;
                Add(run.InvoiceDate, 0, Billed(run));
            }
            if (pending?.Run is { Status: RunStatus.Invoiced } invoiced && invoiced.CompanyCode == company && invoiced.ProjectCode == code) Add(invoiced.InvoiceDate, 0, Billed(invoiced));

            events.Publish(ProjectsEvents.ProjectChanged,
                new ProjectChanged(company, code, project.NameEn, project.NameAr, ProjectWords.Name(project.Status), ProjectWords.Name(project.BillingType), project.Currency, clock.GetUtcNow().UtcTicks,
                    [.. months.Where(m => m.Value.Cost != 0 || m.Value.Billed != 0).Select(m => new ProjectMonth(m.Key.Year, m.Key.Month, m.Value.Cost, m.Value.Billed))]),
                $"project-changed:{company}:{code}");
        }
    }

    /// <summary>What an invoiced run billed: the invoice's net less its credit notes.</summary>
    public static decimal Billed(BillingRun run) => (run.InvoicedNet ?? run.Net) - run.CreditedNet;
}

public sealed record ReplayDto(string Company, int Projects);

public sealed record ReplayCommand(string Company) : ICommand<Result<ReplayDto>>;

/// <summary>Sends every project to Reporting again, for a module added later or a tile that missed events. Nothing changes here.</summary>
public sealed class ReplayHandler(IReadRepository<Project> projects, IRepository<ProjectCost> costs, ProjectSnapshots snapshots, CompanyDirectory companies) : ICommandHandler<ReplayCommand, Result<ReplayDto>>
{
    public async ValueTask<Result<ReplayDto>> Handle(ReplayCommand command, CancellationToken ct)
    {
        var company = await companies.FindAsync(command.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, ReplayDto>();
        var all = await projects.ListAsync(new ProjectsSpec(company.Value.Code, null, null), ct);
        await snapshots.PublishAsync(company.Value.Code, all.Select(p => p.Code), null, ct);
        await costs.SaveChangesAsync(ct);   // publishing writes outbox rows into the context; no project changed
        return new ReplayDto(company.Value.Code, all.Count);
    }
}
