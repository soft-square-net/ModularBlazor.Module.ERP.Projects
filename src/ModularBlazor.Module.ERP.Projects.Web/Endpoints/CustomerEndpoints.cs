using ModularBlazor.Module.ERP.Projects.UseCases.Employees;
using ModularBlazor.Module.ERP.Projects.UseCases.Parties;

namespace ModularBlazor.Module.ERP.Projects.Web.Endpoints;

/// <summary>The customers and employees from this module's copies of MasterData's and HR's, to pick from.</summary>
public static class CustomerEndpoints
{
    public static void Map(IEndpointRouteBuilder group) =>
        group.MapGet("/", ListAsync).RequirePermission(ProjectsPermissions.Read).WithName("Projects_ListCustomers");

    public static void MapEmployees(IEndpointRouteBuilder group) =>
        group.MapGet("/{company}", EmployeesAsync).RequirePermission(ProjectsPermissions.Read).WithName("Projects_ListEmployees");

    private static async Task<Results<Ok<IReadOnlyList<CustomerDto>>, ProblemHttpResult>> ListAsync(ISender sender, CancellationToken ct, string? search = null, bool activeOnly = false) =>
        (await sender.Send(new ListCustomersQuery(search, activeOnly), ct)).ToOkResult();

    private static async Task<Results<Ok<IReadOnlyList<EmployeeDto>>, ProblemHttpResult>> EmployeesAsync(string company, ISender sender, CancellationToken ct, string? search = null, bool workingOnly = false) =>
        (await sender.Send(new ListEmployeesQuery(company, search, workingOnly), ct)).ToOkResult();
}
