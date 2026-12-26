using soft.square.net.WebApi.Contracts.Messaging;
using ModularBlazor.Module.ERP.Projects.Core;
using ModularBlazor.Module.ERP.Projects.Core.BillingAggregate;
using ModularBlazor.Module.ERP.Projects.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Projects.Core.CostAggregate;
using ModularBlazor.Module.ERP.Projects.Core.MilestoneAggregate;
using ModularBlazor.Module.ERP.Projects.Core.ProjectAggregate;
using ModularBlazor.Module.ERP.Projects.Core.RateAggregate;
using ModularBlazor.Module.ERP.Projects.Core.SettingsAggregate;
using ModularBlazor.Module.ERP.Projects.Core.TimesheetAggregate;
using ModularBlazor.Module.ERP.Projects.UseCases.Companies;
using ModularBlazor.Module.ERP.Projects.UseCases.Reports;

namespace ModularBlazor.Module.ERP.Projects.UseCases.Billing;

public static class BillingWords
{
    public static string Name(RunStatus status) => status.ToString().ToLowerInvariant();

    public static RunStatus? StatusFilter(string? word) => string.IsNullOrWhiteSpace(word) ? null : word.Trim().ToLowerInvariant() switch
    {
        "draft" => RunStatus.Draft,
        "drafted" => RunStatus.Drafted,
        "invoiced" => RunStatus.Invoiced,
        "released" => RunStatus.Released,
        _ => throw new DomainException("The status is draft, drafted, invoiced or released.")
    };
}

public sealed record BillingRunLineDto(int LineNumber, string Description, decimal Quantity, decimal UnitPrice, decimal Net);

public sealed record BillingCreditDto(string Number, decimal Net);

/// <param name="Status">draft, drafted (a draft invoice is in Finance), invoiced or released (the lines are free again).</param>
public sealed record BillingRunSummaryDto(
    int Number, string ProjectCode, string? ProjectNameEn, string? ProjectNameAr, string Status, DateOnly? PeriodFrom, DateOnly? PeriodTo, DateOnly InvoiceDate, decimal Net, string? InvoiceNumber, int Version);

/// <summary>A billing run: invoice lines at the billing rates (never a cost rate or a person), and where Finance has taken it to.</summary>
public sealed record BillingRunDto(
    int Number, string CompanyCode, string ProjectCode, string? ProjectNameEn, string? ProjectNameAr, string CustomerCode, string Status, DateOnly? PeriodFrom, DateOnly? PeriodTo, DateOnly InvoiceDate,
    string Reference, decimal Net, int? FinanceDocumentId, string? InvoiceNumber, decimal? InvoicedNet, decimal CreditedNet, IReadOnlyList<BillingRunLineDto> Lines, IReadOnlyList<BillingCreditDto> Credits,
    DateTimeOffset CreatedAt, string? CreatedBy, DateTimeOffset? SentAt, string? SentBy, DateTimeOffset? ReleasedAt, string? ReleasedReason, int Version);

/// <param name="From">Time and materials: the hours worked and costs dated from this day. Left out for a fixed-price project.</param>
/// <param name="To">Time and materials: up to this day (a period of at most a year).</param>
/// <param name="IncludeCosts">Time and materials: bill the booked expense claims and supplier bills of the period, at cost, with the hours.</param>
public sealed record BillingRunInput(string? ProjectCode, DateOnly? From, DateOnly? To, bool IncludeCosts, DateOnly InvoiceDate);

internal sealed class BillingReader(IReadRepository<Project> projects)
{
    public async Task<IReadOnlyDictionary<string, Project>> NamesAsync(string company, IEnumerable<string> codes, CancellationToken ct) =>
        (await projects.ListAsync(new ProjectsByCodesSpec(company, [.. codes.Distinct()]), ct)).ToDictionary(p => p.Code);

    public static BillingRunSummaryDto Summary(BillingRun r, IReadOnlyDictionary<string, Project> names)
    {
        names.TryGetValue(r.ProjectCode, out var p);
        return new(r.Number, r.ProjectCode, p?.NameEn, p?.NameAr, BillingWords.Name(r.Status), r.PeriodFrom, r.PeriodTo, r.InvoiceDate, r.Net, r.InvoiceNumber, r.Version);
    }

