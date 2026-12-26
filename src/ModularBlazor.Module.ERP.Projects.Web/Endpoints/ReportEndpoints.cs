using ModularBlazor.Module.ERP.Projects.UseCases.Reports;

namespace ModularBlazor.Module.ERP.Projects.Web.Endpoints;

/// <summary>Project margin, tasks over budget and approved hours by person and week, each also as Excel (English or Arabic).</summary>
public static class ReportEndpoints
{
    public static void Map(IEndpointRouteBuilder group)
    {
        group.MapGet("/{company}/margin", MarginAsync).RequirePermission(ProjectsPermissions.ReportsRead).WithName("Projects_GetMargin");
        group.MapGet("/{company}/margin/export", ExportMarginAsync).RequirePermission(ProjectsPermissions.ReportsExport).WithName("Projects_ExportMargin");
        group.MapGet("/{company}/overruns", OverrunsAsync).RequirePermission(ProjectsPermissions.ReportsRead).WithName("Projects_GetOverruns");
        group.MapGet("/{company}/overruns/export", ExportOverrunsAsync).RequirePermission(ProjectsPermissions.ReportsExport).WithName("Projects_ExportOverruns");
        group.MapGet("/{company}/people", PeopleAsync).RequirePermission(ProjectsPermissions.ReportsPeople).WithName("Projects_GetPeopleHours");
        group.MapGet("/{company}/people/export", ExportPeopleAsync).RequirePermission(ProjectsPermissions.ReportsPeople).WithName("Projects_ExportPeopleHours");
    }

    private static async Task<Results<Ok<ProjectMarginDto>, ProblemHttpResult>> MarginAsync(string company, ISender sender, CancellationToken ct, DateOnly? from = null, DateOnly? to = null) =>
        (await sender.Send(new GetProjectMarginQuery(company, from, to), ct)).ToOkResult();

    private static async Task<Results<Ok<ExportDto>, ProblemHttpResult>> ExportMarginAsync(string company, ISender sender, CancellationToken ct, DateOnly? from = null, DateOnly? to = null, bool arabic = false) =>
        (await sender.Send(new ExportMarginQuery(company, from, to, arabic), ct)).ToOkResult();

    private static async Task<Results<Ok<OverrunsDto>, ProblemHttpResult>> OverrunsAsync(string company, ISender sender, CancellationToken ct) =>
        (await sender.Send(new GetOverrunsQuery(company), ct)).ToOkResult();

    private static async Task<Results<Ok<ExportDto>, ProblemHttpResult>> ExportOverrunsAsync(string company, ISender sender, CancellationToken ct, bool arabic = false) =>
        (await sender.Send(new ExportOverrunsQuery(company, arabic), ct)).ToOkResult();

    private static async Task<Results<Ok<PeopleHoursDto>, ProblemHttpResult>> PeopleAsync(string company, ISender sender, CancellationToken ct, DateOnly? from = null, DateOnly? to = null, string? project = null) =>
        (await sender.Send(new GetPeopleHoursQuery(company, from, to, project), ct)).ToOkResult();

    private static async Task<Results<Ok<ExportDto>, ProblemHttpResult>> ExportPeopleAsync(string company, ISender sender, CancellationToken ct, DateOnly? from = null, DateOnly? to = null, string? project = null, bool arabic = false) =>
        (await sender.Send(new ExportPeopleQuery(company, from, to, project, arabic), ct)).ToOkResult();
}
