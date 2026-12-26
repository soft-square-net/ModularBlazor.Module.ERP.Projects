namespace ModularBlazor.Module.ERP.Projects.Core.PartyAggregate;

/// <summary>
/// This module's copy of a MasterData party, kept from <c>erp-masterdata.party-changed.v1</c>: what a project needs to name its customer (code, names, whether it is a customer, whether it is
/// active). Parties belong to the tenant, not to a company. MasterData owns them; an older version than the copy's is ignored.
/// </summary>
public sealed class PartyCopy : AggregateRoot<int>, ITenantOwned
{
    private PartyCopy() { } // EF Core

    public string TenantId { get; set; } = "";
    public string Code { get; private set; } = "";
    public string NameEn { get; private set; } = "";
    public string NameAr { get; private set; } = "";
    public bool IsCustomer { get; private set; }
    public bool IsActive { get; private set; }

    /// <summary>The version of MasterData's party this copy was made from.</summary>
    public int SourceVersion { get; private set; }

    /// <summary>Only an active customer can be named on a project.</summary>
    public bool CanBeBilled => IsCustomer && IsActive;

    public static PartyCopy Create(string code, string nameEn, string nameAr, bool isCustomer, bool isActive, int version)
    {
        var copy = new PartyCopy { Code = Rules.PartyCode(code), SourceVersion = -1 };
        copy.Apply(nameEn, nameAr, isCustomer, isActive, version);
        return copy;
    }

    /// <returns>False when the version is not newer than the copy's.</returns>
    public bool Apply(string nameEn, string nameAr, bool isCustomer, bool isActive, int version)
    {
        if (version <= SourceVersion) return false;
        (NameEn, NameAr, IsCustomer, IsActive, SourceVersion) = (nameEn ?? "", nameAr ?? "", isCustomer, isActive, version);
        return true;
    }
}

public sealed class PartyCopyByCodeSpec : SingleResultSpecification<PartyCopy>
{
    public PartyCopyByCodeSpec(string code) => Query.Where(p => p.Code == code);
}

/// <summary>The customers to pick from, by code; <paramref name="activeOnly"/> keeps the active ones.</summary>
public sealed class CustomerCopiesSpec : Specification<PartyCopy>
{
    public CustomerCopiesSpec(string? search, bool activeOnly, int take)
    {
        Query.Where(p => p.IsCustomer);
        if (activeOnly) Query.Where(p => p.IsActive);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var text = search.Trim().ToLower();
            Query.Where(p => p.Code.ToLower().Contains(text) || p.NameEn.ToLower().Contains(text) || p.NameAr.ToLower().Contains(text));
        }
        Query.OrderBy(p => p.Code).Take(take).AsNoTracking();
    }
}
