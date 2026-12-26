using ModularBlazor.Module.ERP.Projects.Core;
using ModularBlazor.Module.ERP.Projects.Core.BillingAggregate;
using ModularBlazor.Module.ERP.Projects.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Projects.Core.MilestoneAggregate;
using ModularBlazor.Module.ERP.Projects.Core.ProjectAggregate;
using ModularBlazor.Module.ERP.Projects.UseCases.Companies;

namespace ModularBlazor.Module.ERP.Projects.UseCases.Milestones;

/// <param name="Status">open or done.</param>
/// <param name="Billed">True while a billing run that is not released holds it; <c>RunNumber</c> is that run.</param>
public sealed record MilestoneDto(
    int Number, string ProjectCode, string NameEn, string NameAr, decimal Amount, DateOnly DueDate, string Status, DateTimeOffset? DoneAt, string? DoneBy, bool Billed, int? RunNumber, int Version);

public sealed record MilestoneInput(string? NameEn, string? NameAr, decimal Amount, DateOnly DueDate);

/// <summary>Finds the project of a milestone call: the company, then the project by its code.</summary>
internal sealed class MilestoneReader(IReadRepository<Project> projects, IReadRepository<BillingRun> runs, CompanyDirectory companies)
{
    public async Task<Result<(CompanyCopy Company, Project Project)>> ProjectAsync(string company, string code, CancellationToken ct)
    {
        var found = await companies.FindAsync(company, ct);
        if (!found.IsSuccess) return found.As<CompanyCopy, (CompanyCopy, Project)>();
        var projectCode = Rules.PartyCode(code);
        return await projects.FirstOrDefaultAsync(new ProjectByCodeSpec(found.Value.Code, projectCode), ct) is { } project
            ? (found.Value, project)
            : Result<(CompanyCopy, Project)>.NotFound($"There is no project {projectCode} in {found.Value.Code}.");
    }

    /// <summary>The runs' number for each milestone that is billed.</summary>
    public async Task<IReadOnlyDictionary<int, int>> BilledAsync(string company, string project, CancellationToken ct) =>
        (await runs.ListAsync(new BillingRunsOfProjectSpec(company, project), ct))
        .SelectMany(r => r.Items.Where(i => i.Source == BillingSource.Milestone).Select(i => (i.SourceId, r.Number)))
        .ToDictionary(x => x.SourceId, x => x.Number);

    public static MilestoneDto Dto(Milestone m, IReadOnlyDictionary<int, int> billed) =>
        new(m.Number, m.ProjectCode, m.NameEn, m.NameAr, m.Amount, m.DueDate, m.Status == MilestoneStatus.Done ? "done" : "open", m.DoneAt, m.DoneBy,
            billed.ContainsKey(m.Id), billed.TryGetValue(m.Id, out var run) ? run : null, m.Version);
}

public sealed record ListMilestonesQuery(string Company, string Project) : IQuery<Result<IReadOnlyList<MilestoneDto>>>;

public sealed class ListMilestonesHandler(IReadRepository<Milestone> milestones, IReadRepository<Project> projects, IReadRepository<BillingRun> runs, CompanyDirectory companies)
    : IQueryHandler<ListMilestonesQuery, Result<IReadOnlyList<MilestoneDto>>>
{
    public async ValueTask<Result<IReadOnlyList<MilestoneDto>>> Handle(ListMilestonesQuery query, CancellationToken ct)
    {
        var reader = new MilestoneReader(projects, runs, companies);
        var found = await reader.ProjectAsync(query.Company, query.Project, ct);
        if (!found.IsSuccess) return found.As<(CompanyCopy, Project), IReadOnlyList<MilestoneDto>>();
        var (company, project) = found.Value;
        var billed = await reader.BilledAsync(company.Code, project.Code, ct);
        return Result<IReadOnlyList<MilestoneDto>>.Success([.. (await milestones.ListAsync(new MilestonesOfProjectSpec(company.Code, project.Code), ct)).Select(m => MilestoneReader.Dto(m, billed))]);
    }
}

public sealed record CreateMilestoneCommand(string Company, string Project, MilestoneInput Input) : ICommand<Result<MilestoneDto>>;

public sealed class CreateMilestoneHandler(IRepository<Milestone> milestones, IReadRepository<Project> projects, IReadRepository<BillingRun> runs, CompanyDirectory companies, IAccessScopes access, TimeProvider clock)
    : ICommandHandler<CreateMilestoneCommand, Result<MilestoneDto>>
{
    public async ValueTask<Result<MilestoneDto>> Handle(CreateMilestoneCommand command, CancellationToken ct)
    {
        var found = await new MilestoneReader(projects, runs, companies).ProjectAsync(command.Company, command.Project, ct);
        if (!found.IsSuccess) return found.As<(CompanyCopy, Project), MilestoneDto>();
        var (company, project) = found.Value;
        var next = (await milestones.ListAsync(new MilestonesOfProjectSpec(company.Code, project.Code), ct)).Select(m => m.Number).DefaultIfEmpty(0).Max() + 1;
        var i = command.Input;
        var milestone = Milestone.Create(project, next, new MilestoneDetails(i.NameEn, i.NameAr, i.Amount, i.DueDate), access.UserId, clock.GetUtcNow());
        await milestones.AddAsync(milestone, ct);
        return MilestoneReader.Dto(milestone, new Dictionary<int, int>());
    }
}

