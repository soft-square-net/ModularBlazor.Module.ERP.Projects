using soft.square.net.WebApi.Contracts.Messaging;
using ModularBlazor.Module.ERP.Projects.Core;
using ModularBlazor.Module.ERP.Projects.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Projects.Core.CostAggregate;
using ModularBlazor.Module.ERP.Projects.Core.ProjectAggregate;
using ModularBlazor.Module.ERP.Projects.Core.TimesheetAggregate;
using ModularBlazor.Module.ERP.Projects.UseCases.Companies;
using ModularBlazor.Module.ERP.Projects.UseCases.Reports;

namespace ModularBlazor.Module.ERP.Projects.UseCases.Costs;

// What this module reads of the two events (its own copies of them). Both carry the cost of a booked document per project, without tax.

/// <summary>One project's cost in a claim (<c>erp-expenses.claim-posted.v1</c>, field <c>Projects</c>).</summary>
public sealed record ClaimProjectAmount(string ProjectCode, decimal Amount);

/// <summary><c>erp-expenses.claim-posted.v1</c>. <c>Version</c> is the claim's send number.</summary>
public sealed record ClaimPosted(string CompanyCode, int ClaimId, string Number, DateOnly Date, int Version, IReadOnlyList<ClaimProjectAmount>? Projects = null);

/// <summary>One project's cost in a bill (<c>erp-finance.purchase-posted.v1</c>, field <c>Projects</c>); negative in a debit note.</summary>
public sealed record BillProject(string ProjectCode, decimal Net);

/// <summary><c>erp-finance.purchase-posted.v1</c>.</summary>
public sealed record PurchasePosted(string CompanyCode, string Kind, string Number, DateOnly Date, IReadOnlyList<BillProject>? Projects = null);

/// <summary>Keeps the cost rows of one document in step with the event: a row per project it names, the others of that document removed. The platform saves with the inbox row.</summary>
internal static class CostRows
{
    /// <returns>The projects the document touched (named now or before) and its rows as they will be once saved, to send the projects on; null when the event names no document.</returns>
    public static async Task<(IReadOnlySet<string> Affected, CostDocument Document)?> KeepAsync(IRepository<ProjectCost> costs, string company, string source, string number, DateOnly date, int version,
        IEnumerable<(string Project, decimal Amount)> named, CancellationToken ct)
    {
        company = Rules.PartyCode(company);
        number = (number ?? "").Trim();
        if (company.Length == 0 || number.Length == 0) return null;

        var wanted = named.Select(n => (Project: Rules.PartyCode(n.Project), n.Amount)).Where(n => n.Project.Length is > 0 and <= Rules.PartyCodeMaxLength)
            .GroupBy(n => n.Project).ToDictionary(g => g.Key, g => g.Sum(n => n.Amount));
        var rows = await costs.ListAsync(new ProjectCostsOfDocumentSpec(company, source, number), ct);
        var affected = new HashSet<string>(wanted.Keys);
        var final = new List<(string Project, DateOnly Date, decimal Amount)>();

        foreach (var row in rows)
        {
            affected.Add(row.ProjectCode);
            if (!wanted.TryGetValue(row.ProjectCode, out var amount))
            {
                if (version > row.SourceVersion) await costs.DeleteAsync(row, ct);   // the document no longer names this project
                else final.Add((row.ProjectCode, row.Date, row.Amount));
                continue;
            }
            row.Apply(date, amount, version);
            final.Add((row.ProjectCode, row.Date, row.Amount));
            wanted.Remove(row.ProjectCode);
        }
        foreach (var (project, amount) in wanted)
        {
            var added = ProjectCost.Create(company, project, source, number, date, amount, version);
            await costs.AddAsync(added, ct);
            final.Add((project, added.Date, added.Amount));
        }
        return (affected, new CostDocument(source, number, final));
    }
}

/// <summary>Takes Expenses' claim-posted event. A claim that names no project writes nothing (and clears what an earlier version wrote).</summary>
public sealed class ClaimPostedHandler(IRepository<ProjectCost> costs, ProjectSnapshots snapshots) : IIntegrationEventHandler
{
    public async Task HandleAsync(IntegrationEnvelope envelope, CancellationToken ct)
    {
        var e = envelope.DataAs<ClaimPosted>();
        if (await CostRows.KeepAsync(costs, e.CompanyCode, CostSource.Claim, e.Number, e.Date, e.Version, (e.Projects ?? []).Select(p => (p.ProjectCode, p.Amount)), ct) is { } kept)
            await snapshots.PublishAsync(e.CompanyCode, kept.Affected, new PendingChange(Document: kept.Document), ct);
    }
}

/// <summary>Takes Finance's purchase-posted event (a bill never changes once posted, so its version is 1).</summary>
public sealed class PurchasePostedHandler(IRepository<ProjectCost> costs, ProjectSnapshots snapshots) : IIntegrationEventHandler
{
    public async Task HandleAsync(IntegrationEnvelope envelope, CancellationToken ct)
    {
        var e = envelope.DataAs<PurchasePosted>();
        if (await CostRows.KeepAsync(costs, e.CompanyCode, CostSource.Bill, e.Number, e.Date, 1, (e.Projects ?? []).Select(p => (p.ProjectCode, p.Net)), ct) is { } kept)
            await snapshots.PublishAsync(e.CompanyCode, kept.Affected, new PendingChange(Document: kept.Document), ct);
    }
}

