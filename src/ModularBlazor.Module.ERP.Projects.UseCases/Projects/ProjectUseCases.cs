using ModularBlazor.Module.ERP.Projects.Core;
using ModularBlazor.Module.ERP.Projects.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Projects.Core.EmployeeAggregate;
using ModularBlazor.Module.ERP.Projects.Core.PartyAggregate;
using ModularBlazor.Module.ERP.Projects.Core.ProjectAggregate;
using ModularBlazor.Module.ERP.Projects.UseCases.Companies;
using ModularBlazor.Module.ERP.Projects.UseCases.Reports;

namespace ModularBlazor.Module.ERP.Projects.UseCases.Projects;

/// <summary>The words the API uses for a project's status and billing type.</summary>
public static class ProjectWords
{
    public static string Name(ProjectStatus status) => status switch
    {
        ProjectStatus.OnHold => "on-hold",
        _ => status.ToString().ToLowerInvariant()
    };

    public static string Name(BillingType type) => type switch
    {
        BillingType.TimeAndMaterials => "time-and-materials",
        BillingType.FixedPrice => "fixed-price",
        _ => "internal"
    };

    /// <summary>The status a list is filtered by, checked; null for all.</summary>
    public static ProjectStatus? StatusFilter(string? word) => string.IsNullOrWhiteSpace(word) ? null : word.Trim().ToLowerInvariant() switch
    {
        "draft" => ProjectStatus.Draft,
        "active" => ProjectStatus.Active,
        "on-hold" => ProjectStatus.OnHold,
        "completed" => ProjectStatus.Completed,
        "cancelled" => ProjectStatus.Cancelled,
        _ => throw new DomainException("The status is draft, active, on-hold, completed or cancelled.")
    };

    public static BillingType Billing(string? word) => (word ?? "").Trim().ToLowerInvariant() switch
    {
        "time-and-materials" => BillingType.TimeAndMaterials,
        "fixed-price" => BillingType.FixedPrice,
        "internal" => BillingType.Internal,
        _ => throw new DomainException("The billing type is time-and-materials, fixed-price or internal.")
    };
}

public sealed record ProjectTaskDto(int Number, string NameEn, string NameAr, int? ParentNumber, decimal BudgetHours, bool IsActive);

public sealed record ProjectSummaryDto(
    int Id, string CompanyCode, string Code, string NameEn, string NameAr, string? CustomerCode, string ManagerNumber, string BillingType, string Status, DateOnly StartDate, DateOnly? EndDate,
    int Tasks, decimal BudgetHours);

public sealed record ProjectDto(
    int Id, string CompanyCode, string Code, string NameEn, string NameAr, string? CustomerCode, string? CustomerNameEn, string? CustomerNameAr, string ManagerNumber, string? ManagerNameEn,
    string? ManagerNameAr, DateOnly StartDate, DateOnly? EndDate, string Currency, string BillingType, string Status, IReadOnlyList<ProjectTaskDto> Tasks, decimal BudgetHours,
    DateTimeOffset CreatedAt, string? CreatedBy, DateTimeOffset? ActivatedAt, DateTimeOffset? ClosedAt, string? ClosedBy, string? ClosedReason, int Version);

/// <param name="BillingType">time-and-materials, fixed-price or internal.</param>
public sealed record ProjectInput(string? Code, string? NameEn, string? NameAr, string? CustomerCode, string? ManagerNumber, DateOnly StartDate, DateOnly? EndDate, string? BillingType);

public sealed record TaskInput(string? NameEn, string? NameAr, int? ParentNumber, decimal BudgetHours);

internal sealed class ProjectReader(IReadRepository<PartyCopy> parties, IReadRepository<EmployeeCopy> employees)
{
    public async Task<PartyCopy?> CustomerAsync(string? code, CancellationToken ct) =>
        string.IsNullOrWhiteSpace(code) ? null : await parties.FirstOrDefaultAsync(new PartyCopyByCodeSpec(Rules.PartyCode(code)), ct);

    public async Task<EmployeeCopy?> ManagerAsync(string company, string? number, CancellationToken ct) =>
        string.IsNullOrWhiteSpace(number) ? null : await employees.FirstOrDefaultAsync(new EmployeeCopyByNumberSpec(company, Rules.PartyCode(number)), ct);

