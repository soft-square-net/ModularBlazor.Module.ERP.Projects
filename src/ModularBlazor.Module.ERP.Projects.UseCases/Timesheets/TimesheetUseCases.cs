using soft.square.net.WebApi.Contracts.Messaging;
using ModularBlazor.Module.ERP.Projects.Core;
using ModularBlazor.Module.ERP.Projects.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Projects.Core.EmployeeAggregate;
using ModularBlazor.Module.ERP.Projects.Core.ProjectAggregate;
using ModularBlazor.Module.ERP.Projects.Core.RateAggregate;
using ModularBlazor.Module.ERP.Projects.Core.SettingsAggregate;
using ModularBlazor.Module.ERP.Projects.Core.TimesheetAggregate;
using ModularBlazor.Module.ERP.Projects.UseCases.Companies;
using ModularBlazor.Module.ERP.Projects.UseCases.Reports;

namespace ModularBlazor.Module.ERP.Projects.UseCases.Timesheets;

public static class TimesheetWords
{
    public static string Name(TimesheetStatus status) => status.ToString().ToLowerInvariant();

    public static string Name(LedgerStatus status) => status.ToString().ToLowerInvariant();

    public static TimesheetStatus? StatusFilter(string? word) => string.IsNullOrWhiteSpace(word) ? null : word.Trim().ToLowerInvariant() switch
    {
        "draft" => TimesheetStatus.Draft,
        "submitted" => TimesheetStatus.Submitted,
        "approved" => TimesheetStatus.Approved,
        "rejected" => TimesheetStatus.Rejected,
        _ => throw new DomainException("The status is draft, submitted, approved or rejected.")
    };
}

public sealed record TimesheetLineDto(int LineNumber, string ProjectCode, int TaskNumber, DateOnly Date, decimal Hours, string? Note, bool Billable);

/// <summary>A timesheet. It carries hours and who handled it, never a rate or a cost (costs are read with the rates, in the reports).</summary>
public sealed record TimesheetDto(
    int Id, string CompanyCode, string EmployeeNumber, string? EmployeeNameEn, string? EmployeeNameAr, DateOnly WeekStart, DateOnly WeekEnd, string Status, IReadOnlyList<TimesheetLineDto> Lines,
    decimal TotalHours, DateTimeOffset CreatedAt, string? CreatedBy, DateTimeOffset? SubmittedAt, string? SubmittedBy, DateTimeOffset? DecidedAt, string? DecidedBy, string? RejectedReason,
    string LedgerStatus, string? LedgerEntry, string? LedgerCode, string? LedgerReason, int Version);

public sealed record TimesheetSummaryDto(
    int Id, string EmployeeNumber, string? EmployeeNameEn, string? EmployeeNameAr, DateOnly WeekStart, string Status, decimal TotalHours, int Lines, string LedgerStatus, int Version);

public sealed record TimesheetLineInput(string? ProjectCode, int TaskNumber, DateOnly Date, decimal Hours, string? Note, bool Billable);

internal sealed class TimesheetReader(IReadRepository<EmployeeCopy> employees, IReadRepository<Project> projects, IReadRepository<ProjectSettings> settings)
{
    public async Task<EmployeeCopy?> EmployeeAsync(string company, string? number, CancellationToken ct) =>
        string.IsNullOrWhiteSpace(number) ? null : await employees.FirstOrDefaultAsync(new EmployeeCopyByNumberSpec(company, Rules.PartyCode(number)), ct);

    public async Task<TimesheetSettings> SettingsAsync(string company, CancellationToken ct) =>
        TimesheetSettings.Of(await settings.FirstOrDefaultAsync(new ProjectSettingsByCompanySpec(company), ct));

    /// <summary>The company's projects named by the lines (with their tasks), by code.</summary>
    public async Task<IReadOnlyDictionary<string, Project>> ProjectsAsync(string company, IEnumerable<string?> codes, CancellationToken ct)
    {
        var wanted = codes.Where(c => !string.IsNullOrWhiteSpace(c)).Select(c => Rules.Code(c)).ToHashSet();
        if (wanted.Count == 0) return new Dictionary<string, Project>();
        var found = await projects.ListAsync(new ProjectsByCodesSpec(company, wanted), ct);
        return found.ToDictionary(p => p.Code);
    }