public sealed record UpdateMilestoneCommand(string Company, string Project, int Number, int Version, MilestoneInput Input) : ICommand<Result<MilestoneDto>>;

public sealed class UpdateMilestoneHandler(IRepository<Milestone> milestones, IReadRepository<Project> projects, IReadRepository<BillingRun> runs, CompanyDirectory companies)
    : ICommandHandler<UpdateMilestoneCommand, Result<MilestoneDto>>
{
    public async ValueTask<Result<MilestoneDto>> Handle(UpdateMilestoneCommand command, CancellationToken ct)
    {
        var found = await new MilestoneReader(projects, runs, companies).ProjectAsync(command.Company, command.Project, ct);
        if (!found.IsSuccess) return found.As<(CompanyCopy, Project), MilestoneDto>();
        var (company, project) = found.Value;
        if (await milestones.FirstOrDefaultAsync(new MilestoneByNumberSpec(company.Code, project.Code, command.Number), ct) is not { } milestone)
            return Result<MilestoneDto>.NotFound($"There is no milestone {command.Number} on {project.Code}.");
        if (milestone.Version != command.Version) return Result<MilestoneDto>.Conflict(Stale.Message("The milestone"));
        milestone.Edit(new MilestoneDetails(command.Input.NameEn, command.Input.NameAr, command.Input.Amount, command.Input.DueDate));
        await milestones.UpdateAsync(milestone, ct);
        return MilestoneReader.Dto(milestone, new Dictionary<int, int>());
    }
}

public sealed record DeleteMilestoneCommand(string Company, string Project, int Number, int Version) : ICommand<Result>;

public sealed class DeleteMilestoneHandler(IRepository<Milestone> milestones, IReadRepository<Project> projects, IReadRepository<BillingRun> runs, CompanyDirectory companies)
    : ICommandHandler<DeleteMilestoneCommand, Result>
{
    public async ValueTask<Result> Handle(DeleteMilestoneCommand command, CancellationToken ct)
    {
        var found = await new MilestoneReader(projects, runs, companies).ProjectAsync(command.Company, command.Project, ct);
        if (!found.IsSuccess)
            return found.Status == ResultStatus.NotFound ? Result.NotFound([.. found.Errors]) : found.Status == ResultStatus.Unavailable ? Result.Unavailable([.. found.Errors]) : Result.Error(new ErrorList([.. found.Errors]));
        var (company, project) = found.Value;
        if (await milestones.FirstOrDefaultAsync(new MilestoneByNumberSpec(company.Code, project.Code, command.Number), ct) is not { } milestone)
            return Result.NotFound($"There is no milestone {command.Number} on {project.Code}.");
        if (milestone.Version != command.Version) return Result.Conflict(Stale.Message("The milestone"));
        milestone.EnsureDeletable();
        await milestones.DeleteAsync(milestone, ct);
        return Result.Success();
    }
}

public enum MilestoneStep { Done, Reopen }

public sealed record MilestoneStepCommand(string Company, string Project, int Number, int Version, MilestoneStep Step) : ICommand<Result<MilestoneDto>>;

/// <summary>Marks a milestone done (the person who does it is kept) or takes it back to open (not once it is billed).</summary>
public sealed class MilestoneStepHandler(IRepository<Milestone> milestones, IReadRepository<Project> projects, IReadRepository<BillingRun> runs, CompanyDirectory companies, IAccessScopes access, TimeProvider clock)
    : ICommandHandler<MilestoneStepCommand, Result<MilestoneDto>>
{
    public async ValueTask<Result<MilestoneDto>> Handle(MilestoneStepCommand command, CancellationToken ct)
    {
        var reader = new MilestoneReader(projects, runs, companies);
        var found = await reader.ProjectAsync(command.Company, command.Project, ct);
        if (!found.IsSuccess) return found.As<(CompanyCopy, Project), MilestoneDto>();
        var (company, project) = found.Value;
        if (await milestones.FirstOrDefaultAsync(new MilestoneByNumberSpec(company.Code, project.Code, command.Number), ct) is not { } milestone)
            return Result<MilestoneDto>.NotFound($"There is no milestone {command.Number} on {project.Code}.");
        if (milestone.Version != command.Version) return Result<MilestoneDto>.Conflict(Stale.Message("The milestone"));
        var billed = await reader.BilledAsync(company.Code, project.Code, ct);
        if (command.Step == MilestoneStep.Done) milestone.MarkDone(project, access.UserId, clock.GetUtcNow());
        else
        {
            if (billed.TryGetValue(milestone.Id, out var run)) return Result<MilestoneDto>.Conflict($"The milestone is billed in run {run}; it is reopened once that run is released.");
            milestone.Reopen();
        }
        await milestones.UpdateAsync(milestone, ct);
        return MilestoneReader.Dto(milestone, billed);
    }
}
