using System.Globalization;
using ModularBlazor.Module.ERP.Projects.Core;
using ModularBlazor.Module.ERP.Projects.Core.BillingAggregate;
using ModularBlazor.Module.ERP.Projects.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Projects.Core.CostAggregate;
using ModularBlazor.Module.ERP.Projects.Core.EmployeeAggregate;
using ModularBlazor.Module.ERP.Projects.Core.ProjectAggregate;
using ModularBlazor.Module.ERP.Projects.Core.TimesheetAggregate;
using ModularBlazor.Module.ERP.Projects.UseCases.Companies;
using ModularBlazor.Module.ERP.Projects.UseCases.Projects;

namespace ModularBlazor.Module.ERP.Projects.UseCases.Reports;

public sealed record ExportDto(string FileName, byte[] Content);

/// <summary>
/// One project over a period. <c>BudgetHours</c> is the project's whole budget (its tasks that are on); the hours are the approved sheets' lines dated in the period; <c>BilledHours</c> are
/// those held by a billing run that is not released. Cost is the hours at their cost rate, the claims and the bills; billed is the invoices of the period less their credit notes.
/// A positive margin is a gain. Margin percent is of what was billed, and null when nothing was.
/// </summary>
public sealed record ProjectMarginRowDto(
    string ProjectCode, string NameEn, string NameAr, string Status, string BillingType, decimal BudgetHours, decimal BookedHours, decimal BillableHours, decimal BilledHours,
    decimal Labour, decimal Expenses, decimal Purchases, decimal Cost, decimal Billed, decimal Margin, decimal? MarginPercent);

public sealed record ProjectMarginDto(
    string CompanyCode, string NameEn, string NameAr, string Currency, DateOnly From, DateOnly To, IReadOnlyList<ProjectMarginRowDto> Rows,
    decimal BookedHours, decimal BilledHours, decimal Cost, decimal Billed, decimal Margin);

/// <summary>A task whose approved hours (all time) are over its budget; <c>TaskNumber</c> is null for a whole project over the budget of its tasks.</summary>
public sealed record OverrunRowDto(string ProjectCode, string ProjectNameEn, string ProjectNameAr, int? TaskNumber, string? TaskNameEn, string? TaskNameAr, decimal BudgetHours, decimal BookedHours, decimal OverHours, decimal OverPercent);

public sealed record OverrunsDto(string CompanyCode, IReadOnlyList<OverrunRowDto> Rows);

/// <summary>One person's approved hours in one week (by the day of each line, within the period), and how many were billable. Hours only: no rate, no pay.</summary>
public sealed record PersonWeekRowDto(string EmployeeNumber, string NameEn, string NameAr, DateOnly WeekStart, decimal Hours, decimal BillableHours);

public sealed record PeopleHoursDto(string CompanyCode, DateOnly From, DateOnly To, string? ProjectCode, IReadOnlyList<PersonWeekRowDto> Rows, decimal Hours, decimal BillableHours);

internal static class ReportKeys
{
    /// <summary>The period of a report: left out, the year so far; from is not after to, and it is at most a year.</summary>
    public static (DateOnly From, DateOnly To, ValidationError? Problem) Period(DateOnly? from, DateOnly? to, TimeProvider clock)
    {
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        var start = from ?? new DateOnly(today.Year, 1, 1);
        var end = to ?? today;
        if (end < start) return (start, end, new ValidationError("to", "The period ends before it starts."));
        if (end.DayNumber - start.DayNumber > 366) return (start, end, new ValidationError("to", "The period is at most a year."));
        return (start, end, null);
    }
}

public static class Reports
{
    public static decimal Percent(decimal part, decimal whole) => decimal.Round(part / whole * 100m, 2, MidpointRounding.AwayFromZero);

