using ModularBlazor.Module.ERP.Projects.Core.EmployeeAggregate;
using ModularBlazor.Module.ERP.Projects.Core.ProjectAggregate;
using ModularBlazor.Module.ERP.Projects.Core.RateAggregate;
using ModularBlazor.Module.ERP.Projects.Core.SettingsAggregate;

namespace ModularBlazor.Module.ERP.Projects.Core.TimesheetAggregate;

public enum TimesheetStatus
{
    /// <summary>Being written; whoever may write timesheets changes it.</summary>
    Draft,

    /// <summary>Handed in and waiting for someone other than the person who handed it in.</summary>
    Submitted,

    /// <summary>Approved: read-only, costed at the rates of each day.</summary>
    Approved,

    /// <summary>Turned down with a reason; may be reopened as a draft.</summary>
    Rejected
}

[System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter<LedgerStatus>))]
public enum LedgerStatus { None, Pending, Posted, Rejected }

/// <summary>What a line is as typed.</summary>
public sealed record TimesheetLineDetails(string ProjectCode, int TaskNumber, DateOnly Date, decimal Hours, string? Note, bool Billable);

public sealed class TimesheetLine
{
    private TimesheetLine() { } // EF Core

    internal TimesheetLine(int lineNumber, string projectCode, int taskNumber, DateOnly date, decimal hours, string? note, bool billable) =>
        (LineNumber, ProjectCode, TaskNumber, Date, Hours, Note, Billable) = (lineNumber, projectCode, taskNumber, date, hours, note, billable);

    public int Id { get; private set; }
    public int LineNumber { get; private set; }
    public string ProjectCode { get; private set; } = "";
    public int TaskNumber { get; private set; }
    public DateOnly Date { get; private set; }
    public decimal Hours { get; private set; }
    public string? Note { get; private set; }
    public bool Billable { get; private set; }

    /// <summary>The person's cost rate on the day, kept when the sheet was approved; null before.</summary>
    public decimal? CostRate { get; private set; }

    /// <summary>Hours at <see cref="CostRate"/>, kept when the sheet was approved; null before.</summary>
    public decimal? Cost { get; private set; }

    internal void ApplyCost(decimal rate)
    {
        CostRate = rate;
        Cost = decimal.Round(Hours * rate, 2, MidpointRounding.AwayFromZero);
    }
}

/// <summary>
/// One person's hours for one week of a company: lines of project, task, date and quarter hours, billable or not. The week starts on the company's day; every line falls in it, on a project
/// that is active and a task that is on, and no day goes over the company's daily cap. Draft, Submitted, then Approved by someone other than the person who submitted it (or Rejected with a
/// reason, which may be reopened). Approving costs each line at the person's cost rate of its day and keeps the rate on the line; an approved sheet is never changed (a correction is a
/// line on a later open sheet). The cost goes to Finance as one entry per sheet.
/// </summary>
public sealed class Timesheet : AggregateRoot<int>, ITenantOwned
{
    public const int MaxLines = 200;

    private readonly List<TimesheetLine> _lines = [];

    private Timesheet() { } // EF Core

    public string TenantId { get; set; } = "";
    public string CompanyCode { get; private set; } = "";
    public string EmployeeNumber { get; private set; } = "";
    public DateOnly WeekStart { get; private set; }
    public DateOnly WeekEnd => WeekStart.AddDays(6);
    public TimesheetStatus Status { get; private set; }
    public IReadOnlyList<TimesheetLine> Lines => _lines;

    public DateTimeOffset CreatedAt { get; private set; }
    public string? CreatedBy { get; private set; }
    public DateTimeOffset? SubmittedAt { get; private set; }
    public string? SubmittedBy { get; private set; }
    public DateTimeOffset? DecidedAt { get; private set; }
    public string? DecidedBy { get; private set; }
    public string? RejectedReason { get; private set; }

    public LedgerStatus LedgerStatus { get; private set; }
    public int LedgerAttempt { get; private set; }
    public string? LedgerEntry { get; private set; }
    public string? LedgerCode { get; private set; }
    public string? LedgerReason { get; private set; }