    public static BillingRunDto Dto(BillingRun r, Project? p) => new(
        r.Number, r.CompanyCode, r.ProjectCode, p?.NameEn, p?.NameAr, r.CustomerCode, BillingWords.Name(r.Status), r.PeriodFrom, r.PeriodTo, r.InvoiceDate, r.Reference, r.Net, r.FinanceDocumentId,
        r.InvoiceNumber, r.InvoicedNet, r.CreditedNet, [.. r.Lines.OrderBy(l => l.LineNumber).Select(l => new BillingRunLineDto(l.LineNumber, l.Description, l.Quantity, l.UnitPrice, l.Net))],
        [.. r.Credits.Select(c => new BillingCreditDto(c.Number, c.Net))], r.CreatedAt, r.CreatedBy, r.SentAt, r.SentBy, r.ReleasedAt, r.ReleasedReason, r.Version);
}

/// <summary>The runs of a company, newest first, for one project and one status or all. The caller needs <c>erp-projects.billing.read</c>.</summary>
public sealed record ListBillingRunsQuery(string Company, string? Project, string? Status) : IQuery<Result<IReadOnlyList<BillingRunSummaryDto>>>;

public sealed class ListBillingRunsHandler(IReadRepository<BillingRun> runs, IReadRepository<Project> projects, CompanyDirectory companies)
    : IQueryHandler<ListBillingRunsQuery, Result<IReadOnlyList<BillingRunSummaryDto>>>
{
    public async ValueTask<Result<IReadOnlyList<BillingRunSummaryDto>>> Handle(ListBillingRunsQuery query, CancellationToken ct)
    {
        var company = await companies.FindAsync(query.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, IReadOnlyList<BillingRunSummaryDto>>();
        var list = await runs.ListAsync(new BillingRunsSpec(company.Value.Code, query.Project, BillingWords.StatusFilter(query.Status)), ct);
        var names = await new BillingReader(projects).NamesAsync(company.Value.Code, list.Select(r => r.ProjectCode), ct);
        return Result<IReadOnlyList<BillingRunSummaryDto>>.Success([.. list.Select(r => BillingReader.Summary(r, names))]);
    }
}

public sealed record GetBillingRunQuery(string Company, int Number) : IQuery<Result<BillingRunDto>>;

public sealed class GetBillingRunHandler(IReadRepository<BillingRun> runs, IReadRepository<Project> projects, CompanyDirectory companies) : IQueryHandler<GetBillingRunQuery, Result<BillingRunDto>>
{
    public async ValueTask<Result<BillingRunDto>> Handle(GetBillingRunQuery query, CancellationToken ct)
    {
        var company = await companies.FindAsync(query.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, BillingRunDto>();
        if (await runs.FirstOrDefaultAsync(new BillingRunByNumberSpec(company.Value.Code, query.Number), ct) is not { } run) return Result<BillingRunDto>.NotFound($"There is no billing run {query.Number} in {company.Value.Code}.");
        return BillingReader.Dto(run, await projects.FirstOrDefaultAsync(new ProjectByCodeSpec(company.Value.Code, run.ProjectCode), ct));
    }
}

/// <summary>
/// Makes a billing run of one project: for time and materials, the approved billable hours worked in the period (each at the person's billing rate of its day, grouped by task, role and
/// rate) and, if asked, the booked costs of the period at cost; for a fixed-price project, the milestones that are done. What an earlier run that is not released took is left out, and
/// what this one takes is marked at once, so no hour is billed twice. An internal project is never billed.
/// </summary>
public sealed record CreateBillingRunCommand(string Company, BillingRunInput Input) : ICommand<Result<BillingRunDto>>;

public sealed class CreateBillingRunHandler(
    IRepository<BillingRun> runs, IReadRepository<Project> projects, IReadRepository<Timesheet> sheets, IReadRepository<Rate> rates, IReadRepository<ProjectCost> costs,
    IReadRepository<Milestone> milestones, IReadRepository<ProjectSettings> settings, CompanyDirectory companies, IAccessScopes access, TimeProvider clock)
    : ICommandHandler<CreateBillingRunCommand, Result<BillingRunDto>>
{
    public async ValueTask<Result<BillingRunDto>> Handle(CreateBillingRunCommand command, CancellationToken ct)
    {
        var company = await companies.FindAsync(command.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, BillingRunDto>();
        var code = company.Value.Code;
        var input = command.Input;
        if (string.IsNullOrWhiteSpace(input.ProjectCode)) return Result<BillingRunDto>.Invalid(new ValidationError("projectCode", "Choose the project to bill."));
        var projectCode = Rules.PartyCode(input.ProjectCode);
        if (await projects.FirstOrDefaultAsync(new ProjectByCodeSpec(code, projectCode, true), ct) is not { } project) return Result<BillingRunDto>.NotFound($"There is no project {projectCode} in {code}.");

        if (project.BillingType == BillingType.Internal) return Result<BillingRunDto>.Conflict("An internal project is never billed.");
        if (project.Status is ProjectStatus.Draft or ProjectStatus.Cancelled) return Result<BillingRunDto>.Conflict("Only a project that is active, on hold or completed is billed.");
        if (project.CustomerCode is null) return Result<BillingRunDto>.Conflict("The project has no customer to bill.");
        if ((await settings.FirstOrDefaultAsync(new ProjectSettingsByCompanySpec(code), ct))?.BillingRevenueAccount is null)
            return Result<BillingRunDto>.Conflict("Set the revenue account that invoices are booked to in the company's settings first.");

        var billed = (await runs.ListAsync(new BillingRunsOfProjectSpec(code, project.Code), ct)).SelectMany(r => r.Items).Select(i => (i.Source, i.SourceId)).ToHashSet();
        var lines = new List<BillingLineDetails>();
        var items = new List<BillingItemDetails>();
        DateOnly? from = null, to = null;

        if (project.BillingType == BillingType.FixedPrice)
        {
            foreach (var m in (await milestones.ListAsync(new MilestonesDoneSpec(code, project.Code), ct)).Where(m => !billed.Contains((BillingSource.Milestone, m.Id))))
            {
                lines.Add(new BillingLineDetails(m.NameEn, 1m, m.Amount));
                items.Add(new BillingItemDetails(BillingSource.Milestone, m.Id));
            }
            if (lines.Count == 0) return Result<BillingRunDto>.Conflict("No milestone that is done is waiting to be billed.");
        }
        else
        {
            if (input.From is not { } start || input.To is not { } end) return Result<BillingRunDto>.Invalid(new ValidationError("from", "Choose the period to bill."));
            if (end < start || end.DayNumber - start.DayNumber > 366) return Result<BillingRunDto>.Invalid(new ValidationError("to", "The period starts before it ends and is at most a year."));
            (from, to) = (start, end);

            var allRates = await rates.ListAsync(new RatesSpec(code, null, null), ct);
            var hours = new Dictionary<(int Task, string Role, decimal Rate), decimal>();
            // A week can start before the period, so the sheets are found from six days earlier; each line is placed by its own day.
            foreach (var sheet in await sheets.ListAsync(new TimesheetsSpec(code, null, TimesheetStatus.Approved, start.AddDays(-6), end), ct))
                foreach (var line in sheet.Lines.Where(l => l.Billable && l.ProjectCode == project.Code && l.Hours > 0 && l.Date >= start && l.Date <= end && !billed.Contains((BillingSource.Hours, l.Id))))
                {
                    var rate = Rate.Of(allRates, sheet.EmployeeNumber, project.Code, line.Date);
                    if (rate is null) return Result<BillingRunDto>.Conflict($"There is no billing rate for {sheet.EmployeeNumber} on {line.Date:yyyy-MM-dd}. Add a rate first.");
                    var key = (line.TaskNumber, rate.Role ?? "", rate.BillingRate);
                    hours[key] = hours.GetValueOrDefault(key) + line.Hours;
                    items.Add(new BillingItemDetails(BillingSource.Hours, line.Id));
                }
            foreach (var (key, total) in hours.OrderBy(h => h.Key.Task).ThenBy(h => h.Key.Role, StringComparer.Ordinal).ThenBy(h => h.Key.Rate))
            {
                var task = project.Tasks.FirstOrDefault(t => t.Number == key.Task)?.NameEn ?? $"Task {key.Task}";
                lines.Add(new BillingLineDetails(key.Role.Length == 0 ? task : $"{task} - {key.Role}", total, key.Rate));
            }

            if (input.IncludeCosts)
                foreach (var cost in (await costs.ListAsync(new ProjectCostsSpec(code, project.Code, start, end), ct)).Where(c => c.Amount > 0 && !billed.Contains((BillingSource.Cost, c.Id))))
                {
                    lines.Add(new BillingLineDetails(cost.Source == CostSource.Claim ? $"Expense claim {cost.DocumentNumber}" : $"Supplier bill {cost.DocumentNumber}", 1m, cost.Amount));
                    items.Add(new BillingItemDetails(BillingSource.Cost, cost.Id));
                }
            if (lines.Count == 0) return Result<BillingRunDto>.Conflict("There are no approved billable hours or costs in that period that were not billed before.");
        }

        var number = (await runs.FirstOrDefaultAsync(new LastBillingRunSpec(code), ct))?.Number + 1 ?? 1;
        var run = BillingRun.Create(code, number, project.Code, project.CustomerCode, from, to, input.InvoiceDate, lines, items, access.UserId, clock.GetUtcNow());
        await runs.AddAsync(run, ct);
        return BillingReader.Dto(run, project);
    }
}

/// <summary>Throws away a run that was not sent to Finance; its lines are free at once.</summary>
public sealed record DiscardBillingRunCommand(string Company, int Number, int Version) : ICommand<Result>;

public sealed class DiscardBillingRunHandler(IRepository<BillingRun> runs, CompanyDirectory companies) : ICommandHandler<DiscardBillingRunCommand, Result>
{
    public async ValueTask<Result> Handle(DiscardBillingRunCommand command, CancellationToken ct)
    {
        var company = await companies.FindAsync(command.Company, ct);
        if (!company.IsSuccess)
            return company.Status == ResultStatus.NotFound ? Result.NotFound([.. company.Errors]) : company.Status == ResultStatus.Unavailable ? Result.Unavailable([.. company.Errors]) : Result.Error(new ErrorList([.. company.Errors]));
        if (await runs.FirstOrDefaultAsync(new BillingRunByNumberSpec(company.Value.Code, command.Number), ct) is not { } run) return Result.NotFound($"There is no billing run {command.Number} in {company.Value.Code}.");
        if (run.Version != command.Version) return Result.Conflict(Stale.Message("The billing run"));
        run.EnsureDiscardable();
        await runs.DeleteAsync(run, ct);
        return Result.Success();
    }
}

/// <summary>
/// Asks Finance for the draft invoice (through its API as the caller, so the person needs Finance's permission to write customer invoices). The draft carries the run's reference. The invoice
/// is Finance's from then on: its approval, posting and credit notes happen there, and its events carry the outcome back.
/// </summary>
public sealed record SendBillingRunCommand(string Company, int Number, int Version) : ICommand<Result<BillingRunDto>>;

public sealed class SendBillingRunHandler(
    IRepository<BillingRun> runs, IReadRepository<Project> projects, IReadRepository<ProjectSettings> settings, IInvoiceDrafts drafts, CompanyDirectory companies, IAccessScopes access, TimeProvider clock)
    : ICommandHandler<SendBillingRunCommand, Result<BillingRunDto>>
{
    public async ValueTask<Result<BillingRunDto>> Handle(SendBillingRunCommand command, CancellationToken ct)
    {
        var company = await companies.FindAsync(command.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, BillingRunDto>();
        var code = company.Value.Code;
        if (await runs.FirstOrDefaultAsync(new BillingRunByNumberSpec(code, command.Number), ct) is not { } run) return Result<BillingRunDto>.NotFound($"There is no billing run {command.Number} in {code}.");
        if (run.Version != command.Version) return Result<BillingRunDto>.Conflict(Stale.Message("The billing run"));
        if (run.Status != RunStatus.Draft) return Result<BillingRunDto>.Conflict("The run was already sent to Finance.");
        var saved = await settings.FirstOrDefaultAsync(new ProjectSettingsByCompanySpec(code), ct);
        if (saved?.BillingRevenueAccount is not { } account) return Result<BillingRunDto>.Conflict("Set the revenue account that invoices are booked to in the company's settings first.");

        try
        {
            var made = await drafts.CreateAsync(new InvoiceDraft(code, run.CustomerCode, run.InvoiceDate, run.Reference, $"Project {run.ProjectCode}",
                [.. run.Lines.OrderBy(l => l.LineNumber).Select(l => new InvoiceDraftLine(l.Description, l.Quantity, l.UnitPrice, account, saved.BillingTaxCode))]), ct);
            run.Sent(made.Id, access.UserId, clock.GetUtcNow());
        }
        catch (InvoiceRefusedException e)
        {
            return Result<BillingRunDto>.Conflict($"Finance did not make the invoice: {e.Message}");
        }
        catch (FinanceUnavailableException e)
        {
            return Result<BillingRunDto>.Unavailable($"Finance cannot be reached, so the invoice was not made. Try again later. ({e.Message})");
        }
        await runs.UpdateAsync(run, ct);
        return BillingReader.Dto(run, await projects.FirstOrDefaultAsync(new ProjectByCodeSpec(code, run.ProjectCode), ct));
    }
}

/// <summary>This module's copy of <c>erp-finance.sales-posted.v1</c>: a posted invoice or credit note (only what billing reads).</summary>
public sealed record SalesPosted(string CompanyCode, string Kind, string Number, decimal Net, string? OriginalNumber, string? Reference = null);

/// <summary><c>erp-finance.sales-draft-removed.v1</c>: a draft invoice with a reference was deleted.</summary>
public sealed record SalesDraftRemoved(string CompanyCode, string Reference);

/// <summary>
/// Follows Finance's posted invoices: the invoice with a run's reference marks the run invoiced (with its number); a credit note of that invoice counts against it, and when credit notes
/// take back the whole of it the run is released and its lines are free to be billed again. The platform saves with the inbox row, so it never saves.
/// </summary>
public sealed class SalesPostedHandler(IRepository<BillingRun> runs, TimeProvider clock, ProjectSnapshots snapshots) : IIntegrationEventHandler
{
    public async Task HandleAsync(IntegrationEnvelope envelope, CancellationToken ct)
    {
        var e = envelope.DataAs<SalesPosted>();
        var company = Rules.PartyCode(e.CompanyCode);
        if (string.Equals(e.Kind, "invoice", StringComparison.OrdinalIgnoreCase))
        {
            if (e.Reference is null || !e.Reference.StartsWith(BillingRun.ReferencePrefix, StringComparison.Ordinal)) return;
            if (await runs.FirstOrDefaultAsync(new BillingRunByReferenceSpec(company, e.Reference), ct) is { } run && run.Invoiced(e.Number, e.Net))
                await snapshots.PublishAsync(company, [run.ProjectCode], new PendingChange(Run: run), ct);
        }
        else if (e.OriginalNumber is not null && await runs.FirstOrDefaultAsync(new BillingRunByInvoiceSpec(company, e.OriginalNumber), ct) is { } run)
        {
            if (run.Credited(e.Number, e.Net, clock.GetUtcNow()).Changed) await snapshots.PublishAsync(company, [run.ProjectCode], new PendingChange(Run: run), ct);
        }
    }
}

/// <summary>A draft invoice made for a run was deleted in Finance: the run's lines are free again. A posted invoice is never deleted, so only a run still at the draft stages is freed.</summary>
public sealed class SalesDraftRemovedHandler(IRepository<BillingRun> runs, TimeProvider clock) : IIntegrationEventHandler
{
    public async Task HandleAsync(IntegrationEnvelope envelope, CancellationToken ct)
    {
        var e = envelope.DataAs<SalesDraftRemoved>();
        if (!e.Reference.StartsWith(BillingRun.ReferencePrefix, StringComparison.Ordinal)) return;
        if (await runs.FirstOrDefaultAsync(new BillingRunByReferenceSpec(Rules.PartyCode(e.CompanyCode), e.Reference), ct) is { Status: RunStatus.Draft or RunStatus.Drafted } run)
            run.Release("The draft invoice was deleted in Finance.", clock.GetUtcNow());
    }
}
