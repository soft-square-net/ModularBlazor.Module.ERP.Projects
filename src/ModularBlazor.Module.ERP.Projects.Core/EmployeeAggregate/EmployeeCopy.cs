namespace ModularBlazor.Module.ERP.Projects.Core.EmployeeAggregate;

/// <summary>
/// This module's copy of an employee, kept from <c>erp-hr.employee-changed.v1</c>: only who they are, the company, whether they still work there and their department (a project names a
/// manager, and a timesheet is a person's). **Never a salary**: the cost and billing rates are typed in this module. A change that arrives out of order (an older version) is ignored.
/// </summary>
public sealed class EmployeeCopy : AggregateRoot<int>, ITenantOwned
{
    private EmployeeCopy() { } // EF Core

    public string TenantId { get; set; } = "";
    public string CompanyCode { get; private set; } = "";
    public string Number { get; private set; } = "";
    public string NameEn { get; private set; } = "";
    public string NameAr { get; private set; } = "";

    /// <summary>"active", "on-leave" or "left", as HR says it.</summary>
    public string Status { get; private set; } = "";

    public DateOnly? LeftOn { get; private set; }
    public string? DepartmentPath { get; private set; }

    /// <summary>The version of HR's employee this copy was made from.</summary>
    public int SourceVersion { get; private set; }

    /// <summary>Only an employee who has not left may be named a manager or book hours.</summary>
    public bool CanWork => Status != "left";

    public static EmployeeCopy Create(string companyCode, string number, string nameEn, string nameAr, string status, DateOnly? leftOn, int version, string? departmentPath = null)
    {
        var copy = new EmployeeCopy { CompanyCode = Rules.PartyCode(companyCode), Number = Rules.PartyCode(number), SourceVersion = -1 };
        copy.Apply(nameEn, nameAr, status, leftOn, version, departmentPath);
        return copy;
    }

    /// <returns>False when the version is not newer than the copy's.</returns>
    public bool Apply(string nameEn, string nameAr, string status, DateOnly? leftOn, int version, string? departmentPath = null)
    {
        if (version <= SourceVersion) return false;
        (NameEn, NameAr, Status, LeftOn, DepartmentPath, SourceVersion) = (nameEn ?? "", nameAr ?? "", (status ?? "").Trim().ToLowerInvariant(), leftOn, departmentPath, version);
        return true;
    }
}

public sealed class EmployeeCopyByNumberSpec : SingleResultSpecification<EmployeeCopy>
{
    public EmployeeCopyByNumberSpec(string company, string number) => Query.Where(e => e.CompanyCode == company && e.Number == number);
}

public sealed class EmployeeCopiesSpec : Specification<EmployeeCopy>
{
    public EmployeeCopiesSpec(string company, string? search, bool workingOnly, int take)
    {
        Query.Where(e => e.CompanyCode == company);
        if (workingOnly) Query.Where(e => e.Status != "left");
        if (!string.IsNullOrWhiteSpace(search))
        {
            var text = search.Trim().ToLower();
            Query.Where(e => e.Number.ToLower().Contains(text) || e.NameEn.ToLower().Contains(text) || e.NameAr.ToLower().Contains(text));
        }
        Query.OrderBy(e => e.Number).Take(take).AsNoTracking();
    }
}
