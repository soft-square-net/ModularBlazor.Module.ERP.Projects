using ModularBlazor.Module.ERP.Projects.Core.EmployeeAggregate;
using ModularBlazor.Module.ERP.Projects.Core.ProjectAggregate;

namespace ModularBlazor.Module.ERP.Projects.Core.RateAggregate;

/// <summary>
/// What one person costs and is billed per hour, from a date on. A row with a project code is that person's rate on that project; one without is the person's rate for every project that
/// has none of its own. A new rate is a new row with a later date; the one before it stays as it was. **Typed here; never read from Payroll.** The role is only the words an invoice line
/// uses for the person (never the cost rate).
/// </summary>
public sealed class Rate : AggregateRoot<int>, ITenantOwned
{
    private Rate() { } // EF Core

    public string TenantId { get; set; } = "";
    public string CompanyCode { get; private set; } = "";
    public string EmployeeNumber { get; private set; } = "";

    /// <summary>The project's code, or empty for the person's rate on any project that has none of its own.</summary>
    public string ProjectCode { get; private set; } = "";

    public DateOnly EffectiveFrom { get; private set; }
    public decimal CostRate { get; private set; }
    public decimal BillingRate { get; private set; }
    public string? Role { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }
    public string? CreatedBy { get; private set; }
    public int Version { get; private set; }

    /// <param name="project">The project the rate is for; null for the person's default rate.</param>
    public static Rate Create(EmployeeCopy employee, Project? project, DateOnly effectiveFrom, decimal costRate, decimal billingRate, string? role, string? user, DateTimeOffset at)
    {
        if (project is not null && project.CompanyCode != employee.CompanyCode) throw new DomainException("The project and the person belong to different companies.");
        var rate = new Rate
        {
            CompanyCode = employee.CompanyCode, EmployeeNumber = employee.Number, ProjectCode = project?.Code ?? "", EffectiveFrom = effectiveFrom, CreatedAt = at, CreatedBy = Rules.Text(user, 100, "user")
        };
        rate.Set(costRate, billingRate, role);
        return rate;
    }

    private void Set(decimal costRate, decimal billingRate, string? role) =>
        (CostRate, BillingRate, Role) = (Rules.Rate(costRate, "cost rate"), Rules.Rate(billingRate, "billing rate"), Rules.Text(role, Rules.RoleMaxLength, "role"));

    /// <summary>
    /// Changes the amounts and the role of a row that has not taken effect before <paramref name="today"/>; an earlier one is history, and a new rate is a new row.
    /// </summary>
    public void Change(decimal costRate, decimal billingRate, string? role, DateOnly today)
    {
        EnsureEditable(today);
        Set(costRate, billingRate, role);
        Version++;
    }

    public void EnsureEditable(DateOnly today)
    {
        if (EffectiveFrom < today) throw new DomainException("A rate that took effect before today is history; add a new rate with a later date instead.");
    }

    /// <summary>
    /// The rate that holds for a person on a project on a date: the person's row for that project with the latest date on or before it, else the person's default row likewise; null
    /// when there is none (the hours can then not be costed).
    /// </summary>
    public static Rate? Of(IEnumerable<Rate> rates, string employeeNumber, string projectCode, DateOnly date)
    {
        var mine = rates.Where(r => r.EmployeeNumber == employeeNumber && r.EffectiveFrom <= date).ToList();
        return mine.Where(r => r.ProjectCode == projectCode && projectCode.Length > 0).MaxBy(r => r.EffectiveFrom)
            ?? mine.Where(r => r.ProjectCode.Length == 0).MaxBy(r => r.EffectiveFrom);
    }
}

public sealed class RateByIdSpec : SingleResultSpecification<Rate>
{
    public RateByIdSpec(string company, int id) => Query.Where(r => r.CompanyCode == company && r.Id == id);
}

/// <summary>The row for a person, a project (empty for the default) and a date; for refusing a second one.</summary>
public sealed class RateOnDateSpec : SingleResultSpecification<Rate>
{
    public RateOnDateSpec(string company, string employee, string project, DateOnly date) =>
        Query.Where(r => r.CompanyCode == company && r.EmployeeNumber == employee && r.ProjectCode == project && r.EffectiveFrom == date).AsNoTracking();
}

public sealed class RatesSpec : Specification<Rate>
{
    public RatesSpec(string company, string? employee, string? project)
    {
        Query.Where(r => r.CompanyCode == company);
        if (!string.IsNullOrWhiteSpace(employee)) { var e = Rules.PartyCode(employee); Query.Where(r => r.EmployeeNumber == e); }
        if (project is not null) { var p = project.Trim().ToUpperInvariant(); Query.Where(r => r.ProjectCode == p); }
        Query.OrderBy(r => r.EmployeeNumber).ThenBy(r => r.ProjectCode).ThenByDescending(r => r.EffectiveFrom).AsNoTracking();
    }
}

/// <summary>Every row of one person, to pick the one that holds on a date.</summary>
public sealed class RatesOfEmployeeSpec : Specification<Rate>
{
    public RatesOfEmployeeSpec(string company, string employee) =>
        Query.Where(r => r.CompanyCode == company && r.EmployeeNumber == employee).AsNoTracking();
}
