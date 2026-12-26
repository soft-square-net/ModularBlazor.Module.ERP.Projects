using Microsoft.EntityFrameworkCore;
using soft.square.net.WebApi.Contracts.Security;
using soft.square.net.WebApi.Data;
using ModularBlazor.Module.ERP.Projects.Core;
using ModularBlazor.Module.ERP.Projects.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Projects.Core.EmployeeAggregate;
using ModularBlazor.Module.ERP.Projects.Core.PartyAggregate;
using ModularBlazor.Module.ERP.Projects.Core.ProjectAggregate;
using ModularBlazor.Module.ERP.Projects.Core.RateAggregate;
using ModularBlazor.Module.ERP.Projects.Infrastructure.Data;
using ModularBlazor.Module.ERP.Projects.UseCases;
using ModularBlazor.Module.ERP.Projects.UseCases.Companies;
using ModularBlazor.Module.ERP.Projects.UseCases.Projects;
using ModularBlazor.Module.ERP.Projects.UseCases.Rates;

namespace ModularBlazor.Module.ERP.Projects.IntegrationTests.Data;

/// <summary>Projects, tasks and rates through the handlers, on a real PostgreSQL built by the module's migrations.</summary>
public sealed class ProjectAndRateTests(PostgreSqlDatabase database) : IClassFixture<PostgreSqlDatabase>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed class NoCompanies : ICompanyLookup
    {
        public Task<CompanyInfo?> FindAsync(string code, CancellationToken ct) => Task.FromResult<CompanyInfo?>(null);
    }

    private sealed class Clock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2027, 3, 15, 9, 0, 0, TimeSpan.Zero);
    }

    private sealed class Access(string? user) : IAccessScopes
    {
        public string? UserId => user;
        public Task<bool> HasPermissionAsync(string permission, CancellationToken ct = default) => Task.FromResult(true);
        public Task<bool> HasPermissionAsync(string permission, IReadOnlyCollection<string> resourceScopes, CancellationToken ct = default) => Task.FromResult(true);
        public Task<IReadOnlyList<string>> ScopesAsync(string permission, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<string>>([]);
        public Task<IReadOnlyCollection<string>> PermissionsAsync(CancellationToken ct = default) => Task.FromResult<IReadOnlyCollection<string>>([]);
        public Task<bool> UserHasPermissionAsync(string userId, string permission, IReadOnlyCollection<string> resourceScopes, CancellationToken ct = default) => Task.FromResult(true);
    }

    private static readonly Clock Time = new();
    private static readonly Access Ann = new("ann");

    private static EfRepository<T> Repo<T>(ProjectsDbContext c) where T : class, IAggregateRoot => new(c);

    private static CompanyDirectory Companies(ProjectsDbContext c) => new(Repo<CompanyCopy>(c), new NoCompanies());

    private async Task<ProjectsDbContext> SeededAsync(string tenant)
    {
        var context = database.For(tenant);
        context.Add(CompanyCopy.Create("HQ", "Nile Press", "دار النيل", "EGP", true, 1));
        context.Add(PartyCopy.Create("C1", "Nile", "النيل", true, true, 1));
        context.Add(PartyCopy.Create("S1", "Supplier", "مورد", false, true, 1));
        context.Add(EmployeeCopy.Create("HQ", "E-1", "Omar", "عمر", "active", null, 1));
        context.Add(EmployeeCopy.Create("HQ", "E-2", "Mona", "منى", "active", null, 1));
        context.Add(EmployeeCopy.Create("HQ", "E-3", "Hana", "هناء", "left", new DateOnly(2027, 1, 1), 1));
        await context.SaveChangesAsync(Ct);
        return context;
    }

    private static ProjectInput Input(string code = "WEB", string billing = "time-and-materials", string? customer = "C1", string manager = "E-1") =>
        new(code, "Website", "موقع", customer, manager, new DateOnly(2027, 3, 1), null, billing);

    private static CreateProjectHandler Create(ProjectsDbContext c) =>
        new(Repo<Project>(c), Repo<PartyCopy>(c), Repo<EmployeeCopy>(c), Companies(c), Ann, Time, Snap.Of(c, Time));

    private static ChangeTaskHandler Tasks(ProjectsDbContext c) => new(Repo<Project>(c), Repo<PartyCopy>(c), Repo<EmployeeCopy>(c), Companies(c));

    private static MoveProjectHandler Move(ProjectsDbContext c) => new(Repo<Project>(c), Repo<PartyCopy>(c), Repo<EmployeeCopy>(c), Companies(c), Ann, Time, Snap.Of(c, Time));

    private static async Task<ProjectDto> NewProjectAsync(ProjectsDbContext c, ProjectInput? input = null)
    {
        var made = await Create(c).Handle(new CreateProjectCommand("hq", input ?? Input()), Ct);
        made.IsSuccess.ShouldBeTrue(string.Join(";", made.Errors));
        await c.SaveChangesAsync(Ct);
        return made.Value;
    }

    private static async Task<ProjectDto> AddTaskAsync(ProjectsDbContext c, ProjectDto p, string name, int? parent = null, decimal hours = 40)
    {
        var done = await Tasks(c).Handle(new ChangeTaskCommand("HQ", p.Id, p.Version, TaskStep.Add, 0, new TaskInput(name, null, parent, hours), true), Ct);
        done.IsSuccess.ShouldBeTrue(string.Join(";", done.Errors));
        await c.SaveChangesAsync(Ct);
        return done.Value;
    }

    [Fact]
    public async Task AProjectIsMadeWithItsManagerAndCustomerNamesAndCanBeReadBack()
    {
        await using var context = await SeededAsync("proj1");

        var made = await NewProjectAsync(context);

        (made.Code, made.Status, made.Currency, made.BillingType, made.CustomerNameEn, made.ManagerNameEn, made.CreatedBy).ShouldBe(("WEB", "draft", "EGP", "time-and-materials", "Nile", "Omar", "ann"));
        var read = await new GetProjectHandler(Repo<Project>(context), Repo<PartyCopy>(context), Repo<EmployeeCopy>(context), Companies(context)).Handle(new GetProjectQuery("HQ", made.Id), Ct);
        read.Value.ManagerNameAr.ShouldBe("عمر");
    }

    [Fact]
    public async Task ASecondProjectWithTheSameCodeInTheCompanyIsRefused()
    {
        await using var context = await SeededAsync("proj2");
        await NewProjectAsync(context);

        var second = await Create(context).Handle(new CreateProjectCommand("HQ", Input("web")), Ct);

        second.Status.ShouldBe(Ardalis.Result.ResultStatus.Conflict);
    }

    [Fact]
    public async Task AnUnknownCustomerOrManagerIsNotFoundAndASupplierIsNotACustomer()
    {
        await using var context = await SeededAsync("proj3");

        (await Create(context).Handle(new CreateProjectCommand("HQ", Input(customer: "NOPE")), Ct)).Status.ShouldBe(Ardalis.Result.ResultStatus.NotFound);
        (await Create(context).Handle(new CreateProjectCommand("HQ", Input(manager: "E-99")), Ct)).Status.ShouldBe(Ardalis.Result.ResultStatus.NotFound);
        await Should.ThrowAsync<DomainException>(async () => await Create(context).Handle(new CreateProjectCommand("HQ", Input(customer: "S1")), Ct));
        await Should.ThrowAsync<DomainException>(async () => await Create(context).Handle(new CreateProjectCommand("HQ", Input(manager: "E-3")), Ct));
    }

    [Fact]
    public async Task TasksAreSavedWithTheProjectAndTheListShowsTheCountAndBudget()
    {
        await using var context = await SeededAsync("proj4");
        var made = await NewProjectAsync(context);
        var withTask = await AddTaskAsync(context, made, "Design", hours: 40);
        await AddTaskAsync(context, withTask, "Mockups", parent: 1, hours: 10);

        await using var read = database.For("proj4");
        var list = await new ListProjectsHandler(Repo<Project>(read), Companies(read)).Handle(new ListProjectsQuery("HQ", null, null), Ct);

        var summary = list.Value.Single();
        (summary.Tasks, summary.BudgetHours).ShouldBe((2, 50m));
        var stored = await read.Projects.Include(p => p.Tasks).SingleAsync(Ct);
        stored.Tasks.Select(t => (t.Number, t.ParentNumber)).ShouldBe([(1, (int?)null), (2, 1)]);
    }

    [Fact]
    public async Task ChangingAProjectFromAnOldVersionConflicts()
    {
        await using var context = await SeededAsync("proj5");
        var made = await NewProjectAsync(context);
        await AddTaskAsync(context, made, "Design");

        var stale = await Tasks(context).Handle(new ChangeTaskCommand("HQ", made.Id, made.Version, TaskStep.Add, 0, new TaskInput("Late", null, null, 1), true), Ct);
        var staleMove = await Move(context).Handle(new MoveProjectCommand("HQ", made.Id, made.Version, ProjectStep.Activate), Ct);

        stale.Status.ShouldBe(Ardalis.Result.ResultStatus.Conflict);
        staleMove.Status.ShouldBe(Ardalis.Result.ResultStatus.Conflict);
    }

    [Fact]
    public async Task ADraftProjectWithATaskIsStartedHeldResumedAndCompletedAndStaysAfterwards()
    {
        await using var context = await SeededAsync("proj6");
        var p = await AddTaskAsync(context, await NewProjectAsync(context), "Design");

        async Task<ProjectDto> Step(ProjectStep step)
        {
            var moved = await Move(context).Handle(new MoveProjectCommand("HQ", p.Id, p.Version, step), Ct);
            moved.IsSuccess.ShouldBeTrue(string.Join(";", moved.Errors));
            await context.SaveChangesAsync(Ct);
            return p = moved.Value;
        }

        (await Step(ProjectStep.Activate)).Status.ShouldBe("active");
        (await Step(ProjectStep.Hold)).Status.ShouldBe("on-hold");
        (await Step(ProjectStep.Resume)).Status.ShouldBe("active");
        var done = await Step(ProjectStep.Complete);
        (done.Status, done.ClosedBy).ShouldBe(("completed", "ann"));

        await using var read = database.For("proj6");
        (await read.Projects.SingleAsync(Ct)).Status.ShouldBe(ProjectStatus.Completed);
        var delete = new DeleteProjectHandler(Repo<Project>(read));
        await Should.ThrowAsync<DomainException>(async () => await delete.Handle(new DeleteProjectCommand("HQ", p.Id), Ct));
    }

    [Fact]
    public async Task AProjectWithNoActiveTaskCannotStartAndADraftOneCanBeDeletedWithItsTasks()
    {
        await using var context = await SeededAsync("proj7");
        var made = await NewProjectAsync(context);

        await Should.ThrowAsync<DomainException>(async () => await Move(context).Handle(new MoveProjectCommand("HQ", made.Id, made.Version, ProjectStep.Activate), Ct));
        var withTask = await AddTaskAsync(context, made, "Design");
        (await new DeleteProjectHandler(Repo<Project>(context)).Handle(new DeleteProjectCommand("HQ", withTask.Id), Ct)).IsSuccess.ShouldBeTrue();
        await context.SaveChangesAsync(Ct);

        (await context.Projects.CountAsync(Ct)).ShouldBe(0);
    }

    [Fact]
    public async Task ACancelledProjectKeepsItsReasonAndTenantsDoNotSeeEachOthersProjects()
    {
        await using var a = await SeededAsync("proj8a");
        var made = await NewProjectAsync(a);
        var cancelled = await Move(a).Handle(new MoveProjectCommand("HQ", made.Id, made.Version, ProjectStep.Cancel, "No budget"), Ct);
        await a.SaveChangesAsync(Ct);

        (cancelled.Value.Status, cancelled.Value.ClosedReason).ShouldBe(("cancelled", "No budget"));
        await using var b = await SeededAsync("proj8b");
        (await b.Projects.CountAsync(Ct)).ShouldBe(0);
    }

    [Fact]
    public async Task ARateIsAddedListedAndASecondOneOnTheSameDayForTheSameProjectIsRefused()
    {
        await using var context = await SeededAsync("rate1");
        var create = new CreateRateHandler(Repo<Rate>(context), Repo<EmployeeCopy>(context), Repo<Project>(context), Companies(context), Ann, Time);
        var from = new DateOnly(2027, 1, 1);

        var first = await create.Handle(new CreateRateCommand("HQ", new RateInput("e-1", null, from, 100m, 300m, "Designer")), Ct);
        await context.SaveChangesAsync(Ct);
        var again = await create.Handle(new CreateRateCommand("HQ", new RateInput("E-1", null, from, 1m, 2m, null)), Ct);

        first.IsSuccess.ShouldBeTrue();
        (first.Value.EmployeeNameEn, first.Value.ProjectCode, first.Value.Currency, first.Value.CanBeChanged).ShouldBe(("Omar", null, "EGP", false));
        again.Status.ShouldBe(Ardalis.Result.ResultStatus.Conflict);
        var list = await new ListRatesHandler(Repo<Rate>(context), Repo<EmployeeCopy>(context), Companies(context), Time).Handle(new ListRatesQuery("HQ", null, null), Ct);
        list.Value.Select(r => (r.EmployeeNumber, r.CostRate, r.Role)).ShouldBe([("E-1", 100m, "Designer")]);
    }

    [Fact]
    public async Task TheRateOfTheDayUsesTheProjectRowFirstThenTheDefaultAndSaysWhenThereIsNone()
    {
        await using var context = await SeededAsync("rate2");
        var web = await NewProjectAsync(context);
        var create = new CreateRateHandler(Repo<Rate>(context), Repo<EmployeeCopy>(context), Repo<Project>(context), Companies(context), Ann, Time);
        foreach (var (project, from, cost) in new[] { ((string?)null, new DateOnly(2027, 1, 1), 100m), ("WEB", new DateOnly(2027, 2, 1), 150m), (null, new DateOnly(2027, 3, 1), 120m) })
        {
            var made = await create.Handle(new CreateRateCommand("HQ", new RateInput("E-1", project, from, cost, cost * 3, null)), Ct);
            made.IsSuccess.ShouldBeTrue(string.Join(";", made.Errors));
            await context.SaveChangesAsync(Ct);
        }
        var of = new GetRateOfTheDayHandler(Repo<Rate>(context), Repo<EmployeeCopy>(context), Companies(context), Time);

        (await of.Handle(new GetRateOfTheDayQuery("HQ", "E-1", "WEB", new DateOnly(2027, 3, 10)), Ct)).Value.Rate!.CostRate.ShouldBe(150m);
        (await of.Handle(new GetRateOfTheDayQuery("HQ", "E-1", null, new DateOnly(2027, 3, 10)), Ct)).Value.Rate!.CostRate.ShouldBe(120m);
        (await of.Handle(new GetRateOfTheDayQuery("HQ", "E-1", null, new DateOnly(2027, 2, 10)), Ct)).Value.Rate!.CostRate.ShouldBe(100m);
        var none = (await of.Handle(new GetRateOfTheDayQuery("HQ", "E-1", null, new DateOnly(2026, 1, 1)), Ct)).Value;
        (none.Found, none.Rate).ShouldBe((false, null));
        web.Code.ShouldBe("WEB");
    }

    [Fact]
    public async Task ARateOfAnUnknownPersonOrProjectIsNotFound()
    {
        await using var context = await SeededAsync("rate3");
        var create = new CreateRateHandler(Repo<Rate>(context), Repo<EmployeeCopy>(context), Repo<Project>(context), Companies(context), Ann, Time);

        (await create.Handle(new CreateRateCommand("HQ", new RateInput("E-99", null, new DateOnly(2027, 1, 1), 0m, 0m, null)), Ct)).Status.ShouldBe(Ardalis.Result.ResultStatus.NotFound);
        (await create.Handle(new CreateRateCommand("HQ", new RateInput("E-1", "NOPE", new DateOnly(2027, 1, 1), 0m, 0m, null)), Ct)).Status.ShouldBe(Ardalis.Result.ResultStatus.NotFound);
    }

    [Fact]
    public async Task AFutureRateCanBeChangedAndDeletedAndAPastOneCannot()
    {
        await using var context = await SeededAsync("rate4");
        var create = new CreateRateHandler(Repo<Rate>(context), Repo<EmployeeCopy>(context), Repo<Project>(context), Companies(context), Ann, Time);
        var past = (await create.Handle(new CreateRateCommand("HQ", new RateInput("E-1", null, new DateOnly(2027, 1, 1), 100m, 300m, null)), Ct)).Value;
        var future = (await create.Handle(new CreateRateCommand("HQ", new RateInput("E-1", null, new DateOnly(2027, 6, 1), 110m, 320m, null)), Ct)).Value;
        await context.SaveChangesAsync(Ct);
        var update = new UpdateRateHandler(Repo<Rate>(context), Repo<EmployeeCopy>(context), Companies(context), Time);
        var delete = new DeleteRateHandler(Repo<Rate>(context), Time);

        var changed = await update.Handle(new UpdateRateCommand("HQ", future.Id, future.Version, new RateChange(115m, 330m, "Lead")), Ct);
        await context.SaveChangesAsync(Ct);

        (changed.Value.CostRate, changed.Value.Role, changed.Value.Version, changed.Value.CanBeChanged).ShouldBe((115m, "Lead", 1, true));
        await Should.ThrowAsync<DomainException>(async () => await update.Handle(new UpdateRateCommand("HQ", past.Id, past.Version, new RateChange(1m, 1m, null)), Ct));
        await Should.ThrowAsync<DomainException>(async () => await delete.Handle(new DeleteRateCommand("HQ", past.Id), Ct));
        (await update.Handle(new UpdateRateCommand("HQ", future.Id, 0, new RateChange(1m, 1m, null)), Ct)).Status.ShouldBe(Ardalis.Result.ResultStatus.Conflict);
        (await delete.Handle(new DeleteRateCommand("HQ", future.Id), Ct)).IsSuccess.ShouldBeTrue();
        await context.SaveChangesAsync(Ct);
        (await context.Rates.CountAsync(Ct)).ShouldBe(1);
    }
}