/// <summary>One project in one month. Labour is the cost of the approved timesheets' lines, by the day each was worked; the others are the booked documents' dates.</summary>
public sealed record ProjectMonthDto(string ProjectCode, string? NameEn, string? NameAr, int Month, decimal Labour, decimal Expenses, decimal Purchases, decimal Total);

public sealed record ProjectCostTotalsDto(string CompanyCode, int Year, IReadOnlyList<ProjectMonthDto> Rows, decimal Labour, decimal Expenses, decimal Purchases, decimal Total);

/// <summary>Totals per project and month of a year. The caller needs <c>erp-projects.costs.read</c>.</summary>
public sealed record GetProjectCostTotalsQuery(string Company, int Year, string? Project) : IQuery<Result<ProjectCostTotalsDto>>;

public sealed class GetProjectCostTotalsHandler(IReadRepository<ProjectCost> costs, IReadRepository<Timesheet> sheets, IReadRepository<Project> projects, CompanyDirectory companies)
    : IQueryHandler<GetProjectCostTotalsQuery, Result<ProjectCostTotalsDto>>
{
    public async ValueTask<Result<ProjectCostTotalsDto>> Handle(GetProjectCostTotalsQuery query, CancellationToken ct)
    {
        if (query.Year is < 2000 or > 2100) return Result<ProjectCostTotalsDto>.Invalid(new ValidationError("year", "Choose a year between 2000 and 2100."));
        var company = await companies.FindAsync(query.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, ProjectCostTotalsDto>();
        var code = company.Value.Code;
        var (from, to) = (new DateOnly(query.Year, 1, 1), new DateOnly(query.Year, 12, 31));
        var only = string.IsNullOrWhiteSpace(query.Project) ? null : Rules.PartyCode(query.Project);

        var cells = new Dictionary<(string Project, int Month), (decimal Labour, decimal Expenses, decimal Purchases)>();
        void Add(string project, int month, decimal labour, decimal expenses, decimal purchases)
        {
            cells.TryGetValue((project, month), out var c);
            cells[(project, month)] = (c.Labour + labour, c.Expenses + expenses, c.Purchases + purchases);
        }

        foreach (var cost in await costs.ListAsync(new ProjectCostsSpec(code, only, from, to), ct))
            Add(cost.ProjectCode, cost.Date.Month, 0, cost.Source == CostSource.Claim ? cost.Amount : 0, cost.Source == CostSource.Bill ? cost.Amount : 0);

        // A week can start in the year before, so its sheet is found from six days earlier and each line is placed by its own day.
        foreach (var sheet in await sheets.ListAsync(new TimesheetsSpec(code, null, TimesheetStatus.Approved, from.AddDays(-6), to), ct))
            foreach (var line in sheet.Lines.Where(l => l.Date >= from && l.Date <= to && l.Cost is not null && (only is null || l.ProjectCode == only)))
                Add(line.ProjectCode, line.Date.Month, line.Cost!.Value, 0, 0);

        var names = (await projects.ListAsync(new ProjectsByCodesSpec(code, [.. cells.Keys.Select(k => k.Project).Distinct()]), ct)).ToDictionary(p => p.Code);
        var rows = cells.OrderBy(c => c.Key.Project, StringComparer.Ordinal).ThenBy(c => c.Key.Month).Select(c =>
        {
            names.TryGetValue(c.Key.Project, out var p);
            return new ProjectMonthDto(c.Key.Project, p?.NameEn, p?.NameAr, c.Key.Month, c.Value.Labour, c.Value.Expenses, c.Value.Purchases, c.Value.Labour + c.Value.Expenses + c.Value.Purchases);
        }).ToList();
        var (labour, expenses, purchases) = (rows.Sum(r => r.Labour), rows.Sum(r => r.Expenses), rows.Sum(r => r.Purchases));
        return new ProjectCostTotalsDto(code, query.Year, rows, labour, expenses, purchases, labour + expenses + purchases);
    }
}

/// <summary>One booked document's cost to a project.</summary>
public sealed record ProjectCostDocumentDto(string ProjectCode, string Source, string DocumentNumber, DateOnly Date, decimal Amount);

/// <summary>The claims and bills behind the totals, for one project or all, over a period (at most a year). The caller needs <c>erp-projects.costs.read</c>.</summary>
public sealed record ListProjectCostDocumentsQuery(string Company, string? Project, DateOnly From, DateOnly To) : IQuery<Result<IReadOnlyList<ProjectCostDocumentDto>>>;

public sealed class ListProjectCostDocumentsHandler(IReadRepository<ProjectCost> costs, CompanyDirectory companies)
    : IQueryHandler<ListProjectCostDocumentsQuery, Result<IReadOnlyList<ProjectCostDocumentDto>>>
{
    public async ValueTask<Result<IReadOnlyList<ProjectCostDocumentDto>>> Handle(ListProjectCostDocumentsQuery query, CancellationToken ct)
    {
        if (query.To < query.From || query.To.DayNumber - query.From.DayNumber > 366)
            return Result<IReadOnlyList<ProjectCostDocumentDto>>.Invalid(new ValidationError("to", "The period starts before it ends and is at most a year."));
        var company = await companies.FindAsync(query.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, IReadOnlyList<ProjectCostDocumentDto>>();
        return Result<IReadOnlyList<ProjectCostDocumentDto>>.Success(
            [.. (await costs.ListAsync(new ProjectCostsSpec(company.Value.Code, query.Project, query.From, query.To), ct))
                .Select(c => new ProjectCostDocumentDto(c.ProjectCode, c.Source, c.DocumentNumber, c.Date, c.Amount))]);
    }
}
