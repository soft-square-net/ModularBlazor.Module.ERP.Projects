namespace ModularBlazor.Module.ERP.Projects.Core.CostAggregate;

/// <summary>Where a project's cost came from. Labour is not here: it is worked out from the approved timesheets.</summary>
public static class CostSource
{
    /// <summary>An expense claim Finance booked (Expenses' <c>erp-expenses.claim-posted.v1</c>).</summary>
    public const string Claim = "expense-claim";

    /// <summary>A supplier bill or debit note Finance posted (<c>erp-finance.purchase-posted.v1</c>).</summary>
    public const string Bill = "purchase-bill";
}

/// <summary>
/// What one booked document cost one project: this module's copy of a line of Expenses' claim-posted event or Finance's purchase-posted event, one row per document and project.
/// The amount is without tax (without the VAT a claim reclaims); a debit note takes back, so its amount is negative. The two modules do not check the project code, so a row may name
/// a project that does not exist here (yet); the totals then show it by its code. An older version of a document than the row's is ignored.
/// </summary>
public sealed class ProjectCost : AggregateRoot<int>, ITenantOwned
{
    private ProjectCost() { } // EF Core

    public string TenantId { get; set; } = "";
    public string CompanyCode { get; private set; } = "";
    public string ProjectCode { get; private set; } = "";

    /// <summary>A <see cref="CostSource"/>.</summary>
    public string Source { get; private set; } = "";

    /// <summary>The document's number in its own module: the claim's number, the bill's or debit note's number.</summary>
    public string DocumentNumber { get; private set; } = "";

    public DateOnly Date { get; private set; }
    public decimal Amount { get; private set; }

    /// <summary>The version of the document's event this row was made from (a claim's send number; 1 for a bill, which never changes once posted).</summary>
    public int SourceVersion { get; private set; }

    public static ProjectCost Create(string company, string projectCode, string source, string documentNumber, DateOnly date, decimal amount, int version)
    {
        var cost = new ProjectCost
        {
            CompanyCode = Rules.PartyCode(company), ProjectCode = Rules.PartyCode(projectCode), Source = source, DocumentNumber = (documentNumber ?? "").Trim(), SourceVersion = -1
        };
        cost.Apply(date, amount, version);
        return cost;
    }

    /// <returns>False when the version is not newer than the row's.</returns>
    public bool Apply(DateOnly date, decimal amount, int version)
    {
        if (version <= SourceVersion) return false;
        (Date, Amount, SourceVersion) = (date, decimal.Round(amount, 2, MidpointRounding.AwayFromZero), version);
        return true;
    }
}

public sealed class ProjectCostsOfDocumentSpec : Specification<ProjectCost>
{
    public ProjectCostsOfDocumentSpec(string company, string source, string documentNumber) =>
        Query.Where(c => c.CompanyCode == company && c.Source == source && c.DocumentNumber == documentNumber);
}

public sealed class ProjectCostsSpec : Specification<ProjectCost>
{
    public ProjectCostsSpec(string company, string? project, DateOnly from, DateOnly to)
    {
        Query.Where(c => c.CompanyCode == company && c.Date >= from && c.Date <= to);
        if (!string.IsNullOrWhiteSpace(project)) { var code = Rules.PartyCode(project); Query.Where(c => c.ProjectCode == code); }
        Query.OrderBy(c => c.Date).ThenBy(c => c.DocumentNumber).ThenBy(c => c.ProjectCode).AsNoTracking();
    }
}
