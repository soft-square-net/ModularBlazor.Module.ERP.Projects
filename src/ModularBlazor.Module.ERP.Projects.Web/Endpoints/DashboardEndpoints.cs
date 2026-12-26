using ModularBlazor.Module.ERP.Projects.UseCases.Dashboard;

namespace ModularBlazor.Module.ERP.Projects.Web.Endpoints;

/// <summary>The owner dashboard of a company.</summary>
public static class DashboardEndpoints
{
    public static void Map(IEndpointRouteBuilder group)
    {
        group.MapGet("/{company}", GetAsync).RequirePermission(ProjectsPermissions.Read).WithName("Projects_GetDashboard");
    }

    private static async Task<Results<Ok<DashboardDto>, ProblemHttpResult>> GetAsync(string company, ISender sender, CancellationToken ct) =>
        (await sender.Send(new GetDashboardQuery(company), ct)).ToOkResult();
}
