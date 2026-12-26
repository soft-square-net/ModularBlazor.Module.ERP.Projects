using System.Globalization;
using ModularBlazor.Module.ERP.Projects.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Projects.Core.ProjectAggregate;
using ModularBlazor.Module.ERP.Projects.Core.TimesheetAggregate;
using ModularBlazor.Module.ERP.Projects.UseCases.Companies;
using ModularBlazor.Module.ERP.Projects.UseCases.Reports;

namespace ModularBlazor.Module.ERP.Projects.UseCases.Dashboard;

/// <summary>One figure on the dashboard (counts and hours only: no cost, no rate; the margin is on the report).</summary>
public sealed record DashboardTileDto(string Code, string TitleEn, string TitleAr, string Value, string? DrillTo);

/// <summary>The owner dashboard of a company, in the company's currency: the active projects, the hours approved this month and the tasks over budget.</summary>
public sealed record DashboardDto(string CompanyCode, string NameEn, string NameAr, string BaseCurrency, DateTimeOffset GeneratedAt, IReadOnlyList<DashboardTileDto> Tiles);

public sealed record GetDashboardQuery(string Company) : IQuery<Result<DashboardDto>>;

public sealed class GetDashboardHandler(CompanyDirectory companies, IReadRepository<Project> projects, IReadRepository<Timesheet> sheets, TimeProvider clock) : IQueryHandler<GetDashboardQuery, Result<DashboardDto>>
{
    public async ValueTask<Result<DashboardDto>> Handle(GetDashboardQuery query, CancellationToken ct)
    {
        // The company check is the one every module's reads make: the copy, else MasterData as the caller (it decides who may see a company).
        var company = await companies.FindAsync(query.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, DashboardDto>();
        var c = company.Value;

        var now = clock.GetUtcNow();
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var monthStart = new DateOnly(today.Year, today.Month, 1);
        var all = await projects.ListAsync(new ProjectsSpec(c.Code, null, null), ct);
        var approved = await sheets.ListAsync(new TimesheetsSpec(c.Code, null, TimesheetStatus.Approved, null, null), ct);
        var hours = approved.SelectMany(s => s.Lines).Where(l => l.Date >= monthStart && l.Date <= today).Sum(l => l.Hours);
        var booked = new Dictionary<(string Project, int Task), decimal>();
        foreach (var line in approved.SelectMany(s => s.Lines))
        {
            booked.TryGetValue((line.ProjectCode, line.TaskNumber), out var h);
            booked[(line.ProjectCode, line.TaskNumber)] = h + line.Hours;
        }
        string N(decimal v) => v.ToString("0.##", CultureInfo.InvariantCulture);
        return new DashboardDto(c.Code, c.NameEn, c.NameAr, c.BaseCurrency, now,
        [
            new("active-projects", "Active projects", "المشاريع النشطة", all.Count(p => p.Status == ProjectStatus.Active).ToString(CultureInfo.InvariantCulture), "erp-projects/projects"),
            new("hours-month", "Hours this month", "ساعات هذا الشهر", N(hours), "erp-projects/reports"),
            new("overruns", "Over budget", "فوق الميزانية", GetOverrunsHandler.Of(all, booked).Count.ToString(CultureInfo.InvariantCulture), "erp-projects/reports")
        ]);

    }
}
