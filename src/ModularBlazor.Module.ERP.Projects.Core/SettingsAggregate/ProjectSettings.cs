namespace ModularBlazor.Module.ERP.Projects.Core.SettingsAggregate;

/// <summary>
/// A company's timesheet settings: the day a week starts on (Saturday unless the company says otherwise) and the most hours one person may book on one day (12 unless said
/// otherwise; 24 at most). A company that has never saved them has the defaults, so there is no row until the first change.
/// </summary>
public sealed class ProjectSettings : AggregateRoot<int>, ITenantOwned
{
    public const DayOfWeek DefaultWeekStart = DayOfWeek.Saturday;
    public const decimal DefaultDailyCap = 12m;
    public const decimal MaxDailyCap = 24m;

    private ProjectSettings() { } // EF Core

    public string TenantId { get; set; } = "";
    public string CompanyCode { get; private set; } = "";
    public DayOfWeek WeekStartsOn { get; private set; }
    public decimal DailyCapHours { get; private set; }
    public int Version { get; private set; }

    /// <summary>The Finance revenue account the invoice lines of a billing run are booked to (Finance checks it); null until the company sets it, and billing waits for it.</summary>
    public string? BillingRevenueAccount { get; private set; }

    /// <summary>The tax code (MasterData's) on the invoice lines of a billing run; null for lines without tax.</summary>
    public string? BillingTaxCode { get; private set; }

    public static ProjectSettings Create(string companyCode, DayOfWeek weekStartsOn, decimal dailyCapHours, string? billingRevenueAccount = null, string? billingTaxCode = null)
    {
        var settings = new ProjectSettings { CompanyCode = Rules.PartyCode(companyCode) };
        settings.Apply(weekStartsOn, dailyCapHours);
        settings.ApplyBilling(billingRevenueAccount, billingTaxCode);
        return settings;
    }

    public void Change(DayOfWeek weekStartsOn, decimal dailyCapHours, string? billingRevenueAccount = null, string? billingTaxCode = null)
    {
        Apply(weekStartsOn, dailyCapHours);
        ApplyBilling(billingRevenueAccount, billingTaxCode);
        Version++;
    }

    private void ApplyBilling(string? revenueAccount, string? taxCode)
    {
        var account = string.IsNullOrWhiteSpace(revenueAccount) ? null : Rules.Code(revenueAccount, 20);
        var tax = string.IsNullOrWhiteSpace(taxCode) ? null : Rules.Code(taxCode, 20);
        (BillingRevenueAccount, BillingTaxCode) = (account, tax);
    }

    private void Apply(DayOfWeek weekStartsOn, decimal dailyCapHours)
    {
        if (!Enum.IsDefined(weekStartsOn)) throw new DomainException("The week starts on a day of the week.");
        if (dailyCapHours <= 0 || dailyCapHours > MaxDailyCap) throw new DomainException($"The daily cap is more than 0 and at most {MaxDailyCap:0} hours.");
        if (dailyCapHours % 0.25m != 0) throw new DomainException("The daily cap is in quarter hours.");
        (WeekStartsOn, DailyCapHours) = (weekStartsOn, dailyCapHours);
    }
}

/// <summary>The settings a company holds, or the defaults when it has saved none. What the timesheet rules read.</summary>
public sealed record TimesheetSettings(DayOfWeek WeekStartsOn, decimal DailyCapHours)
{
    public static TimesheetSettings Default { get; } = new(ProjectSettings.DefaultWeekStart, ProjectSettings.DefaultDailyCap);

    public static TimesheetSettings Of(ProjectSettings? saved) => saved is null ? Default : new(saved.WeekStartsOn, saved.DailyCapHours);

    /// <summary>The first day of the week a date falls in.</summary>
    public DateOnly WeekStartOf(DateOnly date) => date.AddDays(-(((int)date.DayOfWeek - (int)WeekStartsOn + 7) % 7));
}

public sealed class ProjectSettingsByCompanySpec : SingleResultSpecification<ProjectSettings>
{
    public ProjectSettingsByCompanySpec(string company) => Query.Where(s => s.CompanyCode == company);
}
