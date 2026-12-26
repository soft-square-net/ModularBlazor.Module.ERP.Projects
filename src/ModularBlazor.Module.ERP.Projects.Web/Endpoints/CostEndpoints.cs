using ModularBlazor.Module.ERP.Projects.UseCases.Costs;

namespace ModularBlazor.Module.ERP.Projects.Web.Endpoints;

/// <summary>What projects cost: per project and month, and the claims and bills behind it. Needs <c>erp-projects.costs.read</c>, apart from the timesheets, as it shows what hours cost.</summary>
public static class CostEndpoints
{
    public static void Map(IEndpointRouteBuilder group)
    {
        group.MapGet("/{company}/totals", TotalsAsync).RequirePermission(ProjectsPermissions.CostsRead).WithName("Projects_GetCostTotals");
        group.MapGet("/{company}/documents", DocumentsAsync).RequirePermission(ProjectsPermissions.CostsRead).WithName("Projects_ListCostDocuments");
    }

    /// <param name="year">The calendar year.</param>
    /// <param name="project">Only this project; left out, all that have a cost.</param>
    private static async Task<Results<Ok<ProjectCostTotalsDto>, ProblemHttpResult>> TotalsAsync(string company, int year, ISender sender, CancellationToken ct, string? project = null) =>
        (await sender.Send(new GetProjectCostTotalsQuery(company, year, project), ct)).ToOkResult();

    private static async Task<Results<Ok<IReadOnlyList<ProjectCostDocumentDto>>, ProblemHttpResult>> DocumentsAsync(string company, DateOnly from, DateOnly to, ISender sender, CancellationToken ct, string? project = null) =>
        (await sender.Send(new ListProjectCostDocumentsQuery(company, project, from, to), ct)).ToOkResult();
}
