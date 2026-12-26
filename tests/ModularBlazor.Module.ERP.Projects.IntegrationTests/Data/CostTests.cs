using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using soft.square.net.WebApi.Contracts.Messaging;
using soft.square.net.WebApi.Contracts.Security;
using soft.square.net.WebApi.Data;
using ModularBlazor.Module.ERP.Projects.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Projects.Core.CostAggregate;
using ModularBlazor.Module.ERP.Projects.Core.EmployeeAggregate;
using ModularBlazor.Module.ERP.Projects.Core.PartyAggregate;
using ModularBlazor.Module.ERP.Projects.Core.ProjectAggregate;
using ModularBlazor.Module.ERP.Projects.Core.RateAggregate;
using ModularBlazor.Module.ERP.Projects.Core.SettingsAggregate;
using ModularBlazor.Module.ERP.Projects.Core.TimesheetAggregate;
using ModularBlazor.Module.ERP.Projects.Infrastructure.Data;
using ModularBlazor.Module.ERP.Projects.UseCases;
using ModularBlazor.Module.ERP.Projects.UseCases.Companies;
using ModularBlazor.Module.ERP.Projects.UseCases.Costs;
using ModularBlazor.Module.ERP.Projects.UseCases.Timesheets;

namespace ModularBlazor.Module.ERP.Projects.IntegrationTests.Data;

