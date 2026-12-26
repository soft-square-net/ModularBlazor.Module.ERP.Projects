using soft.square.net.WebApi.Contracts.Messaging;
using ModularBlazor.Module.ERP.Projects.Core;
using ModularBlazor.Module.ERP.Projects.Core.EmployeeAggregate;
using ModularBlazor.Module.ERP.Projects.UseCases.Companies;

namespace ModularBlazor.Module.ERP.Projects.UseCases.Employees;

/// <summary>What this module reads of <c>erp-hr.employee-changed.v1</c>: no pay, only who and where.</summary>
public sealed record EmployeeChanged(string CompanyCode, string Number, string NameEn, string NameAr, string Status, DateOnly HireDate, DateOnly? LeftOn, int Version,
    Guid? DepartmentUnitId = null, string? DepartmentPath = null);

/// <summary>Keeps the employee copy. The platform saves with the inbox row, so the handler never saves; an older version than the copy's is ignored.</summary>
public sealed class EmployeeChangedHandler(IRepository<EmployeeCopy> copies) : IIntegrationEventHandler
{
    public async Task HandleAsync(IntegrationEnvelope envelope, CancellationToken ct)
    {
        var e = envelope.DataAs<EmployeeChanged>();
        var company = Rules.PartyCode(e.CompanyCode);
        var number = Rules.PartyCode(e.Number);
        if (company.Length == 0 || number.Length == 0) return;
        if (await copies.FirstOrDefaultAsync(new EmployeeCopyByNumberSpec(company, number), ct) is { } copy)
            copy.Apply(e.NameEn, e.NameAr, e.Status, e.LeftOn, e.Version, e.DepartmentPath);
        else
            await copies.AddAsync(EmployeeCopy.Create(company, number, e.NameEn, e.NameAr, e.Status, e.LeftOn, e.Version, e.DepartmentPath), ct);
    }
}

public sealed record EmployeeDto(string Number, string NameEn, string NameAr, string Status, string? DepartmentPath, bool CanWork)
{
    public static EmployeeDto From(EmployeeCopy e) => new(e.Number, e.NameEn, e.NameAr, e.Status, e.DepartmentPath, e.CanWork);
}

/// <summary>The company's employees from the copy, to pick a manager from. The caller needs <c>erp-projects.read</c>.</summary>
public sealed record ListEmployeesQuery(string Company, string? Search, bool WorkingOnly) : IQuery<Result<IReadOnlyList<EmployeeDto>>>;

public sealed class ListEmployeesHandler(CompanyDirectory companies, IReadRepository<EmployeeCopy> employees) : IQueryHandler<ListEmployeesQuery, Result<IReadOnlyList<EmployeeDto>>>
{
    internal const int Limit = 500;

    public async ValueTask<Result<IReadOnlyList<EmployeeDto>>> Handle(ListEmployeesQuery query, CancellationToken ct)
    {
        var company = await companies.FindAsync(query.Company, ct);
        if (!company.IsSuccess) return company.As<Core.CompanyAggregate.CompanyCopy, IReadOnlyList<EmployeeDto>>();
        return Result<IReadOnlyList<EmployeeDto>>.Success(
            [.. (await employees.ListAsync(new EmployeeCopiesSpec(company.Value.Code, query.Search, query.WorkingOnly, Limit), ct)).Select(EmployeeDto.From)]);
    }
}