    public async Task<ProjectDto> DtoAsync(Project p, CancellationToken ct)
    {
        var customer = await CustomerAsync(p.CustomerCode, ct);
        var manager = await ManagerAsync(p.CompanyCode, p.ManagerNumber, ct);
        return new ProjectDto(p.Id, p.CompanyCode, p.Code, p.NameEn, p.NameAr, p.CustomerCode, customer?.NameEn, customer?.NameAr, p.ManagerNumber, manager?.NameEn, manager?.NameAr,
            p.StartDate, p.EndDate, p.Currency, ProjectWords.Name(p.BillingType), ProjectWords.Name(p.Status),
            [.. p.Tasks.OrderBy(t => t.Number).Select(t => new ProjectTaskDto(t.Number, t.NameEn, t.NameAr, t.ParentNumber, t.BudgetHours, t.IsActive))], p.BudgetHours,
            p.CreatedAt, p.CreatedBy, p.ActivatedAt, p.ClosedAt, p.ClosedBy, p.ClosedReason, p.Version);
    }
}

public sealed record ListProjectsQuery(string Company, string? Status, string? Search) : IQuery<Result<IReadOnlyList<ProjectSummaryDto>>>;

public sealed class ListProjectsHandler(IReadRepository<Project> projects, CompanyDirectory companies) : IQueryHandler<ListProjectsQuery, Result<IReadOnlyList<ProjectSummaryDto>>>
{
    public async ValueTask<Result<IReadOnlyList<ProjectSummaryDto>>> Handle(ListProjectsQuery query, CancellationToken ct)
    {
        var company = await companies.FindAsync(query.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, IReadOnlyList<ProjectSummaryDto>>();
        var found = await projects.ListAsync(new ProjectsSpec(company.Value.Code, ProjectWords.StatusFilter(query.Status), query.Search), ct);
        return Result<IReadOnlyList<ProjectSummaryDto>>.Success([.. found.Select(p => new ProjectSummaryDto(p.Id, p.CompanyCode, p.Code, p.NameEn, p.NameAr, p.CustomerCode, p.ManagerNumber,
            ProjectWords.Name(p.BillingType), ProjectWords.Name(p.Status), p.StartDate, p.EndDate, p.Tasks.Count(t => t.IsActive), p.BudgetHours))]);
    }
}

public sealed record GetProjectQuery(string Company, int Id) : IQuery<Result<ProjectDto>>;

public sealed class GetProjectHandler(IReadRepository<Project> projects, IReadRepository<PartyCopy> parties, IReadRepository<EmployeeCopy> employees, CompanyDirectory companies)
    : IQueryHandler<GetProjectQuery, Result<ProjectDto>>
{
    public async ValueTask<Result<ProjectDto>> Handle(GetProjectQuery query, CancellationToken ct)
    {
        var company = await companies.FindAsync(query.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, ProjectDto>();
        return await projects.FirstOrDefaultAsync(new ProjectByIdSpec(company.Value.Code, query.Id), ct) is { } project
            ? await new ProjectReader(parties, employees).DtoAsync(project, ct)
            : Result<ProjectDto>.NotFound($"There is no project {query.Id} in {query.Company}.");
    }
}

public sealed record CreateProjectCommand(string Company, ProjectInput Input) : ICommand<Result<ProjectDto>>;

/// <summary>Opens a draft project. Its code is the company's own (two projects of a company do not share one); its tasks are added after.</summary>
public sealed class CreateProjectHandler(
    IRepository<Project> projects, IReadRepository<PartyCopy> parties, IReadRepository<EmployeeCopy> employees, CompanyDirectory companies, IAccessScopes access, TimeProvider clock, ProjectSnapshots snapshots)
    : ICommandHandler<CreateProjectCommand, Result<ProjectDto>>
{
    public async ValueTask<Result<ProjectDto>> Handle(CreateProjectCommand command, CancellationToken ct)
    {
        var company = await companies.FindAsync(command.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, ProjectDto>();
        var input = command.Input;
        var code = Rules.Code(input.Code);
        if (await projects.FirstOrDefaultAsync(new ProjectByCodeSpec(company.Value.Code, code), ct) is not null)
            return Result<ProjectDto>.Conflict($"There is already a project {code} in {company.Value.Code}.");
        var reader = new ProjectReader(parties, employees);
        var customer = await reader.CustomerAsync(input.CustomerCode, ct);
        if (!string.IsNullOrWhiteSpace(input.CustomerCode) && customer is null) return Result<ProjectDto>.NotFound($"There is no customer {input.CustomerCode}.");
        var manager = await reader.ManagerAsync(company.Value.Code, input.ManagerNumber, ct);
        if (manager is null) return Result<ProjectDto>.NotFound($"There is no employee {input.ManagerNumber} in {company.Value.Code} to manage the project.");
        var project = Project.Create(company.Value, code, Details(input), customer, manager, access.UserId, clock.GetUtcNow());
        await snapshots.PublishAsync(project.CompanyCode, [project.Code], new PendingChange(Project: project), ct);
        await projects.AddAsync(project, ct);
        return await reader.DtoAsync(project, ct);
    }

    internal static ProjectDetails Details(ProjectInput i) =>
        new(i.NameEn, i.NameAr, i.CustomerCode, i.ManagerNumber, i.StartDate, i.EndDate, ProjectWords.Billing(i.BillingType));
}

public sealed record UpdateProjectCommand(string Company, int Id, int Version, ProjectInput Input) : ICommand<Result<ProjectDto>>;

/// <summary>Changes a project that is not over. Its code does not change.</summary>
public sealed class UpdateProjectHandler(IRepository<Project> projects, IReadRepository<PartyCopy> parties, IReadRepository<EmployeeCopy> employees, CompanyDirectory companies, ProjectSnapshots snapshots)
    : ICommandHandler<UpdateProjectCommand, Result<ProjectDto>>
{
    public async ValueTask<Result<ProjectDto>> Handle(UpdateProjectCommand command, CancellationToken ct)
    {
        var company = await companies.FindAsync(command.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, ProjectDto>();
        var project = await projects.FirstOrDefaultAsync(new ProjectByIdSpec(company.Value.Code, command.Id), ct);
        if (project is null) return Result<ProjectDto>.NotFound($"There is no project {command.Id} in {command.Company}.");
        if (project.Version != command.Version) return Result<ProjectDto>.Conflict(Stale.Message($"The project {project.Code}"));
        var input = command.Input;
        if (!string.IsNullOrWhiteSpace(input.Code) && Rules.Code(input.Code) != project.Code)
            return Result<ProjectDto>.Invalid(new ValidationError("code", "The code of a project does not change."));
        var reader = new ProjectReader(parties, employees);
        var customer = await reader.CustomerAsync(input.CustomerCode, ct);
        if (!string.IsNullOrWhiteSpace(input.CustomerCode) && customer is null) return Result<ProjectDto>.NotFound($"There is no customer {input.CustomerCode}.");
        var manager = await reader.ManagerAsync(company.Value.Code, input.ManagerNumber, ct);
        if (manager is null) return Result<ProjectDto>.NotFound($"There is no employee {input.ManagerNumber} in {company.Value.Code} to manage the project.");
        project.Edit(CreateProjectHandler.Details(input), customer, manager);
        await snapshots.PublishAsync(project.CompanyCode, [project.Code], new PendingChange(Project: project), ct);
        await projects.UpdateAsync(project, ct);
        return await reader.DtoAsync(project, ct);
    }
}

public enum ProjectStep { Activate, Hold, Resume, Complete, Cancel }

public sealed record MoveProjectCommand(string Company, int Id, int Version, ProjectStep Step, string? Reason = null) : ICommand<Result<ProjectDto>>;

/// <summary>Start, hold, resume, complete or cancel (with a reason) a project.</summary>
public sealed class MoveProjectHandler(
    IRepository<Project> projects, IReadRepository<PartyCopy> parties, IReadRepository<EmployeeCopy> employees, CompanyDirectory companies, IAccessScopes access, TimeProvider clock, ProjectSnapshots snapshots)
    : ICommandHandler<MoveProjectCommand, Result<ProjectDto>>
{
    public async ValueTask<Result<ProjectDto>> Handle(MoveProjectCommand command, CancellationToken ct)
    {
        var company = await companies.FindAsync(command.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, ProjectDto>();
        var project = await projects.FirstOrDefaultAsync(new ProjectByIdSpec(company.Value.Code, command.Id), ct);
        if (project is null) return Result<ProjectDto>.NotFound($"There is no project {command.Id} in {command.Company}.");
        if (project.Version != command.Version) return Result<ProjectDto>.Conflict(Stale.Message($"The project {project.Code}"));
        var reader = new ProjectReader(parties, employees);
        var now = clock.GetUtcNow();
        switch (command.Step)
        {
            case ProjectStep.Activate:
                project.Activate(await reader.CustomerAsync(project.CustomerCode, ct), await reader.ManagerAsync(project.CompanyCode, project.ManagerNumber, ct), access.UserId, now);
                break;
            case ProjectStep.Hold: project.Hold(); break;
            case ProjectStep.Resume: project.Resume(); break;
            case ProjectStep.Complete: project.Complete(access.UserId, now); break;
            default: project.Cancel(command.Reason, access.UserId, now); break;
        }
        await snapshots.PublishAsync(project.CompanyCode, [project.Code], new PendingChange(Project: project), ct);
        await projects.UpdateAsync(project, ct);
        return await reader.DtoAsync(project, ct);
    }
}

public sealed record DeleteProjectCommand(string Company, int Id) : ICommand<Result>;

public sealed class DeleteProjectHandler(IRepository<Project> projects) : ICommandHandler<DeleteProjectCommand, Result>
{
    public async ValueTask<Result> Handle(DeleteProjectCommand command, CancellationToken ct)
    {
        var project = await projects.FirstOrDefaultAsync(new ProjectByIdSpec(Rules.PartyCode(command.Company), command.Id), ct);
        if (project is null) return Result.NotFound($"There is no project {command.Id} in {command.Company}.");
        project.EnsureDeletable();
        await projects.DeleteAsync(project, ct);
        return Result.Success();
    }
}

public enum TaskStep { Add, Edit, SetActive }

/// <param name="Number">The task's number for Edit and SetActive; ignored for Add.</param>
/// <param name="Input">The task as typed, for Add and Edit.</param>
/// <param name="Active">For SetActive: true to switch the task on, false to switch it off.</param>
public sealed record ChangeTaskCommand(string Company, int Id, int Version, TaskStep Step, int Number, TaskInput? Input, bool Active) : ICommand<Result<ProjectDto>>;

/// <summary>Adds a task, changes one, or switches one off or on; the project is saved with its new version.</summary>
public sealed class ChangeTaskHandler(IRepository<Project> projects, IReadRepository<PartyCopy> parties, IReadRepository<EmployeeCopy> employees, CompanyDirectory companies)
    : ICommandHandler<ChangeTaskCommand, Result<ProjectDto>>
{
    public async ValueTask<Result<ProjectDto>> Handle(ChangeTaskCommand command, CancellationToken ct)
    {
        var company = await companies.FindAsync(command.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, ProjectDto>();
        var project = await projects.FirstOrDefaultAsync(new ProjectByIdSpec(company.Value.Code, command.Id), ct);
        if (project is null) return Result<ProjectDto>.NotFound($"There is no project {command.Id} in {command.Company}.");
        if (project.Version != command.Version) return Result<ProjectDto>.Conflict(Stale.Message($"The project {project.Code}"));
        var details = command.Input is { } i ? new TaskDetails(i.NameEn, i.NameAr, i.ParentNumber, i.BudgetHours) : null;
        switch (command.Step)
        {
            case TaskStep.Add: project.AddTask(details ?? throw new DomainException("A task needs a name.")); break;
            case TaskStep.Edit: project.EditTask(command.Number, details ?? throw new DomainException("A task needs a name.")); break;
            default: project.SetTaskActive(command.Number, command.Active); break;
        }
        await projects.UpdateAsync(project, ct);
        return await new ProjectReader(parties, employees).DtoAsync(project, ct);
    }
}
