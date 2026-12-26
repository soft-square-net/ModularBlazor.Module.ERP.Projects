using ModularBlazor.Module.ERP.Projects.UseCases.Billing;
using ModularBlazor.Module.ERP.Projects.UseCases.Milestones;

namespace ModularBlazor.Module.ERP.Projects.Web.Endpoints;

/// <summary>Billing runs: made from approved hours, booked costs and done milestones, then sent to Finance as a draft invoice. Needs <c>erp-projects.billing.read</c> or <c>.write</c>.</summary>
public static class BillingEndpoints
{
    public static void Map(IEndpointRouteBuilder group)
    {
        group.MapGet("/{company}/runs", ListAsync).RequirePermission(ProjectsPermissions.BillingRead).WithName("Projects_ListBillingRuns");
        group.MapGet("/{company}/runs/{number:int}", GetAsync).RequirePermission(ProjectsPermissions.BillingRead).WithName("Projects_GetBillingRun");
        group.MapPost("/{company}/runs", CreateAsync).RequirePermission(ProjectsPermissions.BillingWrite).WithName("Projects_CreateBillingRun");
        group.MapPost("/{company}/runs/{number:int}/send", SendAsync).RequirePermission(ProjectsPermissions.BillingWrite).WithName("Projects_SendBillingRun");
        group.MapDelete("/{company}/runs/{number:int}", DiscardAsync).RequirePermission(ProjectsPermissions.BillingWrite).WithName("Projects_DiscardBillingRun");
    }

    public sealed record VersionRequest(int Version);

    /// <param name="project">Only this project's runs.</param>
    /// <param name="status">draft, drafted, invoiced or released.</param>
    private static async Task<Results<Ok<IReadOnlyList<BillingRunSummaryDto>>, ProblemHttpResult>> ListAsync(string company, ISender sender, CancellationToken ct, string? project = null, string? status = null) =>
        (await sender.Send(new ListBillingRunsQuery(company, project, status), ct)).ToOkResult();

    private static async Task<Results<Ok<BillingRunDto>, ProblemHttpResult>> GetAsync(string company, int number, ISender sender, CancellationToken ct) =>
        (await sender.Send(new GetBillingRunQuery(company, number), ct)).ToOkResult();

    private static async Task<Results<Created<BillingRunDto>, ProblemHttpResult>> CreateAsync(string company, BillingRunInput input, ISender sender, CancellationToken ct) =>
        (await sender.Send(new CreateBillingRunCommand(company, input), ct)).ToCreatedResult(r => $"billing/{company}/runs/{r.Number}");

    private static async Task<Results<Ok<BillingRunDto>, ProblemHttpResult>> SendAsync(string company, int number, VersionRequest body, ISender sender, CancellationToken ct) =>
        (await sender.Send(new SendBillingRunCommand(company, number, body.Version), ct)).ToOkResult();

    private static async Task<Results<NoContent, ProblemHttpResult>> DiscardAsync(string company, int number, int version, ISender sender, CancellationToken ct) =>
        (await sender.Send(new DiscardBillingRunCommand(company, number, version), ct)).ToNoContentResult();
}

/// <summary>The milestones of a fixed-price project. Defining them needs the project write permission; marking one done needs <c>erp-projects.milestones.complete</c>.</summary>
public static class MilestoneEndpoints
{
    public static void Map(IEndpointRouteBuilder group)
    {
        group.MapGet("/{company}/{project}", ListAsync).RequirePermission(ProjectsPermissions.ProjectsRead).WithName("Projects_ListMilestones");
        group.MapPost("/{company}/{project}", CreateAsync).RequirePermission(ProjectsPermissions.ProjectsWrite).WithName("Projects_CreateMilestone");
        group.MapPut("/{company}/{project}/{number:int}", UpdateAsync).RequirePermission(ProjectsPermissions.ProjectsWrite).WithName("Projects_UpdateMilestone");
        group.MapDelete("/{company}/{project}/{number:int}", DeleteAsync).RequirePermission(ProjectsPermissions.ProjectsWrite).WithName("Projects_DeleteMilestone");
        group.MapPost("/{company}/{project}/{number:int}/done", DoneAsync).RequirePermission(ProjectsPermissions.MilestonesComplete).WithName("Projects_MarkMilestoneDone");
        group.MapPost("/{company}/{project}/{number:int}/reopen", ReopenAsync).RequirePermission(ProjectsPermissions.MilestonesComplete).WithName("Projects_ReopenMilestone");
    }

    public sealed record VersionRequest(int Version);

    public sealed record MilestoneEdit(int Version, string? NameEn, string? NameAr, decimal Amount, DateOnly DueDate);

    private static async Task<Results<Ok<IReadOnlyList<MilestoneDto>>, ProblemHttpResult>> ListAsync(string company, string project, ISender sender, CancellationToken ct) =>
        (await sender.Send(new ListMilestonesQuery(company, project), ct)).ToOkResult();

    private static async Task<Results<Created<MilestoneDto>, ProblemHttpResult>> CreateAsync(string company, string project, MilestoneInput input, ISender sender, CancellationToken ct) =>
        (await sender.Send(new CreateMilestoneCommand(company, project, input), ct)).ToCreatedResult(m => $"milestones/{company}/{project}/{m.Number}");

    private static async Task<Results<Ok<MilestoneDto>, ProblemHttpResult>> UpdateAsync(string company, string project, int number, MilestoneEdit body, ISender sender, CancellationToken ct) =>
        (await sender.Send(new UpdateMilestoneCommand(company, project, number, body.Version, new MilestoneInput(body.NameEn, body.NameAr, body.Amount, body.DueDate)), ct)).ToOkResult();

    private static async Task<Results<NoContent, ProblemHttpResult>> DeleteAsync(string company, string project, int number, int version, ISender sender, CancellationToken ct) =>
        (await sender.Send(new DeleteMilestoneCommand(company, project, number, version), ct)).ToNoContentResult();

    private static async Task<Results<Ok<MilestoneDto>, ProblemHttpResult>> DoneAsync(string company, string project, int number, VersionRequest body, ISender sender, CancellationToken ct) =>
        (await sender.Send(new MilestoneStepCommand(company, project, number, body.Version, MilestoneStep.Done), ct)).ToOkResult();

    private static async Task<Results<Ok<MilestoneDto>, ProblemHttpResult>> ReopenAsync(string company, string project, int number, VersionRequest body, ISender sender, CancellationToken ct) =>
        (await sender.Send(new MilestoneStepCommand(company, project, number, body.Version, MilestoneStep.Reopen), ct)).ToOkResult();
}