    public int Version { get; private set; }

    public decimal TotalHours => _lines.Sum(l => l.Hours);

    /// <summary>What the hours cost; null until the sheet is approved.</summary>
    public decimal? TotalCost => Status == TimesheetStatus.Approved ? _lines.Sum(l => l.Cost ?? 0) : null;

    public static Timesheet Create(string companyCode, EmployeeCopy employee, DateOnly date, TimesheetSettings settings, string? user, DateTimeOffset at)
    {
        if (employee.CompanyCode != Rules.PartyCode(companyCode)) throw new DomainException("The person is not an employee of the company.");
        if (!employee.CanWork) throw new DomainException($"{employee.Number} has left the company and cannot book hours.");
        return new Timesheet
        {
            CompanyCode = employee.CompanyCode, EmployeeNumber = employee.Number, WeekStart = settings.WeekStartOf(date), CreatedAt = at, CreatedBy = Rules.Text(user, 100, "user")
        };
    }

    /// <summary>Checks lines against the week, the projects, the tasks and the cap, and returns them numbered.</summary>
    private List<TimesheetLine> Check(IReadOnlyList<TimesheetLineDetails> lines, IReadOnlyDictionary<string, Project> projects, TimesheetSettings settings)
    {
        if (lines.Count > MaxLines) throw new DomainException($"A timesheet has at most {MaxLines} lines.");
        var built = new List<TimesheetLine>();
        foreach (var (l, index) in lines.Select((l, i) => (l, i + 1)))
        {
            var code = Rules.Code(l.ProjectCode);
            if (!projects.TryGetValue(code, out var project) || project.CompanyCode != CompanyCode) throw new DomainException($"Line {index}: there is no project {code} in {CompanyCode}.");
            if (project.Status != ProjectStatus.Active) throw new DomainException($"Line {index}: hours are booked on an active project; {code} is {project.Status.ToString().ToLowerInvariant()}.");
            var task = project.Tasks.FirstOrDefault(t => t.Number == l.TaskNumber) ?? throw new DomainException($"Line {index}: there is no task {l.TaskNumber} in {code}.");
            if (!task.IsActive) throw new DomainException($"Line {index}: the task {l.TaskNumber} of {code} is switched off.");
            if (l.Date < WeekStart || l.Date > WeekEnd) throw new DomainException($"Line {index}: the date {l.Date:yyyy-MM-dd} is outside the week {WeekStart:yyyy-MM-dd} to {WeekEnd:yyyy-MM-dd}.");
            if (l.Hours <= 0) throw new DomainException($"Line {index}: the hours are more than 0.");
            if (l.Hours % 0.25m != 0) throw new DomainException($"Line {index}: the hours are in quarter hours (0.25, 0.5, 0.75, 1 and so on).");
            if (l.Billable && project.BillingType == BillingType.Internal) throw new DomainException($"Line {index}: hours on the internal project {code} are not billable.");
            built.Add(new TimesheetLine(index, code, l.TaskNumber, l.Date, l.Hours, Rules.Text(l.Note, Rules.NoteMaxLength, "note"), l.Billable));
        }
        foreach (var day in built.GroupBy(l => l.Date))
            if (day.Sum(l => l.Hours) > settings.DailyCapHours)
                throw new DomainException($"{day.Key:yyyy-MM-dd} has {day.Sum(l => l.Hours):0.##} hours; the most one person books in a day is {settings.DailyCapHours:0.##}.");
        return built;
    }

    /// <summary>Replaces all the lines of a draft.</summary>
    public void Edit(IReadOnlyList<TimesheetLineDetails> lines, IReadOnlyDictionary<string, Project> projects, EmployeeCopy employee, TimesheetSettings settings)
    {
        if (Status != TimesheetStatus.Draft) throw new DomainException("Only a draft timesheet can be changed.");
        EnsureCanWork(employee);
        var built = Check(lines, projects, settings);
        _lines.Clear();
        _lines.AddRange(built);
        Version++;
    }

