using ModularBlazor.Module.ERP.Projects.UseCases.Projects;

namespace ModularBlazor.Module.ERP.Projects.Web.Endpoints;

/// <summary>A company's projects: make, change, start, hold, complete, cancel, delete; and their tasks.</summary>
public static class ProjectEndpoints
{
    public sealed record NewProject(ProjectInput Input);
    public sealed record ProjectEdit(int Version, ProjectInput Input);

    /// <param name="Version">The project's version, as the page showed it.</param>
    public sealed record ProjectVersionBody(int Version);

    public sealed record CancelBody(int Version, string? Reason);

    public sealed record NewTask(int Version, TaskInput Input);
    public sealed record TaskEdit(int Version, TaskInput Input);

    /// <param name="Active">True to switch the task on, false to switch it off.</param>
    public sealed record TaskActiveBody(int Version, bool Active);

    public static void Map(IEndpointRouteBuilder group)
    {
        group.MapGet("/{company}", ListAsync).RequirePermission(ProjectsPermissions.ProjectsRead).WithName("Projects_ListProjects");
        group.MapGet("/{company}/{id:int}", GetAsync).RequirePermission(ProjectsPermissions.ProjectsRead).WithName("Projects_GetProject");
        group.MapPost("/{company}", CreateAsync).RequirePermission(ProjectsPermissions.ProjectsWrite).WithName("Projects_CreateProject");
        group.MapPut("/{company}/{id:int}", UpdateAsync).RequirePermission(ProjectsPermissions.ProjectsWrite).WithName("Projects_UpdateProject");
        group.MapDelete("/{company}/{id:int}", DeleteAsync).RequirePermission(ProjectsPermissions.ProjectsWrite).WithName("Projects_DeleteProject");
        group.MapPost("/{company}/{id:int}/activate", ActivateAsync).RequirePermission(ProjectsPermissions.ProjectsWrite).WithName("Projects_ActivateProject");
        group.MapPost("/{company}/{id:int}/hold", HoldAsync).RequirePermission(ProjectsPermissions.ProjectsWrite).WithName("Projects_HoldProject");
        group.MapPost("/{company}/{id:int}/resume", ResumeAsync).RequirePermission(ProjectsPermissions.ProjectsWrite).WithName("Projects_ResumeProject");
        group.MapPost("/{company}/{id:int}/complete", CompleteAsync).RequirePermission(ProjectsPermissions.ProjectsWrite).WithName("Projects_CompleteProject");
        group.MapPost("/{company}/{id:int}/cancel", CancelAsync).RequirePermission(ProjectsPermissions.ProjectsWrite).WithName("Projects_CancelProject");
        group.MapPost("/{company}/{id:int}/tasks", AddTaskAsync).RequirePermission(ProjectsPermissions.ProjectsWrite).WithName("Projects_AddTask");
        group.MapPut("/{company}/{id:int}/tasks/{number:int}", EditTaskAsync).RequirePermission(ProjectsPermissions.ProjectsWrite).WithName("Projects_EditTask");
        group.MapPost("/{company}/{id:int}/tasks/{number:int}/active", SetTaskActiveAsync).RequirePermission(ProjectsPermissions.ProjectsWrite).WithName("Projects_SetTaskActive");
    }

    private static async Task<Results<Ok<IReadOnlyList<ProjectSummaryDto>>, ProblemHttpResult>> ListAsync(string company, ISender sender, CancellationToken ct, string? status = null, string? search = null) =>
        (await sender.Send(new ListProjectsQuery(company, status, search), ct)).ToOkResult();

    private static async Task<Results<Ok<ProjectDto>, ProblemHttpResult>> GetAsync(string company, int id, ISender sender, CancellationToken ct) =>
        (await sender.Send(new GetProjectQuery(company, id), ct)).ToOkResult();

    private static async Task<Results<Created<ProjectDto>, ProblemHttpResult>> CreateAsync(string company, NewProject b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new CreateProjectCommand(company, b.Input), ct)).ToCreatedResult(x => $"projects/{x.CompanyCode}/{x.Id}");

    private static async Task<Results<Ok<ProjectDto>, ProblemHttpResult>> UpdateAsync(string company, int id, ProjectEdit b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new UpdateProjectCommand(company, id, b.Version, b.Input), ct)).ToOkResult();

    private static async Task<Results<NoContent, ProblemHttpResult>> DeleteAsync(string company, int id, ISender sender, CancellationToken ct) =>
        (await sender.Send(new DeleteProjectCommand(company, id), ct)).ToNoContentResult();

    private static async Task<Results<Ok<ProjectDto>, ProblemHttpResult>> ActivateAsync(string company, int id, ProjectVersionBody b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new MoveProjectCommand(company, id, b.Version, ProjectStep.Activate), ct)).ToOkResult();

    private static async Task<Results<Ok<ProjectDto>, ProblemHttpResult>> HoldAsync(string company, int id, ProjectVersionBody b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new MoveProjectCommand(company, id, b.Version, ProjectStep.Hold), ct)).ToOkResult();

    private static async Task<Results<Ok<ProjectDto>, ProblemHttpResult>> ResumeAsync(string company, int id, ProjectVersionBody b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new MoveProjectCommand(company, id, b.Version, ProjectStep.Resume), ct)).ToOkResult();

    private static async Task<Results<Ok<ProjectDto>, ProblemHttpResult>> CompleteAsync(string company, int id, ProjectVersionBody b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new MoveProjectCommand(company, id, b.Version, ProjectStep.Complete), ct)).ToOkResult();

    private static async Task<Results<Ok<ProjectDto>, ProblemHttpResult>> CancelAsync(string company, int id, CancelBody b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new MoveProjectCommand(company, id, b.Version, ProjectStep.Cancel, b.Reason), ct)).ToOkResult();

    private static async Task<Results<Ok<ProjectDto>, ProblemHttpResult>> AddTaskAsync(string company, int id, NewTask b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new ChangeTaskCommand(company, id, b.Version, TaskStep.Add, 0, b.Input, true), ct)).ToOkResult();

    private static async Task<Results<Ok<ProjectDto>, ProblemHttpResult>> EditTaskAsync(string company, int id, int number, TaskEdit b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new ChangeTaskCommand(company, id, b.Version, TaskStep.Edit, number, b.Input, true), ct)).ToOkResult();

    private static async Task<Results<Ok<ProjectDto>, ProblemHttpResult>> SetTaskActiveAsync(string company, int id, int number, TaskActiveBody b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new ChangeTaskCommand(company, id, b.Version, TaskStep.SetActive, number, null, b.Active), ct)).ToOkResult();
}