/// <summary>What projects cost: the claim and bill events, and the totals with the hours, on a real PostgreSQL built by the module's migrations.</summary>
public sealed class CostTests(PostgreSqlDatabase database) : IClassFixture<PostgreSqlDatabase>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed class NoCompanies : ICompanyLookup
    {
        public Task<CompanyInfo?> FindAsync(string code, CancellationToken ct) => Task.FromResult<CompanyInfo?>(null);
    }

    private sealed class Clock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2027, 3, 3, 9, 0, 0, TimeSpan.Zero);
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
    private static readonly DateOnly Monday = new(2027, 3, 1);

    private static EfRepository<T> Repo<T>(ProjectsDbContext c) where T : class, IAggregateRoot => new(c);

    private static CompanyDirectory Companies(ProjectsDbContext c) => new(Repo<CompanyCopy>(c), new NoCompanies());

    private static IntegrationEnvelope Envelope(string type, object body) =>
        new(Guid.NewGuid(), type, "t", "s", DateTimeOffset.UnixEpoch, "test", "erp-expenses", JsonSerializer.SerializeToElement(body, body.GetType(), IntegrationEnvelope.JsonOptions));

    private static async Task ClaimAsync(ProjectsDbContext c, ClaimPosted claim)
    {
        await new ClaimPostedHandler(Repo<ProjectCost>(c), Snap.Of(c, Time)).HandleAsync(Envelope(ProjectsEvents.ClaimPosted, claim), Ct);
        await c.SaveChangesAsync(Ct);
    }

    private static async Task BillAsync(ProjectsDbContext c, PurchasePosted bill)
    {
        await new PurchasePostedHandler(Repo<ProjectCost>(c), Snap.Of(c, Time)).HandleAsync(Envelope(ProjectsEvents.PurchasePosted, bill), Ct);
        await c.SaveChangesAsync(Ct);
    }

    private async Task<ProjectsDbContext> SeededAsync(string tenant)
    {
        var context = database.For(tenant);
        var hq = CompanyCopy.Create("HQ", "Nile Press", "دار النيل", "EGP", true, 1);
        var nile = PartyCopy.Create("C1", "Nile", "النيل", true, true, 1);
        var omar = EmployeeCopy.Create("HQ", "E-1", "Omar", "عمر", "active", null, 1);
        context.AddRange(hq, nile, omar);
        var web = Project.Create(hq, "WEB", new ProjectDetails("Website", "موقع", "C1", "E-1", new DateOnly(2027, 1, 1), null, BillingType.TimeAndMaterials), nile, omar, "ann", Time.GetUtcNow());
        web.AddTask(new TaskDetails("Design", null, null, 80));
        web.Activate(nile, omar, "ann", Time.GetUtcNow());
        context.Add(web);
        context.Add(Rate.Create(omar, null, new DateOnly(2027, 1, 1), 100m, 300m, null, "ann", Time.GetUtcNow()));
        await context.SaveChangesAsync(Ct);
        return context;
    }

    private static GetProjectCostTotalsHandler Totals(ProjectsDbContext c) => new(Repo<ProjectCost>(c), Repo<Timesheet>(c), Repo<Project>(c), Companies(c));

    [Fact]
    public async Task AClaimWritesARowPerProjectAndAnOlderOrRepeatedEventChangesNothing()
    {
        await using var context = await SeededAsync("cost1");
        var day = new DateOnly(2027, 3, 10);

        await ClaimAsync(context, new ClaimPosted("hq", 7, "EX-000007", day, 1, [new("web", 130m), new("OPS", 20m)]));
        await ClaimAsync(context, new ClaimPosted("HQ", 7, "EX-000007", day, 1, [new("WEB", 999m)]));   // the same version again: ignored
        context.ChangeTracker.Clear();

        (await context.ProjectCosts.OrderBy(c => c.ProjectCode).Select(c => new { c.ProjectCode, c.Amount, c.Source, c.SourceVersion }).ToListAsync(Ct))
            .Select(c => (c.ProjectCode, c.Amount, c.Source, c.SourceVersion)).ToArray().ShouldBe([("OPS", 20m, "expense-claim", 1), ("WEB", 130m, "expense-claim", 1)]);
    }

    [Fact]
    public async Task ANewerVersionReplacesTheAmountsAndDropsAProjectItNoLongerNames()
    {
        await using var context = await SeededAsync("cost2");
        var day = new DateOnly(2027, 3, 10);
        await ClaimAsync(context, new ClaimPosted("HQ", 7, "EX-000007", day, 1, [new("WEB", 130m), new("OPS", 20m)]));

        await ClaimAsync(context, new ClaimPosted("HQ", 7, "EX-000007", day, 2, [new("WEB", 150m)]));
        await ClaimAsync(context, new ClaimPosted("HQ", 8, "EX-000008", day, 1));   // no projects: nothing written
        context.ChangeTracker.Clear();

        (await context.ProjectCosts.Select(c => new { c.ProjectCode, c.Amount, c.SourceVersion }).ToListAsync(Ct)).Select(c => (c.ProjectCode, c.Amount, c.SourceVersion)).ToArray().ShouldBe([("WEB", 150m, 2)]);
    }

    [Fact]
    public async Task TheTotalsPutHoursClaimsAndBillsInTheirMonthsAndShowAnUnknownProjectByItsCode()
    {
        await using var context = await SeededAsync("cost3");
        // 4 hours on WEB on Monday 2027-03-01 at the cost rate of 100, approved by someone else.
        var opened = (await new OpenTimesheetHandler(Repo<Timesheet>(context), Repo<EmployeeCopy>(context), Repo<Project>(context), Repo<ProjectSettings>(context), Companies(context), new Access("ann"), Time)
            .Handle(new OpenTimesheetCommand("HQ", "E-1", Monday), Ct)).Value;
        await context.SaveChangesAsync(Ct);
        var saved = (await new SaveTimesheetHandler(Repo<Timesheet>(context), Repo<EmployeeCopy>(context), Repo<Project>(context), Repo<ProjectSettings>(context), Companies(context))
            .Handle(new SaveTimesheetCommand("HQ", opened.Id, opened.Version, [new TimesheetLineInput("web", 1, Monday, 4m, "work", true)]), Ct)).Value;
        await context.SaveChangesAsync(Ct);
        MoveTimesheetHandler Move(string user) => new(Repo<Timesheet>(context), Repo<Rate>(context), Repo<EmployeeCopy>(context), Repo<Project>(context), Repo<ProjectSettings>(context), Companies(context), new Access(user), Time, Snap.Of(context, Time));
        var submitted = (await Move("ann").Handle(new MoveTimesheetCommand("HQ", saved.Id, saved.Version, TimesheetStep.Submit, null), Ct)).Value;
        await context.SaveChangesAsync(Ct);
        await Move("bob").Handle(new MoveTimesheetCommand("HQ", saved.Id, submitted.Version, TimesheetStep.Approve, null), Ct);
        await context.SaveChangesAsync(Ct);

        await ClaimAsync(context, new ClaimPosted("HQ", 7, "EX-000007", new DateOnly(2027, 3, 10), 1, [new("WEB", 130m)]));
        await BillAsync(context, new PurchasePosted("HQ", "bill", "BILL-2027-000001", new DateOnly(2027, 4, 2), [new("WEB", 500m), new("GHOST", 70m)]));
        await BillAsync(context, new PurchasePosted("HQ", "debit-note", "DN-2027-000001", new DateOnly(2027, 4, 9), [new("WEB", -50m)]));
        await BillAsync(context, new PurchasePosted("HQ", "bill", "BILL-2027-000002", new DateOnly(2027, 4, 9)));   // no project

        var totals = (await Totals(context).Handle(new GetProjectCostTotalsQuery("hq", 2027, null), Ct)).Value;

        totals.Rows.Select(r => (r.ProjectCode, r.Month, r.Labour, r.Expenses, r.Purchases, r.Total)).ToArray().ShouldBe(
            [("GHOST", 4, 0m, 0m, 70m, 70m), ("WEB", 3, 400m, 130m, 0m, 530m), ("WEB", 4, 0m, 0m, 450m, 450m)]);
        totals.Rows.First(r => r.ProjectCode == "WEB").NameEn.ShouldBe("Website");
        totals.Rows.First(r => r.ProjectCode == "GHOST").NameEn.ShouldBeNull();
        (totals.Labour, totals.Expenses, totals.Purchases, totals.Total).ShouldBe((400m, 130m, 520m, 1050m));

        var one = (await Totals(context).Handle(new GetProjectCostTotalsQuery("HQ", 2027, "web"), Ct)).Value;
        one.Rows.Select(r => r.ProjectCode).Distinct().ShouldBe(["WEB"]);
        (await Totals(context).Handle(new GetProjectCostTotalsQuery("HQ", 2026, null), Ct)).Value.Rows.ShouldBeEmpty();
        (await Totals(context).Handle(new GetProjectCostTotalsQuery("HQ", 1999, null), Ct)).Status.ShouldBe(Ardalis.Result.ResultStatus.Invalid);

        var documents = (await new ListProjectCostDocumentsHandler(Repo<ProjectCost>(context), Companies(context))
            .Handle(new ListProjectCostDocumentsQuery("HQ", "web", new DateOnly(2027, 1, 1), new DateOnly(2027, 12, 31)), Ct)).Value;
        documents.Select(d => (d.Source, d.DocumentNumber, d.Amount)).ToArray().ShouldBe([("expense-claim", "EX-000007", 130m), ("purchase-bill", "BILL-2027-000001", 500m), ("purchase-bill", "DN-2027-000001", -50m)]);
    }
}