    public TimesheetDto Dto(Timesheet t, EmployeeCopy? employee) => new(
        t.Id, t.CompanyCode, t.EmployeeNumber, employee?.NameEn, employee?.NameAr, t.WeekStart, t.WeekEnd, TimesheetWords.Name(t.Status),
        [.. t.Lines.OrderBy(l => l.LineNumber).Select(l => new TimesheetLineDto(l.LineNumber, l.ProjectCode, l.TaskNumber, l.Date, l.Hours, l.Note, l.Billable))], t.TotalHours,
        t.CreatedAt, t.CreatedBy, t.SubmittedAt, t.SubmittedBy, t.DecidedAt, t.DecidedBy, t.RejectedReason,
        TimesheetWords.Name(t.LedgerStatus), t.LedgerEntry, t.LedgerCode, t.LedgerReason, t.Version);

    public async Task<TimesheetDto> DtoAsync(Timesheet t, CancellationToken ct) => Dto(t, await EmployeeAsync(t.CompanyCode, t.EmployeeNumber, ct));
}

public sealed record ListTimesheetsQuery(string Company, string? Employee, string? Status, DateOnly? From, DateOnly? To) : IQuery<Result<IReadOnlyList<TimesheetSummaryDto>>>;

public sealed class ListTimesheetsHandler(IReadRepository<Timesheet> sheets, IReadRepository<EmployeeCopy> employees, CompanyDirectory companies)
    : IQueryHandler<ListTimesheetsQuery, Result<IReadOnlyList<TimesheetSummaryDto>>>
{
    public async ValueTask<Result<IReadOnlyList<TimesheetSummaryDto>>> Handle(ListTimesheetsQuery query, CancellationToken ct)
    {
        var company = await companies.FindAsync(query.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, IReadOnlyList<TimesheetSummaryDto>>();
        var found = await sheets.ListAsync(new TimesheetsSpec(company.Value.Code, query.Employee, TimesheetWords.StatusFilter(query.Status), query.From, query.To), ct);
        var names = (await employees.ListAsync(new EmployeeCopiesSpec(company.Value.Code, null, false, 5000), ct)).ToDictionary(e => e.Number);
        return Result<IReadOnlyList<TimesheetSummaryDto>>.Success([.. found.Select(t =>
        {
            names.TryGetValue(t.EmployeeNumber, out var e);
            return new TimesheetSummaryDto(t.Id, t.EmployeeNumber, e?.NameEn, e?.NameAr, t.WeekStart, TimesheetWords.Name(t.Status), t.TotalHours, t.Lines.Count, TimesheetWords.Name(t.LedgerStatus), t.Version);
        })]);
    }
}

public sealed record GetTimesheetQuery(string Company, int Id) : IQuery<Result<TimesheetDto>>;

public sealed class GetTimesheetHandler(IReadRepository<Timesheet> sheets, IReadRepository<EmployeeCopy> employees, IReadRepository<Project> projects, IReadRepository<ProjectSettings> settings, CompanyDirectory companies)
    : IQueryHandler<GetTimesheetQuery, Result<TimesheetDto>>
{
    public async ValueTask<Result<TimesheetDto>> Handle(GetTimesheetQuery query, CancellationToken ct)
    {
        var company = await companies.FindAsync(query.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, TimesheetDto>();
        return await sheets.FirstOrDefaultAsync(new TimesheetByIdSpec(company.Value.Code, query.Id), ct) is { } sheet
            ? await new TimesheetReader(employees, projects, settings).DtoAsync(sheet, ct)
            : Result<TimesheetDto>.NotFound($"There is no timesheet {query.Id} in {query.Company}.");
    }
}

public sealed record OpenTimesheetCommand(string Company, string Employee, DateOnly Date) : ICommand<Result<TimesheetDto>>;

/// <summary>Opens the draft of the week the date falls in for a person, or returns the sheet already there (one sheet per person per week).</summary>
public sealed class OpenTimesheetHandler(
    IRepository<Timesheet> sheets, IReadRepository<EmployeeCopy> employees, IReadRepository<Project> projects, IReadRepository<ProjectSettings> settings, CompanyDirectory companies,
    IAccessScopes access, TimeProvider clock) : ICommandHandler<OpenTimesheetCommand, Result<TimesheetDto>>
{
    public async ValueTask<Result<TimesheetDto>> Handle(OpenTimesheetCommand command, CancellationToken ct)
    {
        var company = await companies.FindAsync(command.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, TimesheetDto>();
        var reader = new TimesheetReader(employees, projects, settings);
        var employee = await reader.EmployeeAsync(company.Value.Code, command.Employee, ct);
        if (employee is null) return Result<TimesheetDto>.NotFound($"There is no employee {command.Employee} in {company.Value.Code}.");
        var rules = await reader.SettingsAsync(company.Value.Code, ct);
        var week = rules.WeekStartOf(command.Date);
        if (await sheets.FirstOrDefaultAsync(new TimesheetOfWeekSpec(company.Value.Code, employee.Number, week), ct) is { } existing) return reader.Dto(existing, employee);
        var sheet = Timesheet.Create(company.Value.Code, employee, command.Date, rules, access.UserId, clock.GetUtcNow());
        await sheets.AddAsync(sheet, ct);
        return reader.Dto(sheet, employee);
    }
}

public sealed record SaveTimesheetCommand(string Company, int Id, int Version, IReadOnlyList<TimesheetLineInput> Lines) : ICommand<Result<TimesheetDto>>;

/// <summary>Replaces all the lines of a draft (the screen sends the whole week).</summary>
public sealed class SaveTimesheetHandler(IRepository<Timesheet> sheets, IReadRepository<EmployeeCopy> employees, IReadRepository<Project> projects, IReadRepository<ProjectSettings> settings, CompanyDirectory companies)
    : ICommandHandler<SaveTimesheetCommand, Result<TimesheetDto>>
{
    public async ValueTask<Result<TimesheetDto>> Handle(SaveTimesheetCommand command, CancellationToken ct)
    {
        var company = await companies.FindAsync(command.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, TimesheetDto>();
        var sheet = await sheets.FirstOrDefaultAsync(new TimesheetByIdSpec(company.Value.Code, command.Id), ct);
        if (sheet is null) return Result<TimesheetDto>.NotFound($"There is no timesheet {command.Id} in {command.Company}.");
        if (sheet.Version != command.Version) return Result<TimesheetDto>.Conflict(Stale.Message("The timesheet"));
        var reader = new TimesheetReader(employees, projects, settings);
        var employee = await reader.EmployeeAsync(sheet.CompanyCode, sheet.EmployeeNumber, ct) ?? throw new DomainException($"{sheet.EmployeeNumber} is not an employee of {sheet.CompanyCode}.");
        var lines = command.Lines.Select(l => new TimesheetLineDetails(l.ProjectCode ?? "", l.TaskNumber, l.Date, l.Hours, l.Note, l.Billable)).ToList();
        sheet.Edit(lines, await reader.ProjectsAsync(sheet.CompanyCode, lines.Select(l => l.ProjectCode), ct), employee, await reader.SettingsAsync(sheet.CompanyCode, ct));
        await sheets.UpdateAsync(sheet, ct);
        return reader.Dto(sheet, employee);
    }
}

public enum TimesheetStep { Submit, Approve, Reject, Reopen }

public sealed record MoveTimesheetCommand(string Company, int Id, int Version, TimesheetStep Step, string? Reason = null) : ICommand<Result<TimesheetDto>>;

/// <summary>Submit, approve, reject (with a reason) or reopen. Approving costs the lines at the rates of their days; nothing is sent to Finance until someone sends it.</summary>
public sealed class MoveTimesheetHandler(
    IRepository<Timesheet> sheets, IReadRepository<Rate> rates, IReadRepository<EmployeeCopy> employees, IReadRepository<Project> projects, IReadRepository<ProjectSettings> settings,
    CompanyDirectory companies, IAccessScopes access, TimeProvider clock, ProjectSnapshots snapshots) : ICommandHandler<MoveTimesheetCommand, Result<TimesheetDto>>
{
    public async ValueTask<Result<TimesheetDto>> Handle(MoveTimesheetCommand command, CancellationToken ct)
    {
        var company = await companies.FindAsync(command.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, TimesheetDto>();
        var sheet = await sheets.FirstOrDefaultAsync(new TimesheetByIdSpec(company.Value.Code, command.Id), ct);
        if (sheet is null) return Result<TimesheetDto>.NotFound($"There is no timesheet {command.Id} in {command.Company}.");
        if (sheet.Version != command.Version) return Result<TimesheetDto>.Conflict(Stale.Message("The timesheet"));
        var reader = new TimesheetReader(employees, projects, settings);
        var employee = await reader.EmployeeAsync(sheet.CompanyCode, sheet.EmployeeNumber, ct);
        var now = clock.GetUtcNow();
        switch (command.Step)
        {
            case TimesheetStep.Submit:
                sheet.Submit(access.UserId, now, await reader.ProjectsAsync(sheet.CompanyCode, sheet.Lines.Select(l => l.ProjectCode), ct),
                    employee ?? throw new DomainException($"{sheet.EmployeeNumber} is not an employee of {sheet.CompanyCode}."), await reader.SettingsAsync(sheet.CompanyCode, ct));
                break;
            case TimesheetStep.Approve:
                sheet.Approve(access.UserId, now, [.. await rates.ListAsync(new RatesOfEmployeeSpec(sheet.CompanyCode, sheet.EmployeeNumber), ct)]);
                await snapshots.PublishAsync(sheet.CompanyCode, sheet.Lines.Select(l => l.ProjectCode), new PendingChange(Sheet: sheet), ct);
                break;
            case TimesheetStep.Reject: sheet.Reject(command.Reason, access.UserId, now); break;
            default: sheet.Reopen(); break;
        }
        await sheets.UpdateAsync(sheet, ct);
        return reader.Dto(sheet, employee);
    }
}

public sealed record DeleteTimesheetCommand(string Company, int Id) : ICommand<Result>;

public sealed class DeleteTimesheetHandler(IRepository<Timesheet> sheets) : ICommandHandler<DeleteTimesheetCommand, Result>
{
    public async ValueTask<Result> Handle(DeleteTimesheetCommand command, CancellationToken ct)
    {
        var sheet = await sheets.FirstOrDefaultAsync(new TimesheetByIdSpec(Rules.PartyCode(command.Company), command.Id), ct);
        if (sheet is null) return Result.NotFound($"There is no timesheet {command.Id} in {command.Company}.");
        sheet.EnsureDeletable();
        await sheets.DeleteAsync(sheet, ct);
        return Result.Success();
    }
}

// The messages as Finance reads and writes them (its own copy of them). A shape never changes.

public sealed record DocumentRef(string SourceModule, string DocumentType, string DocumentId, int Version);

public sealed record PostingLine(string Role, decimal Amount, string? CostCentre = null);

public sealed record PostingRequested(DocumentRef Document, string CompanyCode, DateOnly Date, string Currency, IReadOnlyList<PostingLine> Lines, string? Description = null);

public sealed record EntryPosted(DocumentRef Document, string CompanyCode, string EntryNumber, DateOnly Date);

public sealed record PostingRejected(DocumentRef Document, string CompanyCode, string Code, string Reason);

/// <summary>
/// The cost entry of an approved timesheet: one debit line per project (the project code as the cost centre) for what its hours cost, and one credit line for the whole, as
/// labour applied. The company's posting rules give the accounts for these roles of the <c>timesheet-cost</c> document type.
/// </summary>
public static class LedgerRequests
{
    public const string SourceModule = "erp-projects";
    public const string CostType = "timesheet-cost";
    public const string ProjectCostRole = "project-cost";
    public const string LabourAppliedRole = "labour-applied";

    public static string IdOf(Timesheet sheet) => $"{sheet.CompanyCode}:{sheet.EmployeeNumber}:{sheet.WeekStart:yyyy-MM-dd}";

    public static IReadOnlyList<PostingLine> Lines(Timesheet sheet)
    {
        var perProject = sheet.Lines.GroupBy(l => l.ProjectCode).OrderBy(g => g.Key).Select(g => new PostingLine(ProjectCostRole, g.Sum(l => l.Cost ?? 0), g.Key)).Where(l => l.Amount != 0).ToList();
        var total = perProject.Sum(l => l.Amount);
        return total == 0 ? [] : [.. perProject, new PostingLine(LabourAppliedRole, total)];
    }

    public static void Send(IIntegrationEvents events, Timesheet sheet, IReadOnlyList<PostingLine> lines, string currency, int attempt) =>
        events.Publish(ProjectsEvents.PostingRequested,
            new PostingRequested(new DocumentRef(SourceModule, CostType, IdOf(sheet), attempt), sheet.CompanyCode, sheet.LedgerDate, currency, lines, $"Timesheet {sheet.EmployeeNumber} week of {sheet.WeekStart:yyyy-MM-dd}"),
            $"{CostType}:{IdOf(sheet)}");
}

public sealed record SendTimesheetToLedgerCommand(string Company, int Id, int Version) : ICommand<Result<TimesheetDto>>;

public sealed class SendTimesheetToLedgerHandler(IRepository<Timesheet> sheets, IReadRepository<EmployeeCopy> employees, IReadRepository<Project> projects, IReadRepository<ProjectSettings> settings,
    CompanyDirectory companies, IIntegrationEvents events) : ICommandHandler<SendTimesheetToLedgerCommand, Result<TimesheetDto>>
{
    public async ValueTask<Result<TimesheetDto>> Handle(SendTimesheetToLedgerCommand command, CancellationToken ct)
    {
        var company = await companies.FindAsync(command.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, TimesheetDto>();
        var sheet = await sheets.FirstOrDefaultAsync(new TimesheetByIdSpec(company.Value.Code, command.Id), ct);
        if (sheet is null) return Result<TimesheetDto>.NotFound($"There is no timesheet {command.Id} in {command.Company}.");
        if (sheet.Version != command.Version) return Result<TimesheetDto>.Conflict(Stale.Message("The timesheet"));
        if (sheet.Status != TimesheetStatus.Approved) return Result<TimesheetDto>.Conflict("Only an approved timesheet is booked in Finance.");
        if (sheet.LedgerStatus == LedgerStatus.Posted) return Result<TimesheetDto>.Conflict("The timesheet is already booked in Finance.");
        if (sheet.LedgerStatus == LedgerStatus.Pending) return Result<TimesheetDto>.Conflict("The timesheet was sent to Finance and is waiting for its answer.");
        var lines = LedgerRequests.Lines(sheet);
        if (lines.Count == 0) return Result<TimesheetDto>.Conflict("The timesheet has no cost to book in Finance.");
        LedgerRequests.Send(events, sheet, lines, company.Value.BaseCurrency, sheet.SendToLedger());
        await sheets.UpdateAsync(sheet, ct);
        return await new TimesheetReader(employees, projects, settings).DtoAsync(sheet, ct);
    }
}

/// <summary>Takes <c>erp-finance.entry-posted.v1</c>: the cost entry is written. The platform saves with the inbox row.</summary>
public sealed class EntryPostedHandler(IRepository<Timesheet> sheets) : IIntegrationEventHandler
{
    public async Task HandleAsync(IntegrationEnvelope envelope, CancellationToken ct)
    {
        var answer = envelope.DataAs<EntryPosted>();
        if (await LedgerAnswers.FindAsync(sheets, answer.Document, answer.CompanyCode, ct) is { } sheet) sheet.LedgerBooked(answer.Document!.Version, answer.EntryNumber);
    }
}

/// <summary>Takes <c>erp-finance.posting-rejected.v1</c>: Finance refused. The sheet shows why and the entry can be sent again.</summary>
public sealed class PostingRejectedHandler(IRepository<Timesheet> sheets) : IIntegrationEventHandler
{
    public async Task HandleAsync(IntegrationEnvelope envelope, CancellationToken ct)
    {
        var answer = envelope.DataAs<PostingRejected>();
        if (await LedgerAnswers.FindAsync(sheets, answer.Document, answer.CompanyCode, ct) is { } sheet) sheet.LedgerRefused(answer.Document!.Version, answer.Code, answer.Reason);
    }
}

internal static class LedgerAnswers
{
    /// <summary>The sheet an answer is about (document id company:employee:week start), or null for another module's document, a sheet that is gone, or a malformed answer.</summary>
    public static async Task<Timesheet?> FindAsync(IRepository<Timesheet> sheets, DocumentRef? reference, string? company, CancellationToken ct)
    {
        if (reference is null || reference.SourceModule != LedgerRequests.SourceModule || reference.DocumentType != LedgerRequests.CostType || string.IsNullOrWhiteSpace(company)) return null;
        var parts = (reference.DocumentId ?? "").Split(':');
        if (parts.Length != 3 || !DateOnly.TryParseExact(parts[2], "yyyy-MM-dd", out var week)) return null;
        if (!string.Equals(parts[0], company.Trim(), StringComparison.OrdinalIgnoreCase)) return null;
        return await sheets.FirstOrDefaultAsync(new TimesheetByKeySpec(parts[0].ToUpperInvariant(), parts[1].ToUpperInvariant(), week), ct);
    }
}