    public static IReadOnlyList<Sheet> MarginSheets(ProjectMarginDto r, bool arabic)
    {
        string T(string en, string ar) => arabic ? ar : en;
        string D(DateOnly d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var rows = new List<SheetRow>
        {
            new([$"{T("Project margin", "هامش المشاريع")} - {r.CompanyCode} - {D(r.From)} / {D(r.To)} - {r.Currency}"], true), new([]),
            new([T("Project", "المشروع"), T("Name", "الاسم"), T("Status", "الحالة"), T("Billing", "الفوترة"), T("Budget hours", "ساعات الميزانية"), T("Booked hours", "الساعات المسجلة"), T("Billable hours", "الساعات القابلة للفوترة"),
                T("Billed hours", "الساعات المفوترة"), T("Labour", "العمالة"), T("Expenses", "المصروفات"), T("Purchases", "المشتريات"), T("Cost", "التكلفة"), T("Billed", "المفوتر"), T("Margin", "الهامش"), T("Margin %", "الهامش %")], true)
        };
        rows.AddRange(r.Rows.Select(x => new SheetRow([x.ProjectCode, arabic ? x.NameAr : x.NameEn, x.Status, x.BillingType, x.BudgetHours, x.BookedHours, x.BillableHours, x.BilledHours, x.Labour, x.Expenses, x.Purchases, x.Cost, x.Billed, x.Margin, x.MarginPercent])));
        rows.Add(new([T("Total", "الإجمالي"), null, null, null, null, r.BookedHours, null, r.BilledHours, null, null, null, r.Cost, r.Billed, r.Margin, null], true));
        return [new(T("Margin", "الهامش"), rows)];
    }

    public static IReadOnlyList<Sheet> OverrunSheets(OverrunsDto r, bool arabic)
    {
        string T(string en, string ar) => arabic ? ar : en;
        var rows = new List<SheetRow>
        {
            new([$"{T("Hours over budget", "ساعات فوق الميزانية")} - {r.CompanyCode}"], true), new([]),
            new([T("Project", "المشروع"), T("Name", "الاسم"), T("Task", "المهمة"), T("Task name", "اسم المهمة"), T("Budget hours", "ساعات الميزانية"), T("Booked hours", "الساعات المسجلة"), T("Over", "الزيادة"), T("Over %", "الزيادة %")], true)
        };
        rows.AddRange(r.Rows.Select(x => new SheetRow([x.ProjectCode, arabic ? x.ProjectNameAr : x.ProjectNameEn, x.TaskNumber is { } n ? n.ToString(CultureInfo.InvariantCulture) : T("(project)", "(المشروع)"),
            x.TaskNumber is null ? null : arabic ? x.TaskNameAr : x.TaskNameEn, x.BudgetHours, x.BookedHours, x.OverHours, x.OverPercent])));
        return [new(T("Overruns", "التجاوزات"), rows)];
    }

    public static IReadOnlyList<Sheet> PeopleSheets(PeopleHoursDto r, bool arabic)
    {
        string T(string en, string ar) => arabic ? ar : en;
        string D(DateOnly d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var rows = new List<SheetRow>
        {
            new([$"{T("Hours by person and week", "الساعات حسب الشخص والأسبوع")} - {r.CompanyCode} - {D(r.From)} / {D(r.To)}{(r.ProjectCode is null ? "" : " - " + r.ProjectCode)}"], true), new([]),
            new([T("Employee", "الموظف"), T("Name", "الاسم"), T("Week starting", "أسبوع يبدأ"), T("Hours", "الساعات"), T("Billable hours", "الساعات القابلة للفوترة")], true)
        };
        rows.AddRange(r.Rows.Select(x => new SheetRow([x.EmployeeNumber, arabic ? x.NameAr : x.NameEn, D(x.WeekStart), x.Hours, x.BillableHours])));
        rows.Add(new([T("Total", "الإجمالي"), null, null, r.Hours, r.BillableHours], true));
        return [new(T("People", "الأشخاص"), rows)];
    }
}

/// <summary>The margin of each project over a period. The caller needs <c>erp-projects.reports.read</c>.</summary>
public sealed record GetProjectMarginQuery(string Company, DateOnly? From, DateOnly? To) : IQuery<Result<ProjectMarginDto>>;

public sealed class GetProjectMarginHandler(
    IReadRepository<Project> projects, IReadRepository<Timesheet> sheets, IReadRepository<ProjectCost> costs, IReadRepository<BillingRun> runs, CompanyDirectory companies, TimeProvider clock)
    : IQueryHandler<GetProjectMarginQuery, Result<ProjectMarginDto>>
{
    public async ValueTask<Result<ProjectMarginDto>> Handle(GetProjectMarginQuery query, CancellationToken ct)
    {
        var (from, to, problem) = ReportKeys.Period(query.From, query.To, clock);
        if (problem is not null) return Result<ProjectMarginDto>.Invalid(problem);
        var company = await companies.FindAsync(query.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, ProjectMarginDto>();
        var code = company.Value.Code;

        var billedLines = (await runs.ListAsync(new RunsHoldingMarksSpec(code), ct)).SelectMany(r => r.Items).Where(i => i.Source == BillingSource.Hours).Select(i => i.SourceId).ToHashSet();
        var figures = new Dictionary<string, Figures>(StringComparer.Ordinal);
        Figures Of(string project) => figures.TryGetValue(project, out var f) ? f : figures[project] = new Figures();

        // A week can start before the period, so sheets are found from six days earlier and each line is placed by its own day.
        foreach (var sheet in await sheets.ListAsync(new TimesheetsSpec(code, null, TimesheetStatus.Approved, from.AddDays(-6), to), ct))
            foreach (var line in sheet.Lines.Where(l => l.Date >= from && l.Date <= to))
            {
                var f = Of(line.ProjectCode);
                f.Booked += line.Hours;
                if (line.Billable) f.Billable += line.Hours;
                if (billedLines.Contains(line.Id)) f.BilledHours += line.Hours;
                f.Labour += line.Cost ?? 0;
            }
        foreach (var cost in await costs.ListAsync(new ProjectCostsSpec(code, null, from, to), ct))
        {
            var f = Of(cost.ProjectCode);
            if (cost.Source == CostSource.Claim) f.Expenses += cost.Amount; else f.Purchases += cost.Amount;
        }
        foreach (var run in await runs.ListAsync(new InvoicedRunsSpec(code, null, from, to), ct)) Of(run.ProjectCode).Billed += ProjectSnapshots.Billed(run);

        var names = (await projects.ListAsync(new ProjectsByCodesSpec(code, [.. figures.Keys]), ct)).ToDictionary(p => p.Code);
        var rows = figures.OrderBy(f => f.Key, StringComparer.Ordinal).Select(f =>
        {
            names.TryGetValue(f.Key, out var p);
            var v = f.Value;
            var cost = v.Labour + v.Expenses + v.Purchases;
            var margin = v.Billed - cost;
            return new ProjectMarginRowDto(f.Key, p?.NameEn ?? f.Key, p?.NameAr ?? f.Key, p is null ? "" : ProjectWords.Name(p.Status), p is null ? "" : ProjectWords.Name(p.BillingType), p?.BudgetHours ?? 0,
                v.Booked, v.Billable, v.BilledHours, v.Labour, v.Expenses, v.Purchases, cost, v.Billed, margin, v.Billed == 0 ? null : Reports.Percent(margin, v.Billed));
        }).ToList();
        var (totalCost, totalBilled) = (rows.Sum(r => r.Cost), rows.Sum(r => r.Billed));
        return new ProjectMarginDto(code, company.Value.NameEn, company.Value.NameAr, company.Value.BaseCurrency, from, to, rows, rows.Sum(r => r.BookedHours), rows.Sum(r => r.BilledHours), totalCost, totalBilled, totalBilled - totalCost);
    }

    private sealed class Figures
    {
        public decimal Booked, Billable, BilledHours, Labour, Expenses, Purchases, Billed;
    }
}

/// <summary>Tasks (and whole projects) with more approved hours than their budget, all time, cancelled projects left out. The caller needs <c>erp-projects.reports.read</c>.</summary>
public sealed record GetOverrunsQuery(string Company) : IQuery<Result<OverrunsDto>>;

public sealed class GetOverrunsHandler(IReadRepository<Project> projects, IReadRepository<Timesheet> sheets, CompanyDirectory companies) : IQueryHandler<GetOverrunsQuery, Result<OverrunsDto>>
{
    public async ValueTask<Result<OverrunsDto>> Handle(GetOverrunsQuery query, CancellationToken ct)
    {
        var company = await companies.FindAsync(query.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, OverrunsDto>();
        var code = company.Value.Code;
        var booked = new Dictionary<(string Project, int Task), decimal>();
        foreach (var sheet in await sheets.ListAsync(new TimesheetsSpec(code, null, TimesheetStatus.Approved, null, null), ct))
            foreach (var line in sheet.Lines)
            {
                booked.TryGetValue((line.ProjectCode, line.TaskNumber), out var h);
                booked[(line.ProjectCode, line.TaskNumber)] = h + line.Hours;
            }
        return new OverrunsDto(code, Of(await projects.ListAsync(new ProjectsSpec(code, null, null), ct), booked));
    }

    /// <summary>The overruns of the given projects; shared with the dashboard.</summary>
    internal static IReadOnlyList<OverrunRowDto> Of(IEnumerable<Project> projects, IReadOnlyDictionary<(string Project, int Task), decimal> booked)
    {
        var rows = new List<OverrunRowDto>();
        foreach (var project in projects.Where(p => p.Status != ProjectStatus.Cancelled))
        {
            var projectBooked = booked.Where(b => b.Key.Project == project.Code).Sum(b => b.Value);
            if (project.BudgetHours > 0 && projectBooked > project.BudgetHours)
                rows.Add(new(project.Code, project.NameEn, project.NameAr, null, null, null, project.BudgetHours, projectBooked, projectBooked - project.BudgetHours, Reports.Percent(projectBooked - project.BudgetHours, project.BudgetHours)));
            foreach (var task in project.Tasks.Where(t => t.BudgetHours > 0).OrderBy(t => t.Number))
            {
                booked.TryGetValue((project.Code, task.Number), out var h);
                if (h > task.BudgetHours)
                    rows.Add(new(project.Code, project.NameEn, project.NameAr, task.Number, task.NameEn, task.NameAr, task.BudgetHours, h, h - task.BudgetHours, Reports.Percent(h - task.BudgetHours, task.BudgetHours)));
            }
        }
        return rows;
    }
}

/// <summary>Approved hours per person and week over a period, optionally for one project. The caller needs <c>erp-projects.reports.people</c>.</summary>
public sealed record GetPeopleHoursQuery(string Company, DateOnly? From, DateOnly? To, string? Project) : IQuery<Result<PeopleHoursDto>>;

public sealed class GetPeopleHoursHandler(IReadRepository<Timesheet> sheets, IReadRepository<EmployeeCopy> employees, CompanyDirectory companies, TimeProvider clock)
    : IQueryHandler<GetPeopleHoursQuery, Result<PeopleHoursDto>>
{
    public async ValueTask<Result<PeopleHoursDto>> Handle(GetPeopleHoursQuery query, CancellationToken ct)
    {
        var (from, to, problem) = ReportKeys.Period(query.From, query.To, clock);
        if (problem is not null) return Result<PeopleHoursDto>.Invalid(problem);
        var company = await companies.FindAsync(query.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, PeopleHoursDto>();
        var code = company.Value.Code;
        var only = string.IsNullOrWhiteSpace(query.Project) ? null : Rules.PartyCode(query.Project);

        var cells = new List<(string Employee, DateOnly Week, decimal Hours, decimal Billable)>();
        foreach (var sheet in await sheets.ListAsync(new TimesheetsSpec(code, null, TimesheetStatus.Approved, from.AddDays(-6), to), ct))
        {
            var lines = sheet.Lines.Where(l => l.Date >= from && l.Date <= to && (only is null || l.ProjectCode == only)).ToList();
            if (lines.Count > 0) cells.Add((sheet.EmployeeNumber, sheet.WeekStart, lines.Sum(l => l.Hours), lines.Where(l => l.Billable).Sum(l => l.Hours)));
        }
        var names = (await employees.ListAsync(new EmployeeCopiesSpec(code, null, false, 5000), ct)).ToDictionary(e => e.Number);
        var rows = cells.OrderBy(c => c.Employee, StringComparer.Ordinal).ThenBy(c => c.Week).Select(c =>
        {
            names.TryGetValue(c.Employee, out var e);
            return new PersonWeekRowDto(c.Employee, e?.NameEn ?? c.Employee, e?.NameAr ?? c.Employee, c.Week, c.Hours, c.Billable);
        }).ToList();
        return new PeopleHoursDto(code, from, to, only, rows, rows.Sum(r => r.Hours), rows.Sum(r => r.BillableHours));
    }
}

public sealed record ExportMarginQuery(string Company, DateOnly? From, DateOnly? To, bool Arabic) : IQuery<Result<ExportDto>>;

public sealed class ExportMarginHandler(ISender sender) : IQueryHandler<ExportMarginQuery, Result<ExportDto>>
{
    public async ValueTask<Result<ExportDto>> Handle(ExportMarginQuery query, CancellationToken ct)
    {
        var report = await sender.Send(new GetProjectMarginQuery(query.Company, query.From, query.To), ct);
        if (!report.IsSuccess) return report.As<ProjectMarginDto, ExportDto>();
        var r = report.Value;
        return new ExportDto($"project-margin-{r.CompanyCode}-{r.From:yyyyMMdd}-{r.To:yyyyMMdd}.xlsx", WorkbookWriter.Write(Reports.MarginSheets(r, query.Arabic), query.Arabic));
    }
}

public sealed record ExportOverrunsQuery(string Company, bool Arabic) : IQuery<Result<ExportDto>>;

public sealed class ExportOverrunsHandler(ISender sender) : IQueryHandler<ExportOverrunsQuery, Result<ExportDto>>
{
    public async ValueTask<Result<ExportDto>> Handle(ExportOverrunsQuery query, CancellationToken ct)
    {
        var report = await sender.Send(new GetOverrunsQuery(query.Company), ct);
        if (!report.IsSuccess) return report.As<OverrunsDto, ExportDto>();
        var r = report.Value;
        return new ExportDto($"project-overruns-{r.CompanyCode}.xlsx", WorkbookWriter.Write(Reports.OverrunSheets(r, query.Arabic), query.Arabic));
    }
}

public sealed record ExportPeopleQuery(string Company, DateOnly? From, DateOnly? To, string? Project, bool Arabic) : IQuery<Result<ExportDto>>;

public sealed class ExportPeopleHandler(ISender sender) : IQueryHandler<ExportPeopleQuery, Result<ExportDto>>
{
    public async ValueTask<Result<ExportDto>> Handle(ExportPeopleQuery query, CancellationToken ct)
    {
        var report = await sender.Send(new GetPeopleHoursQuery(query.Company, query.From, query.To, query.Project), ct);
        if (!report.IsSuccess) return report.As<PeopleHoursDto, ExportDto>();
        var r = report.Value;
        return new ExportDto($"project-hours-{r.CompanyCode}-{r.From:yyyyMMdd}-{r.To:yyyyMMdd}.xlsx", WorkbookWriter.Write(Reports.PeopleSheets(r, query.Arabic), query.Arabic));
    }
}