    private void EnsureCanWork(EmployeeCopy employee)
    {
        if (employee.Number != EmployeeNumber || !employee.CanWork) throw new DomainException($"{EmployeeNumber} has left the company and cannot book hours.");
    }

    /// <summary>Hands the draft in. The projects and tasks must still be open for hours.</summary>
    public void Submit(string? user, DateTimeOffset at, IReadOnlyDictionary<string, Project> projects, EmployeeCopy employee, TimesheetSettings settings)
    {
        if (Status != TimesheetStatus.Draft) throw new DomainException("Only a draft timesheet is submitted.");
        if (_lines.Count == 0) throw new DomainException("A timesheet needs at least one line.");
        EnsureCanWork(employee);
        Check([.. _lines.Select(l => new TimesheetLineDetails(l.ProjectCode, l.TaskNumber, l.Date, l.Hours, l.Note, l.Billable))], projects, settings);
        (Status, SubmittedAt, SubmittedBy, RejectedReason) = (TimesheetStatus.Submitted, at, Rules.Text(user, 100, "user"), null);
        Version++;
    }

    /// <summary>
    /// The person who submitted the sheet cannot approve it. Every line is costed at the person's cost rate on its day (the project's row before the default); a day with no rate
    /// refuses the approval and names the day.
    /// </summary>
    public void Approve(string? user, DateTimeOffset at, IReadOnlyCollection<Rate> rates)
    {
        if (Status != TimesheetStatus.Submitted) throw new DomainException("Only a submitted timesheet is approved.");
        if (user is not null && user == SubmittedBy) throw new DomainException("The person who submitted the timesheet cannot approve it.");
        var missing = _lines.Where(l => Rate.Of(rates, EmployeeNumber, l.ProjectCode, l.Date) is null).Select(l => $"{l.ProjectCode} on {l.Date:yyyy-MM-dd}").Distinct().ToList();
        if (missing.Count > 0) throw new DomainException($"There is no cost rate for {EmployeeNumber} for {string.Join(", ", missing)}. Add a rate first.");
        foreach (var l in _lines) l.ApplyCost(Rate.Of(rates, EmployeeNumber, l.ProjectCode, l.Date)!.CostRate);
        (Status, DecidedAt, DecidedBy) = (TimesheetStatus.Approved, at, Rules.Text(user, 100, "user"));
        Version++;
    }

    public void Reject(string? reason, string? user, DateTimeOffset at)
    {
        if (Status != TimesheetStatus.Submitted) throw new DomainException("Only a submitted timesheet is rejected.");
        if (user is not null && user == SubmittedBy) throw new DomainException("The person who submitted the timesheet cannot reject it.");
        var text = Rules.Text(reason, Rules.ReasonMaxLength, "reason") ?? throw new DomainException("A rejection needs a reason.");
        (Status, DecidedAt, DecidedBy, RejectedReason) = (TimesheetStatus.Rejected, at, Rules.Text(user, 100, "user"), text);
        Version++;
    }

    /// <summary>A rejected sheet goes back to a draft to be corrected and submitted again.</summary>
    public void Reopen()
    {
        if (Status != TimesheetStatus.Rejected) throw new DomainException("Only a rejected timesheet is reopened.");
        (Status, SubmittedAt, SubmittedBy, DecidedAt, DecidedBy) = (TimesheetStatus.Draft, null, null, null, null);
        Version++;
    }

    public void EnsureDeletable()
    {
        if (Status != TimesheetStatus.Draft) throw new DomainException("Only a draft timesheet is deleted; a submitted, approved or rejected one is kept.");
    }

    /// <summary>The date the Finance entry is dated: the day the sheet was approved.</summary>
    public DateOnly LedgerDate => DateOnly.FromDateTime((DecidedAt ?? CreatedAt).UtcDateTime);

    /// <summary>Marks the cost entry as sent to Finance and returns its attempt number (the document's version). An approved sheet only; not while waiting or booked.</summary>
    public int SendToLedger()
    {
        if (Status != TimesheetStatus.Approved) throw new DomainException("Only an approved timesheet is booked in Finance.");
        if (LedgerStatus == LedgerStatus.Posted) throw new DomainException("The timesheet is already booked in Finance.");
        if (LedgerStatus == LedgerStatus.Pending) throw new DomainException("The timesheet was sent to Finance and is waiting for its answer.");
        LedgerAttempt++;
        (LedgerStatus, LedgerEntry, LedgerCode, LedgerReason) = (LedgerStatus.Pending, null, null, null);
        Version++;
        return LedgerAttempt;
    }

