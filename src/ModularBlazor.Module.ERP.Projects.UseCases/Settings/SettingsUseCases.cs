using ModularBlazor.Module.ERP.Projects.Core;
using ModularBlazor.Module.ERP.Projects.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Projects.Core.SettingsAggregate;
using ModularBlazor.Module.ERP.Projects.Core.TimesheetAggregate;
using ModularBlazor.Module.ERP.Projects.UseCases.Companies;

namespace ModularBlazor.Module.ERP.Projects.UseCases.Settings;

/// <param name="WeekStartsOn">sunday, monday, ... saturday.</param>
/// <param name="IsDefault">True when the company has saved none and these are the defaults.</param>
/// <param name="BillingRevenueAccount">The Finance revenue account billing runs book their invoice lines to; null until set (billing waits for it).</param>
/// <param name="BillingTaxCode">The tax code on those invoice lines; null for none.</param>
public sealed record SettingsDto(string CompanyCode, string WeekStartsOn, decimal DailyCapHours, bool IsDefault, int Version, string? BillingRevenueAccount, string? BillingTaxCode);

public sealed record SettingsInput(string? WeekStartsOn, decimal DailyCapHours, int Version, string? BillingRevenueAccount, string? BillingTaxCode);

internal static class SettingsWords
{
    public static string Name(DayOfWeek day) => day.ToString().ToLowerInvariant();

    public static DayOfWeek Day(string? word) => Enum.TryParse<DayOfWeek>((word ?? "").Trim(), true, out var day) && Enum.IsDefined(day)
        ? day
        : throw new DomainException("The week starts on sunday, monday, tuesday, wednesday, thursday, friday or saturday.");
}

public sealed record GetSettingsQuery(string Company) : IQuery<Result<SettingsDto>>;

public sealed class GetSettingsHandler(IReadRepository<ProjectSettings> settings, CompanyDirectory companies) : IQueryHandler<GetSettingsQuery, Result<SettingsDto>>
{
    public async ValueTask<Result<SettingsDto>> Handle(GetSettingsQuery query, CancellationToken ct)
    {
        var company = await companies.FindAsync(query.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, SettingsDto>();
        return await settings.FirstOrDefaultAsync(new ProjectSettingsByCompanySpec(company.Value.Code), ct) is { } saved
            ? new SettingsDto(saved.CompanyCode, SettingsWords.Name(saved.WeekStartsOn), saved.DailyCapHours, false, saved.Version, saved.BillingRevenueAccount, saved.BillingTaxCode)
            : new SettingsDto(company.Value.Code, SettingsWords.Name(TimesheetSettings.Default.WeekStartsOn), TimesheetSettings.Default.DailyCapHours, true, 0, null, null);
    }
}

public sealed record UpdateSettingsCommand(string Company, SettingsInput Input) : ICommand<Result<SettingsDto>>;

/// <summary>Saves a company's settings. The day the week starts on is not changed once the company has a timesheet (the weeks already written would no longer line up).</summary>
public sealed class UpdateSettingsHandler(IRepository<ProjectSettings> settings, IReadRepository<Timesheet> sheets, CompanyDirectory companies) : ICommandHandler<UpdateSettingsCommand, Result<SettingsDto>>
{
    public async ValueTask<Result<SettingsDto>> Handle(UpdateSettingsCommand command, CancellationToken ct)
    {
        var company = await companies.FindAsync(command.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, SettingsDto>();
        var day = SettingsWords.Day(command.Input.WeekStartsOn);
        var saved = await settings.FirstOrDefaultAsync(new ProjectSettingsByCompanySpec(company.Value.Code), ct);
        var current = TimesheetSettings.Of(saved);
        if (day != current.WeekStartsOn && await sheets.FirstOrDefaultAsync(new AnyTimesheetSpec(company.Value.Code), ct) is not null)
            return Result<SettingsDto>.Conflict("The day the week starts on cannot change once the company has timesheets.");
        if (saved is null)
        {
            if (command.Input.Version != 0) return Result<SettingsDto>.Conflict(Stale.Message("The settings"));
            saved = ProjectSettings.Create(company.Value.Code, day, command.Input.DailyCapHours, command.Input.BillingRevenueAccount, command.Input.BillingTaxCode);
            await settings.AddAsync(saved, ct);
        }
        else
        {
            if (saved.Version != command.Input.Version) return Result<SettingsDto>.Conflict(Stale.Message("The settings"));
            saved.Change(day, command.Input.DailyCapHours, command.Input.BillingRevenueAccount, command.Input.BillingTaxCode);
            await settings.UpdateAsync(saved, ct);
        }
        return new SettingsDto(saved.CompanyCode, SettingsWords.Name(saved.WeekStartsOn), saved.DailyCapHours, false, saved.Version, saved.BillingRevenueAccount, saved.BillingTaxCode);
    }
}
