using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using soft.square.net.WebApi.Contracts.Messaging;
using soft.square.net.WebApi.Contracts.Security;
using soft.square.net.WebApi.Data;
using ModularBlazor.Module.ERP.Projects.Core.BillingAggregate;
using ModularBlazor.Module.ERP.Projects.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Projects.Core.CostAggregate;
using ModularBlazor.Module.ERP.Projects.Core.EmployeeAggregate;
using ModularBlazor.Module.ERP.Projects.Core.MilestoneAggregate;
using ModularBlazor.Module.ERP.Projects.Core.PartyAggregate;
using ModularBlazor.Module.ERP.Projects.Core.ProjectAggregate;
using ModularBlazor.Module.ERP.Projects.Core.RateAggregate;
using ModularBlazor.Module.ERP.Projects.Core.SettingsAggregate;
using ModularBlazor.Module.ERP.Projects.Core.TimesheetAggregate;
using ModularBlazor.Module.ERP.Projects.Infrastructure.Data;
using ModularBlazor.Module.ERP.Projects.UseCases;
using ModularBlazor.Module.ERP.Projects.UseCases.Billing;
using ModularBlazor.Module.ERP.Projects.UseCases.Companies;
using ModularBlazor.Module.ERP.Projects.UseCases.Milestones;
using ModularBlazor.Module.ERP.Projects.UseCases.Timesheets;

namespace ModularBlazor.Module.ERP.Projects.IntegrationTests.Data;

