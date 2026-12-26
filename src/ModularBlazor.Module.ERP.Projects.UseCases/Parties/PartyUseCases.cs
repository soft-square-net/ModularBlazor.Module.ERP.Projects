using soft.square.net.WebApi.Contracts.Messaging;
using ModularBlazor.Module.ERP.Projects.Core;
using ModularBlazor.Module.ERP.Projects.Core.PartyAggregate;

namespace ModularBlazor.Module.ERP.Projects.UseCases.Parties;

/// <summary>What this module reads of <c>erp-masterdata.party-changed.v1</c> (the event carries more).</summary>
public sealed record PartyChanged(string Code, string NameEn, string NameAr, bool IsCustomer, bool IsActive, int Version);

/// <summary>Keeps the party copy. The platform saves with the inbox row, so the handler never saves; an older version than the copy's is ignored.</summary>
public sealed class PartyChangedHandler(IRepository<PartyCopy> copies) : IIntegrationEventHandler
{
    public async Task HandleAsync(IntegrationEnvelope envelope, CancellationToken ct)
    {
        var e = envelope.DataAs<PartyChanged>();
        var code = Rules.PartyCode(e.Code);
        if (code.Length == 0) return;
        if (await copies.FirstOrDefaultAsync(new PartyCopyByCodeSpec(code), ct) is { } copy)
            copy.Apply(e.NameEn, e.NameAr, e.IsCustomer, e.IsActive, e.Version);
        else
            await copies.AddAsync(PartyCopy.Create(code, e.NameEn, e.NameAr, e.IsCustomer, e.IsActive, e.Version), ct);
    }
}

public sealed record CustomerDto(string Code, string NameEn, string NameAr, bool IsActive)
{
    public static CustomerDto From(PartyCopy p) => new(p.Code, p.NameEn, p.NameAr, p.IsActive);
}

/// <summary>The customers from the copy, to pick from. <paramref name="ActiveOnly"/> keeps the ones a project may name.</summary>
public sealed record ListCustomersQuery(string? Search, bool ActiveOnly) : IQuery<Result<IReadOnlyList<CustomerDto>>>;

public sealed class ListCustomersHandler(IReadRepository<PartyCopy> parties) : IQueryHandler<ListCustomersQuery, Result<IReadOnlyList<CustomerDto>>>
{
    internal const int Limit = 500;

    public async ValueTask<Result<IReadOnlyList<CustomerDto>>> Handle(ListCustomersQuery query, CancellationToken ct) =>
        Result<IReadOnlyList<CustomerDto>>.Success([.. (await parties.ListAsync(new CustomerCopiesSpec(query.Search, query.ActiveOnly, Limit), ct)).Select(CustomerDto.From)]);
}