    /// <summary>Finance wrote the entry. Ignored (false) if it answers an older attempt.</summary>
    public bool LedgerBooked(int attempt, string entryNumber)
    {
        if (attempt != LedgerAttempt || LedgerStatus != LedgerStatus.Pending) return false;
        (LedgerStatus, LedgerEntry, LedgerCode, LedgerReason) = (LedgerStatus.Posted, Limit(entryNumber, 50), null, null);
        Version++;
        return true;
    }

    /// <summary>Finance refused. Ignored (false) if it answers an older attempt.</summary>
    public bool LedgerRefused(int attempt, string code, string reason)
    {
        if (attempt != LedgerAttempt || LedgerStatus != LedgerStatus.Pending) return false;
        (LedgerStatus, LedgerEntry, LedgerCode, LedgerReason) = (LedgerStatus.Rejected, null, Limit(code, 50), Limit(reason, 500));
        Version++;
        return true;
    }

    private static string Limit(string? text, int max) => (text ?? "").Length <= max ? text ?? "" : text![..max];
}

public sealed class TimesheetByIdSpec : SingleResultSpecification<Timesheet>
{
    public TimesheetByIdSpec(string company, int id, bool withLines = true)
    {
        Query.Where(t => t.CompanyCode == company && t.Id == id);
        if (withLines) Query.Include(t => t.Lines);
    }
}

public sealed class TimesheetOfWeekSpec : SingleResultSpecification<Timesheet>
{
    public TimesheetOfWeekSpec(string company, string employee, DateOnly weekStart) =>
        Query.Where(t => t.CompanyCode == company && t.EmployeeNumber == employee && t.WeekStart == weekStart).Include(t => t.Lines);
}

/// <summary>A sheet by the document id Finance answers with (company:employee:week start); lines are not needed.</summary>
public sealed class TimesheetByKeySpec : SingleResultSpecification<Timesheet>
{
    public TimesheetByKeySpec(string company, string employee, DateOnly weekStart) =>
        Query.Where(t => t.CompanyCode == company && t.EmployeeNumber == employee && t.WeekStart == weekStart);
}

public sealed class TimesheetsSpec : Specification<Timesheet>
{
    public TimesheetsSpec(string company, string? employee, TimesheetStatus? status, DateOnly? from, DateOnly? to)
    {
        Query.Where(t => t.CompanyCode == company);
        if (!string.IsNullOrWhiteSpace(employee)) { var e = Rules.PartyCode(employee); Query.Where(t => t.EmployeeNumber == e); }
        if (status is { } s) Query.Where(t => t.Status == s);
        if (from is { } f) Query.Where(t => t.WeekStart >= f);
        if (to is { } u) Query.Where(t => t.WeekStart <= u);
        Query.Include(t => t.Lines).OrderByDescending(t => t.WeekStart).ThenBy(t => t.EmployeeNumber).AsNoTracking();
    }
}

/// <summary>Whether the company has any timesheet at all (the week's first day is then no longer changed).</summary>
public sealed class AnyTimesheetSpec : Specification<Timesheet>
{
    public AnyTimesheetSpec(string company) => Query.Where(t => t.CompanyCode == company).Take(1).AsNoTracking();
}

/// <summary>The company's approved sheets that have a line on this project, with their lines (all of them: the caller picks the project's), for the project's figures.</summary>
public sealed class ApprovedTimesheetsOfProjectSpec : Specification<Timesheet>
{
    public ApprovedTimesheetsOfProjectSpec(string company, string project) =>
        Query.Where(t => t.CompanyCode == company && t.Status == TimesheetStatus.Approved && t.Lines.Any(l => l.ProjectCode == project)).Include(t => t.Lines).AsNoTracking();
}