/// <summary>Billing runs and milestones, with Finance's answers and events, on a real PostgreSQL built by the module's migrations. Each test uses a tenant of its own.</summary>
public sealed class BillingTests(PostgreSqlDatabase database) : IClassFixture<PostgreSqlDatabase>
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

    /// <summary>Finance's side of the API: it makes a draft (with the next id), refuses, or cannot be reached.</summary>
    private sealed class FakeFinance : IInvoiceDrafts
    {
        public Exception? Fails { get; set; }
        public List<InvoiceDraft> Asked { get; } = [];

        public Task<InvoiceDraftResult> CreateAsync(InvoiceDraft draft, CancellationToken ct)
        {
            if (Fails is not null) throw Fails;
            Asked.Add(draft);
            return Task.FromResult(new InvoiceDraftResult(100 + Asked.Count));
        }
    }

    private static readonly Clock Time = new();
    private static readonly DateOnly Monday = new(2027, 3, 1);

    private static EfRepository<T> Repo<T>(ProjectsDbContext c) where T : class, IAggregateRoot => new(c);

    private static CompanyDirectory Companies(ProjectsDbContext c) => new(Repo<CompanyCopy>(c), new NoCompanies());

    private async Task<ProjectsDbContext> SeededAsync(string tenant, BillingType billing = BillingType.TimeAndMaterials, bool account = true)
    {
        var context = database.For(tenant);
        var hq = CompanyCopy.Create("HQ", "Nile Press", "دار النيل", "EGP", true, 1);
        var nile = PartyCopy.Create("C1", "Nile", "النيل", true, true, 1);
        var omar = EmployeeCopy.Create("HQ", "E-1", "Omar", "عمر", "active", null, 1);
        context.AddRange(hq, nile, omar);
        var web = Project.Create(hq, "WEB", new ProjectDetails("Website", "موقع", "C1", "E-1", new DateOnly(2027, 1, 1), null, billing), nile, omar, "ann", Time.GetUtcNow());
        web.AddTask(new TaskDetails("Design", null, null, 80));
        web.AddTask(new TaskDetails("Build", null, null, 80));
        web.Activate(nile, omar, "ann", Time.GetUtcNow());
        var other = Project.Create(hq, "OTHER", new ProjectDetails("Other", null, "C1", "E-1", new DateOnly(2027, 1, 1), null, BillingType.TimeAndMaterials), nile, omar, "ann", Time.GetUtcNow());
        other.AddTask(new TaskDetails("Work", null, null, 80));
        other.Activate(nile, omar, "ann", Time.GetUtcNow());
        context.AddRange(web, other);
        context.Add(Rate.Create(omar, null, new DateOnly(2027, 1, 1), 100m, 300m, "Developer", "ann", Time.GetUtcNow()));
        if (account) context.Add(ProjectSettings.Create("HQ", DayOfWeek.Saturday, 12m, "4101", "VAT14"));
        await context.SaveChangesAsync(Ct);
        return context;
    }

    /// <summary>An approved sheet of the week of 2027-03-01 with the lines (project, task, day offset, hours, billable).</summary>
    private static async Task ApprovedAsync(ProjectsDbContext context, params (string Project, int Task, int Day, decimal Hours, bool Billable)[] lines)
    {
        var opened = (await new OpenTimesheetHandler(Repo<Timesheet>(context), Repo<EmployeeCopy>(context), Repo<Project>(context), Repo<ProjectSettings>(context), Companies(context), new Access("ann"), Time)
            .Handle(new OpenTimesheetCommand("HQ", "E-1", Monday), Ct)).Value;
        await context.SaveChangesAsync(Ct);
        var saved = (await new SaveTimesheetHandler(Repo<Timesheet>(context), Repo<EmployeeCopy>(context), Repo<Project>(context), Repo<ProjectSettings>(context), Companies(context))
            .Handle(new SaveTimesheetCommand("HQ", opened.Id, opened.Version, [.. lines.Select(l => new TimesheetLineInput(l.Project, l.Task, Monday.AddDays(l.Day), l.Hours, null, l.Billable))]), Ct)).Value;
        await context.SaveChangesAsync(Ct);
        MoveTimesheetHandler Move(string user) => new(Repo<Timesheet>(context), Repo<Rate>(context), Repo<EmployeeCopy>(context), Repo<Project>(context), Repo<ProjectSettings>(context), Companies(context), new Access(user), Time, Snap.Of(context, Time));
        var submitted = (await Move("ann").Handle(new MoveTimesheetCommand("HQ", saved.Id, saved.Version, TimesheetStep.Submit, null), Ct)).Value;
        await context.SaveChangesAsync(Ct);
        (await Move("bob").Handle(new MoveTimesheetCommand("HQ", saved.Id, submitted.Version, TimesheetStep.Approve, null), Ct)).IsSuccess.ShouldBeTrue();
        await context.SaveChangesAsync(Ct);
    }

    private static CreateBillingRunHandler Create(ProjectsDbContext c) => new(Repo<BillingRun>(c), Repo<Project>(c), Repo<Timesheet>(c), Repo<Rate>(c), Repo<ProjectCost>(c), Repo<Milestone>(c),
        Repo<ProjectSettings>(c), Companies(c), new Access("ann"), Time);

    private static BillingRunInput March(bool costs = false) => new("web", Monday, new DateOnly(2027, 3, 31), costs, new DateOnly(2027, 4, 1));

    private static async Task<Ardalis.Result.Result<BillingRunDto>> RunAsync(ProjectsDbContext c, BillingRunInput? input = null) =>
        await Create(c).Handle(new CreateBillingRunCommand("hq", input ?? March()), Ct);

    private static IntegrationEnvelope Envelope(string type, object body) =>
        new(Guid.NewGuid(), type, "t", "s", DateTimeOffset.UnixEpoch, "test", "erp-finance", JsonSerializer.SerializeToElement(body, body.GetType(), IntegrationEnvelope.JsonOptions));

    private static async Task SalesPostedAsync(ProjectsDbContext c, SalesPosted e)
    {
        await new SalesPostedHandler(Repo<BillingRun>(c), Time, Snap.Of(c, Time)).HandleAsync(Envelope(ProjectsEvents.SalesPosted, e), Ct);
        await c.SaveChangesAsync(Ct);
    }

    [Fact]
    public async Task HoursAreBilledAtTheBillingRateGroupedByTaskAndOnlyTheBillableOnesOfTheProjectInThePeriod()
    {
        await using var context = await SeededAsync("bill1");
        await ApprovedAsync(context, ("web", 1, 0, 4m, true), ("web", 1, 1, 2m, true), ("web", 2, 1, 3m, true), ("web", 1, 2, 8m, false), ("other", 1, 2, 1m, true));

        var run = await RunAsync(context);

        run.IsSuccess.ShouldBeTrue(string.Join(' ', run.Errors));
        (run.Value.Number, run.Value.Status, run.Value.Reference, run.Value.CustomerCode, run.Value.Net).ShouldBe((1, "draft", "PRJ:WEB:1", "C1", 2700m));
        run.Value.Lines.Select(l => (l.Description, l.Quantity, l.UnitPrice, l.Net)).ToArray().ShouldBe([("Design - Developer", 6m, 300m, 1800m), ("Build - Developer", 3m, 300m, 900m)]);
    }

    [Fact]
    public async Task AnHourIsBilledOnceAndWhatIsAlreadyBilledIsLeftOutOfTheNextRun()
    {
        await using var context = await SeededAsync("bill2");
        await ApprovedAsync(context, ("web", 1, 0, 4m, true));
        (await RunAsync(context)).IsSuccess.ShouldBeTrue();

        var again = await RunAsync(context);

        again.Status.ShouldBe(Ardalis.Result.ResultStatus.Conflict);
        string.Join(' ', again.Errors).ShouldContain("not billed before");

        await ApprovedLaterAsync(context);
        var next = await RunAsync(context, March() with { To = new DateOnly(2027, 3, 31) });
        next.Value.Lines.Select(l => (l.Quantity, l.Net)).ToArray().ShouldBe([(2m, 600m)]);
        next.Value.Number.ShouldBe(2);
    }

    /// <summary>A second sheet, in the next week, with 2 more hours.</summary>
    private static async Task ApprovedLaterAsync(ProjectsDbContext context)
    {
        var next = Monday.AddDays(7);
        var opened = (await new OpenTimesheetHandler(Repo<Timesheet>(context), Repo<EmployeeCopy>(context), Repo<Project>(context), Repo<ProjectSettings>(context), Companies(context), new Access("ann"), Time)
            .Handle(new OpenTimesheetCommand("HQ", "E-1", next), Ct)).Value;
        await context.SaveChangesAsync(Ct);
        var saved = (await new SaveTimesheetHandler(Repo<Timesheet>(context), Repo<EmployeeCopy>(context), Repo<Project>(context), Repo<ProjectSettings>(context), Companies(context))
            .Handle(new SaveTimesheetCommand("HQ", opened.Id, opened.Version, [new TimesheetLineInput("WEB", 1, next, 2m, null, true)]), Ct)).Value;
        await context.SaveChangesAsync(Ct);
        MoveTimesheetHandler Move(string user) => new(Repo<Timesheet>(context), Repo<Rate>(context), Repo<EmployeeCopy>(context), Repo<Project>(context), Repo<ProjectSettings>(context), Companies(context), new Access(user), Time, Snap.Of(context, Time));
        var submitted = (await Move("ann").Handle(new MoveTimesheetCommand("HQ", saved.Id, saved.Version, TimesheetStep.Submit, null), Ct)).Value;
        await context.SaveChangesAsync(Ct);
        await Move("bob").Handle(new MoveTimesheetCommand("HQ", saved.Id, submitted.Version, TimesheetStep.Approve, null), Ct);
        await context.SaveChangesAsync(Ct);
    }

    [Fact]
    public async Task CostsOfThePeriodAreBilledAtCostWhenAskedAndADebitNoteIsLeftOut()
    {
        await using var context = await SeededAsync("bill3");
        await ApprovedAsync(context, ("web", 1, 0, 1m, true));
        context.Add(ProjectCost.Create("HQ", "WEB", CostSource.Claim, "EX-000007", new DateOnly(2027, 3, 10), 130m, 1));
        context.Add(ProjectCost.Create("HQ", "WEB", CostSource.Bill, "BILL-1", new DateOnly(2027, 3, 12), 500m, 1));
        context.Add(ProjectCost.Create("HQ", "WEB", CostSource.Bill, "DN-1", new DateOnly(2027, 3, 13), -50m, 1));
        context.Add(ProjectCost.Create("HQ", "WEB", CostSource.Bill, "BILL-OLD", new DateOnly(2027, 2, 12), 70m, 1));
        await context.SaveChangesAsync(Ct);

        var run = await RunAsync(context, March(costs: true));

        run.Value.Lines.Select(l => (l.Description, l.Net)).ToArray().ShouldBe([("Design - Developer", 300m), ("Expense claim EX-000007", 130m), ("Supplier bill BILL-1", 500m)]);
        run.Value.Net.ShouldBe(930m);
    }

    [Fact]
    public async Task OnlyAProjectThatIsBilledAndSetUpIsBilled()
    {
        await using var noAccount = await SeededAsync("bill4a", account: false);
        await ApprovedAsync(noAccount, ("web", 1, 0, 1m, true));
        string.Join(' ', (await RunAsync(noAccount)).Errors).ShouldContain("revenue account");

        await using var context = await SeededAsync("bill4b");
        (await RunAsync(context, March() with { ProjectCode = "ghost" })).Status.ShouldBe(Ardalis.Result.ResultStatus.NotFound);
        (await RunAsync(context, March() with { From = null })).Status.ShouldBe(Ardalis.Result.ResultStatus.Invalid);
        (await RunAsync(context, March() with { To = new DateOnly(2028, 12, 31) })).Status.ShouldBe(Ardalis.Result.ResultStatus.Invalid);
        string.Join(' ', (await RunAsync(context)).Errors).ShouldContain("not billed before");   // an empty period: nothing to bill
    }

    [Fact]
    public async Task AnInternalProjectIsNeverBilled()
    {
        await using var context = await SeededAsync("bill5");
        var hq = await context.Companies.SingleAsync(Ct);
        var omar = await context.Employees.SingleAsync(Ct);
        var inner = Project.Create(hq, "INNER", new ProjectDetails("Inner", null, null, "E-1", new DateOnly(2027, 1, 1), null, BillingType.Internal), null, omar, "ann", Time.GetUtcNow());
        inner.AddTask(new TaskDetails("Work", null, null, 1));
        inner.Activate(null, omar, "ann", Time.GetUtcNow());
        context.Add(inner);
        await context.SaveChangesAsync(Ct);

        var run = await RunAsync(context, March() with { ProjectCode = "inner" });

        run.Status.ShouldBe(Ardalis.Result.ResultStatus.Conflict);
        string.Join(' ', run.Errors).ShouldContain("never billed");
    }

    [Fact]
    public async Task SendingAsksFinanceForTheDraftWithTheRunsReferenceAndTheSettingsAccountAndTax()
    {
        await using var context = await SeededAsync("bill6");
        await ApprovedAsync(context, ("web", 1, 0, 4m, true));
        var run = (await RunAsync(context)).Value;
        var finance = new FakeFinance();
        SendBillingRunHandler Send() => new(Repo<BillingRun>(context), Repo<Project>(context), Repo<ProjectSettings>(context), finance, Companies(context), new Access("ann"), Time);

        var sent = await Send().Handle(new SendBillingRunCommand("HQ", run.Number, run.Version), Ct);

        sent.IsSuccess.ShouldBeTrue(string.Join(' ', sent.Errors));
        (sent.Value.Status, sent.Value.FinanceDocumentId, sent.Value.SentBy).ShouldBe(("drafted", 101, "ann"));
        var asked = finance.Asked.Single();
        (asked.Company, asked.CustomerCode, asked.Reference, asked.Date).ShouldBe(("HQ", "C1", "PRJ:WEB:1", new DateOnly(2027, 4, 1)));
        asked.Lines.Select(l => (l.Description, l.Quantity, l.UnitPrice, l.RevenueAccount, l.TaxCode)).ToArray().ShouldBe([("Design - Developer", 4m, 300m, "4101", "VAT14")]);
        (await Send().Handle(new SendBillingRunCommand("HQ", run.Number, sent.Value.Version), Ct)).Status.ShouldBe(Ardalis.Result.ResultStatus.Conflict);
    }

    [Fact]
    public async Task AFinanceRefusalOrAnUnreachableFinanceLeavesTheRunADraftToTryAgain()
    {
        await using var context = await SeededAsync("bill7");
        await ApprovedAsync(context, ("web", 1, 0, 4m, true));
        var run = (await RunAsync(context)).Value;
        var finance = new FakeFinance { Fails = new InvoiceRefusedException("there is no such account (4101).") };
        SendBillingRunHandler Send() => new(Repo<BillingRun>(context), Repo<Project>(context), Repo<ProjectSettings>(context), finance, Companies(context), new Access("ann"), Time);

        var refused = await Send().Handle(new SendBillingRunCommand("HQ", run.Number, run.Version), Ct);
        finance.Fails = new FinanceUnavailableException("timeout");
        var down = await Send().Handle(new SendBillingRunCommand("HQ", run.Number, run.Version), Ct);

        refused.Status.ShouldBe(Ardalis.Result.ResultStatus.Conflict);
        string.Join(' ', refused.Errors).ShouldContain("there is no such account");
        down.Status.ShouldBe(Ardalis.Result.ResultStatus.Unavailable);
        context.ChangeTracker.Clear();
        (await context.BillingRuns.AsNoTracking().SingleAsync(Ct)).Status.ShouldBe(RunStatus.Draft);
    }

    [Fact]
    public async Task ADiscardedRunFreesItsHoursAtOnce()
    {
        await using var context = await SeededAsync("bill8");
        await ApprovedAsync(context, ("web", 1, 0, 4m, true));
        var run = (await RunAsync(context)).Value;

        (await new DiscardBillingRunHandler(Repo<BillingRun>(context), Companies(context)).Handle(new DiscardBillingRunCommand("HQ", run.Number, run.Version), Ct)).IsSuccess.ShouldBeTrue();

        (await RunAsync(context)).Value.Net.ShouldBe(1200m);
    }

    [Fact]
    public async Task ThePostedInvoiceMarksTheRunAndCreditNotesThatTakeItAllBackFreeTheLines()
    {
        await using var context = await SeededAsync("bill9");
        await ApprovedAsync(context, ("web", 1, 0, 4m, true));
        var run = (await RunAsync(context)).Value;
        var finance = new FakeFinance();
        await new SendBillingRunHandler(Repo<BillingRun>(context), Repo<Project>(context), Repo<ProjectSettings>(context), finance, Companies(context), new Access("ann"), Time)
            .Handle(new SendBillingRunCommand("HQ", run.Number, run.Version), Ct);
        await context.SaveChangesAsync(Ct);

        await SalesPostedAsync(context, new SalesPosted("hq", "invoice", "INV-2027-000001", 1200m, null, "PRJ:WEB:1"));
        await SalesPostedAsync(context, new SalesPosted("HQ", "invoice", "INV-2027-000001", 1200m, null, "PRJ:WEB:1"));   // the same news again
        await SalesPostedAsync(context, new SalesPosted("HQ", "invoice", "INV-2027-000002", 99m, null, "PO-7"));          // someone else's invoice
        context.ChangeTracker.Clear();
        var invoiced = await context.BillingRuns.AsNoTracking().SingleAsync(Ct);
        (invoiced.Status, invoiced.InvoiceNumber, invoiced.InvoicedNet).ShouldBe((RunStatus.Invoiced, "INV-2027-000001", 1200m));
        (await RunAsync(context)).Status.ShouldBe(Ardalis.Result.ResultStatus.Conflict);   // still held

        await SalesPostedAsync(context, new SalesPosted("HQ", "credit-note", "CN-1", 200m, "INV-2027-000001"));
        await SalesPostedAsync(context, new SalesPosted("HQ", "credit-note", "CN-1", 200m, "INV-2027-000001"));
        context.ChangeTracker.Clear();
        (await context.BillingRuns.AsNoTracking().SingleAsync(Ct)).Status.ShouldBe(RunStatus.Invoiced);
        await SalesPostedAsync(context, new SalesPosted("HQ", "credit-note", "CN-2", 1000m, "INV-2027-000001"));
        context.ChangeTracker.Clear();

        var freed = await context.BillingRuns.AsNoTracking().SingleAsync(Ct);
        (freed.Status, freed.CreditedNet, freed.ReleasedReason).ShouldBe((RunStatus.Released, 1200m, "The invoice was taken back by credit notes."));
        (await context.BillingRuns.AsNoTracking().Include(r => r.Items).SingleAsync(Ct)).Items.ShouldBeEmpty();
        var again = await RunAsync(context);
        again.IsSuccess.ShouldBeTrue();
        (again.Value.Number, again.Value.Net).ShouldBe((2, 1200m));
    }

    [Fact]
    public async Task ADraftInvoiceDeletedInFinanceFreesTheLinesButAPostedOneIsNotTouched()
    {
        await using var context = await SeededAsync("bill10");
        await ApprovedAsync(context, ("web", 1, 0, 4m, true));
        var run = (await RunAsync(context)).Value;
        await new SendBillingRunHandler(Repo<BillingRun>(context), Repo<Project>(context), Repo<ProjectSettings>(context), new FakeFinance(), Companies(context), new Access("ann"), Time)
            .Handle(new SendBillingRunCommand("HQ", run.Number, run.Version), Ct);
        await context.SaveChangesAsync(Ct);
        var removed = Envelope(ProjectsEvents.SalesDraftRemoved, new SalesDraftRemoved("HQ", "PRJ:WEB:1"));

        await new SalesDraftRemovedHandler(Repo<BillingRun>(context), Time).HandleAsync(removed, Ct);
        await context.SaveChangesAsync(Ct);
        context.ChangeTracker.Clear();

        var freed = await context.BillingRuns.AsNoTracking().SingleAsync(Ct);
        (freed.Status, freed.ReleasedReason).ShouldBe((RunStatus.Released, "The draft invoice was deleted in Finance."));
        (await RunAsync(context)).Value.Net.ShouldBe(1200m);
    }

    [Fact]
    public async Task AFixedPriceRunBillsTheMilestonesThatAreDoneOnceEach()
    {
        await using var context = await SeededAsync("bill11", BillingType.FixedPrice);
        var web = await context.Projects.SingleAsync(p => p.Code == "WEB", Ct);
        context.Add(Milestone.Create(web, 1, new MilestoneDetails("Design signed off", null, 5000m, new DateOnly(2027, 4, 1)), "ann", Time.GetUtcNow()));
        context.Add(Milestone.Create(web, 2, new MilestoneDetails("Go live", null, 7000m, new DateOnly(2027, 6, 1)), "ann", Time.GetUtcNow()));
        await context.SaveChangesAsync(Ct);
        var step = new MilestoneStepHandler(Repo<Milestone>(context), Repo<Project>(context), Repo<BillingRun>(context), Companies(context), new Access("sara"), Time);
        var first = await context.Milestones.SingleAsync(m => m.Number == 1, Ct);
        (await step.Handle(new MilestoneStepCommand("HQ", "web", 1, first.Version, MilestoneStep.Done), Ct)).Value.Status.ShouldBe("done");
        await context.SaveChangesAsync(Ct);

        var run = await RunAsync(context, new BillingRunInput("WEB", null, null, false, new DateOnly(2027, 4, 1)));

        run.Value.Lines.Select(l => (l.Description, l.Quantity, l.Net)).ToArray().ShouldBe([("Design signed off", 1m, 5000m)]);
        (await RunAsync(context, new BillingRunInput("WEB", null, null, false, new DateOnly(2027, 4, 1)))).Status.ShouldBe(Ardalis.Result.ResultStatus.Conflict);
        var listed = (await new ListMilestonesHandler(Repo<Milestone>(context), Repo<Project>(context), Repo<BillingRun>(context), Companies(context)).Handle(new ListMilestonesQuery("HQ", "WEB"), Ct)).Value;
        listed.Select(m => (m.Number, m.Status, m.Billed, m.RunNumber)).ToArray().ShouldBe([(1, "done", true, (int?)1), (2, "open", false, (int?)null)]);

        var billed = await context.Milestones.AsNoTracking().SingleAsync(m => m.Number == 1, Ct);
        var reopen = await step.Handle(new MilestoneStepCommand("HQ", "WEB", 1, billed.Version, MilestoneStep.Reopen), Ct);
        reopen.Status.ShouldBe(Ardalis.Result.ResultStatus.Conflict);
        string.Join(' ', reopen.Errors).ShouldContain("billed in run 1");
    }

    [Fact]
    public async Task MilestonesAreNumberedChangedAndDeletedWhileOpenAndOnlyOnAFixedPriceProject()
    {
        await using var context = await SeededAsync("bill12", BillingType.FixedPrice);
        var access = new Access("ann");
        var create = new CreateMilestoneHandler(Repo<Milestone>(context), Repo<Project>(context), Repo<BillingRun>(context), Companies(context), access, Time);

        var one = (await create.Handle(new CreateMilestoneCommand("HQ", "web", new MilestoneInput("Design", null, 100m, new DateOnly(2027, 4, 1))), Ct)).Value;
        await context.SaveChangesAsync(Ct);
        var two = (await create.Handle(new CreateMilestoneCommand("HQ", "WEB", new MilestoneInput("Build", "بناء", 200m, new DateOnly(2027, 5, 1))), Ct)).Value;
        await context.SaveChangesAsync(Ct);

        (one.Number, two.Number, two.NameAr).ShouldBe((1, 2, "بناء"));
        var update = new UpdateMilestoneHandler(Repo<Milestone>(context), Repo<Project>(context), Repo<BillingRun>(context), Companies(context));
        (await update.Handle(new UpdateMilestoneCommand("HQ", "WEB", 1, one.Version, new MilestoneInput("Design phase", null, 150m, new DateOnly(2027, 4, 2))), Ct)).Value.Amount.ShouldBe(150m);
        await context.SaveChangesAsync(Ct);
        (await update.Handle(new UpdateMilestoneCommand("HQ", "WEB", 1, one.Version, new MilestoneInput("x", null, 1m, new DateOnly(2027, 4, 2))), Ct)).Status.ShouldBe(Ardalis.Result.ResultStatus.Conflict);   // stale
        var delete = new DeleteMilestoneHandler(Repo<Milestone>(context), Repo<Project>(context), Repo<BillingRun>(context), Companies(context));
        (await delete.Handle(new DeleteMilestoneCommand("HQ", "WEB", 2, two.Version), Ct)).IsSuccess.ShouldBeTrue();
        await context.SaveChangesAsync(Ct);
        (await create.Handle(new CreateMilestoneCommand("HQ", "WEB", new MilestoneInput("Later", null, 50m, new DateOnly(2027, 6, 1))), Ct)).Value.Number.ShouldBe(2);
        (await create.Handle(new CreateMilestoneCommand("HQ", "GHOST", new MilestoneInput("x", null, 1m, new DateOnly(2027, 6, 1))), Ct)).Status.ShouldBe(Ardalis.Result.ResultStatus.NotFound);
    }
}
