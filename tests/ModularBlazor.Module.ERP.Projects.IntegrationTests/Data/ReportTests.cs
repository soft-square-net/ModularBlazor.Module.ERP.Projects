using System.Text.Json;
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
using ModularBlazor.Module.ERP.Projects.UseCases.Costs;
using ModularBlazor.Module.ERP.Projects.UseCases.Reports;
using ModularBlazor.Module.ERP.Projects.UseCases.Timesheets;

namespace ModularBlazor.Module.ERP.Projects.IntegrationTests.Data;

/// <summary>The reports, the project event for Reporting and its replay, through the handlers on a real PostgreSQL.</summary>
public sealed class ReportTests(PostgreSqlDatabase database) : IClassFixture<PostgreSqlDatabase>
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

    private sealed class FakeFinance : IInvoiceDrafts
    {
        public Task<InvoiceDraftResult> CreateAsync(InvoiceDraft draft, CancellationToken ct) => Task.FromResult(new InvoiceDraftResult(101));
    }

    private static readonly Clock Time = new();
    private static readonly DateOnly Monday = new(2027, 3, 1);

    private static EfRepository<T> Repo<T>(ProjectsDbContext c) where T : class, IAggregateRoot => new(c);

    private static CompanyDirectory Companies(ProjectsDbContext c) => new(Repo<CompanyCopy>(c), new NoCompanies());

    /// <summary>WEB (two tasks of 80 hours) and OTHER (one task of 1 hour), both active, one person at cost 100 and billing 300.</summary>
    private async Task<ProjectsDbContext> SeededAsync(string tenant)
    {
        var context = database.For(tenant);
        var hq = CompanyCopy.Create("HQ", "Nile Press", "دار النيل", "EGP", true, 1);
        var nile = PartyCopy.Create("C1", "Nile", "النيل", true, true, 1);
        var omar = EmployeeCopy.Create("HQ", "E-1", "Omar", "عمر", "active", null, 1);
        context.AddRange(hq, nile, omar);
        var web = Project.Create(hq, "WEB", new ProjectDetails("Website", "موقع", "C1", "E-1", new DateOnly(2027, 1, 1), null, BillingType.TimeAndMaterials), nile, omar, "ann", Time.GetUtcNow());
        web.AddTask(new TaskDetails("Design", "تصميم", null, 80));
        web.AddTask(new TaskDetails("Build", "بناء", null, 80));
        web.Activate(nile, omar, "ann", Time.GetUtcNow());
        var other = Project.Create(hq, "OTHER", new ProjectDetails("Other", "آخر", "C1", "E-1", new DateOnly(2027, 1, 1), null, BillingType.TimeAndMaterials), nile, omar, "ann", Time.GetUtcNow());
        other.AddTask(new TaskDetails("Work", "عمل", null, 1));
        other.Activate(nile, omar, "ann", Time.GetUtcNow());
        context.AddRange(web, other);
        context.Add(Rate.Create(omar, null, new DateOnly(2027, 1, 1), 100m, 300m, "Developer", "ann", Time.GetUtcNow()));
        context.Add(ProjectSettings.Create("HQ", DayOfWeek.Saturday, 12m, "4101", "VAT14"));
        await context.SaveChangesAsync(Ct);
        return context;
    }

    /// <summary>E-1's week of 2027-03-01: WEB 4 h Monday (billable) and 3 h Tuesday (not), OTHER 2 h Tuesday (billable), approved by someone else. Events go to <paramref name="events"/>.</summary>
    private static async Task ApprovedAsync(ProjectsDbContext context, RecordingEvents events)
    {
        var opened = (await new OpenTimesheetHandler(Repo<Timesheet>(context), Repo<EmployeeCopy>(context), Repo<Project>(context), Repo<ProjectSettings>(context), Companies(context), new Access("ann"), Time)
            .Handle(new OpenTimesheetCommand("HQ", "E-1", Monday), Ct)).Value;
        await context.SaveChangesAsync(Ct);
        var saved = (await new SaveTimesheetHandler(Repo<Timesheet>(context), Repo<EmployeeCopy>(context), Repo<Project>(context), Repo<ProjectSettings>(context), Companies(context))
            .Handle(new SaveTimesheetCommand("HQ", opened.Id, opened.Version, [new("web", 1, Monday, 4m, null, true), new("web", 1, Monday.AddDays(1), 3m, null, false), new("other", 1, Monday.AddDays(1), 2m, null, true)]), Ct)).Value;
        await context.SaveChangesAsync(Ct);
        MoveTimesheetHandler Move(string user) => new(Repo<Timesheet>(context), Repo<Rate>(context), Repo<EmployeeCopy>(context), Repo<Project>(context), Repo<ProjectSettings>(context), Companies(context), new Access(user), Time, Snap.Of(context, Time, events));
        var submitted = (await Move("ann").Handle(new MoveTimesheetCommand("HQ", saved.Id, saved.Version, TimesheetStep.Submit, null), Ct)).Value;
        await context.SaveChangesAsync(Ct);
        (await Move("bob").Handle(new MoveTimesheetCommand("HQ", saved.Id, submitted.Version, TimesheetStep.Approve, null), Ct)).IsSuccess.ShouldBeTrue();
        await context.SaveChangesAsync(Ct);
    }

    private static IntegrationEnvelope Envelope(string type, object body) =>
        new(Guid.NewGuid(), type, "t", "s", DateTimeOffset.UnixEpoch, "test", "erp-x", JsonSerializer.SerializeToElement(body, body.GetType(), IntegrationEnvelope.JsonOptions));

    private static async Task ClaimAsync(ProjectsDbContext c, RecordingEvents events, ClaimPosted claim)
    {
        await new ClaimPostedHandler(Repo<ProjectCost>(c), Snap.Of(c, Time, events)).HandleAsync(Envelope(ProjectsEvents.ClaimPosted, claim), Ct);
        await c.SaveChangesAsync(Ct);
    }

    private static async Task BillAsync(ProjectsDbContext c, RecordingEvents events, PurchasePosted bill)
    {
        await new PurchasePostedHandler(Repo<ProjectCost>(c), Snap.Of(c, Time, events)).HandleAsync(Envelope(ProjectsEvents.PurchasePosted, bill), Ct);
        await c.SaveChangesAsync(Ct);
    }

    private static async Task SalesPostedAsync(ProjectsDbContext c, RecordingEvents events, SalesPosted e)
    {
        await new SalesPostedHandler(Repo<BillingRun>(c), Time, Snap.Of(c, Time, events)).HandleAsync(Envelope(ProjectsEvents.SalesPosted, e), Ct);
        await c.SaveChangesAsync(Ct);
    }

    /// <summary>The week's hours, a claim of 100 and a bill of 500 on WEB, a run of the 4 billable hours (1200) sent and its invoice posted (dated 2027-04-01).</summary>
    private async Task<(ProjectsDbContext Context, RecordingEvents Events)> BilledAsync(string tenant)
    {
        var context = await SeededAsync(tenant);
        var events = new RecordingEvents();
        await ApprovedAsync(context, events);
        await ClaimAsync(context, events, new ClaimPosted("HQ", 1, "EX-1", new DateOnly(2027, 3, 2), 1, [new("WEB", 100m)]));
        await BillAsync(context, events, new PurchasePosted("HQ", "bill", "BILL-1", new DateOnly(2027, 3, 3), [new("WEB", 500m)]));
        var run = (await new CreateBillingRunHandler(Repo<BillingRun>(context), Repo<Project>(context), Repo<Timesheet>(context), Repo<Rate>(context), Repo<ProjectCost>(context), Repo<Milestone>(context),
            Repo<ProjectSettings>(context), Companies(context), new Access("ann"), Time).Handle(new CreateBillingRunCommand("hq", new BillingRunInput("web", Monday, new DateOnly(2027, 3, 31), false, new DateOnly(2027, 4, 1))), Ct)).Value;
        (await new SendBillingRunHandler(Repo<BillingRun>(context), Repo<Project>(context), Repo<ProjectSettings>(context), new FakeFinance(), Companies(context), new Access("ann"), Time)
            .Handle(new SendBillingRunCommand("hq", run.Number, run.Version), Ct)).IsSuccess.ShouldBeTrue();
        await context.SaveChangesAsync(Ct);
        await SalesPostedAsync(context, events, new SalesPosted("HQ", "invoice", "INV-1", 1200m, null, "PRJ:WEB:1"));
        return (context, events);
    }

    private static GetProjectMarginHandler Margin(ProjectsDbContext c) =>
        new(Repo<Project>(c), Repo<Timesheet>(c), Repo<ProjectCost>(c), Repo<BillingRun>(c), Companies(c), Time);

    [Fact]
    public async Task TheMarginOfAProjectIsWhatWasBilledLessHoursAtCostClaimsAndBills()
    {
        var (context, _) = await BilledAsync("rep1");
        await using var _c = context;

        var report = await Margin(context).Handle(new GetProjectMarginQuery("hq", new DateOnly(2027, 1, 1), new DateOnly(2027, 12, 31)), Ct);

        report.IsSuccess.ShouldBeTrue(string.Join(' ', report.Errors));
        var web = report.Value.Rows.Single(r => r.ProjectCode == "WEB");
        (web.NameEn, web.Status, web.BudgetHours, web.BookedHours, web.BillableHours, web.BilledHours).ShouldBe(("Website", "active", 160m, 7m, 4m, 4m));
        (web.Labour, web.Expenses, web.Purchases, web.Cost, web.Billed, web.Margin, web.MarginPercent).ShouldBe((700m, 100m, 500m, 1300m, 1200m, -100m, -8.33m));
        var other = report.Value.Rows.Single(r => r.ProjectCode == "OTHER");
        (other.BookedHours, other.Cost, other.Billed, other.Margin, other.MarginPercent).ShouldBe((2m, 200m, 0m, -200m, null));
        (report.Value.Currency, report.Value.Cost, report.Value.Billed, report.Value.Margin).ShouldBe(("EGP", 1500m, 1200m, -300m));
    }

    [Fact]
    public async Task ThePeriodDecidesWhatCountsAndAnInvoiceCountsInTheMonthOfItsDate()
    {
        var (context, _) = await BilledAsync("rep2");
        await using var _c = context;

        var march = (await Margin(context).Handle(new GetProjectMarginQuery("HQ", new DateOnly(2027, 3, 1), new DateOnly(2027, 3, 31)), Ct)).Value;
        var april = (await Margin(context).Handle(new GetProjectMarginQuery("HQ", new DateOnly(2027, 4, 1), new DateOnly(2027, 4, 30)), Ct)).Value;
        var later = (await Margin(context).Handle(new GetProjectMarginQuery("HQ", new DateOnly(2027, 3, 2), new DateOnly(2027, 3, 31)), Ct)).Value;

        march.Rows.Single(r => r.ProjectCode == "WEB").Billed.ShouldBe(0m);       // invoiced on 1 April
        april.Rows.Single().Billed.ShouldBe(1200m);                                 // and nothing else happened in April
        later.Rows.Single(r => r.ProjectCode == "WEB").BookedHours.ShouldBe(3m);    // Monday's 4 hours are before the period
    }

    [Fact]
    public async Task ACreditNoteTakesItsNetOffWhatWasBilled()
    {
        var (context, events) = await BilledAsync("rep3");
        await using var _c = context;
        await SalesPostedAsync(context, events, new SalesPosted("HQ", "credit-note", "CN-1", 200m, "INV-1"));

        var report = (await Margin(context).Handle(new GetProjectMarginQuery("HQ", new DateOnly(2027, 1, 1), new DateOnly(2027, 12, 31)), Ct)).Value;

        report.Rows.Single(r => r.ProjectCode == "WEB").Billed.ShouldBe(1000m);
        events.Projects.Last(p => p.ProjectCode == "WEB").Months.Single(m => m.Month == 4).Billed.ShouldBe(1000m);
    }

    [Fact]
    public async Task AnInvalidPeriodIsRefusedAndAnUnknownCompanyIsNotFound()
    {
        await using var context = await SeededAsync("rep4");

        (await Margin(context).Handle(new GetProjectMarginQuery("HQ", new DateOnly(2027, 3, 31), new DateOnly(2027, 3, 1)), Ct)).Status.ShouldBe(Ardalis.Result.ResultStatus.Invalid);
        (await Margin(context).Handle(new GetProjectMarginQuery("HQ", new DateOnly(2026, 1, 1), new DateOnly(2027, 12, 31)), Ct)).Status.ShouldBe(Ardalis.Result.ResultStatus.Invalid);
        (await Margin(context).Handle(new GetProjectMarginQuery("NOPE", null, null), Ct)).Status.ShouldBe(Ardalis.Result.ResultStatus.NotFound);
    }

    [Fact]
    public async Task ATaskAndAProjectOverTheirBudgetAreListedAndOthersAreNot()
    {
        await using var context = await SeededAsync("rep5");
        await ApprovedAsync(context, new RecordingEvents());

        var report = await new GetOverrunsHandler(Repo<Project>(context), Repo<Timesheet>(context), Companies(context)).Handle(new GetOverrunsQuery("HQ"), Ct);

        report.Value.Rows.Select(r => (r.ProjectCode, r.TaskNumber, r.BudgetHours, r.BookedHours, r.OverHours, r.OverPercent)).ToArray()
            .ShouldBe([("OTHER", (int?)null, 1m, 2m, 1m, 100m), ("OTHER", 1, 1m, 2m, 1m, 100m)]);
    }

    [Fact]
    public async Task TheHoursOfEachPersonByWeekCanBeNarrowedToOneProject()
    {
        await using var context = await SeededAsync("rep6");
        await ApprovedAsync(context, new RecordingEvents());
        var handler = new GetPeopleHoursHandler(Repo<Timesheet>(context), Repo<EmployeeCopy>(context), Companies(context), Time);

        var all = (await handler.Handle(new GetPeopleHoursQuery("HQ", new DateOnly(2027, 1, 1), new DateOnly(2027, 12, 31), null), Ct)).Value;
        var web = (await handler.Handle(new GetPeopleHoursQuery("HQ", new DateOnly(2027, 1, 1), new DateOnly(2027, 12, 31), "web"), Ct)).Value;

        all.Rows.Select(r => (r.EmployeeNumber, r.NameEn, r.WeekStart, r.Hours, r.BillableHours)).ToArray().ShouldBe([("E-1", "Omar", new DateOnly(2027, 2, 27), 9m, 6m)]);
        (web.ProjectCode, web.Hours, web.BillableHours).ShouldBe(("WEB", 7m, 4m));
    }

    [Fact]
    public async Task TheExportsAreWorkbooksInEnglishOrArabic()
    {
        var (context, _) = await BilledAsync("rep7");
        await using var _c = context;
        var sender = Substitute.For<Mediator.ISender>();
        var report = (await Margin(context).Handle(new GetProjectMarginQuery("HQ", new DateOnly(2027, 1, 1), new DateOnly(2027, 12, 31)), Ct)).Value;
        sender.Send(Arg.Any<GetProjectMarginQuery>(), Arg.Any<CancellationToken>()).Returns(Ardalis.Result.Result<ProjectMarginDto>.Success(report));

        var english = (await new ExportMarginHandler(sender).Handle(new ExportMarginQuery("HQ", null, null, false), Ct)).Value;
        var arabic = (await new ExportMarginHandler(sender).Handle(new ExportMarginQuery("HQ", null, null, true), Ct)).Value;

        english.FileName.ShouldBe("project-margin-HQ-20270101-20271231.xlsx");
        System.Text.Encoding.UTF8.GetString(Unzipped(english.Content, "xl/worksheets/sheet1.xml")).ShouldContain("Project margin");
        var ar = System.Text.Encoding.UTF8.GetString(Unzipped(arabic.Content, "xl/worksheets/sheet1.xml"));
        ar.ShouldContain("هامش المشاريع");
        ar.ShouldContain("موقع");
        System.Text.Encoding.UTF8.GetString(Unzipped(arabic.Content, "xl/worksheets/sheet1.xml")).ShouldContain("1200");
    }

    private static byte[] Unzipped(byte[] zip, string entry)
    {
        using var archive = new System.IO.Compression.ZipArchive(new MemoryStream(zip));
        using var stream = archive.GetEntry(entry)!.Open();
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }

    [Fact]
    public async Task ApprovingASheetSendsEachProjectItTouchedWithItsMonthsBeforeTheSave()
    {
        await using var context = await SeededAsync("rep8");
        var events = new RecordingEvents();

        await ApprovedAsync(context, events);

        events.Projects.Select(p => p.ProjectCode).Order().ToArray().ShouldBe(["OTHER", "WEB"]);
        var web = events.Projects.Single(p => p.ProjectCode == "WEB");
        (web.CompanyCode, web.NameEn, web.Status, web.BillingType, web.Currency, web.Version).ShouldBe(("HQ", "Website", "active", "time-and-materials", "EGP", Time.GetUtcNow().UtcTicks));
        web.Months.ShouldBe([new ProjectMonth(2027, 3, 700m, 0m)]);
        events.Projects.Single(p => p.ProjectCode == "OTHER").Months.ShouldBe([new ProjectMonth(2027, 3, 200m, 0m)]);
        events.Sent.Select(s => s.Subject).ShouldContain("project-changed:HQ:WEB");
    }

    [Fact]
    public async Task AClaimAndABillAddToTheMonthAndAClaimForNoProjectOfOursSendsNothing()
    {
        await using var context = await SeededAsync("rep9");
        var events = new RecordingEvents();
        await ApprovedAsync(context, events);
        events.Sent.Clear();

        await ClaimAsync(context, events, new ClaimPosted("HQ", 1, "EX-1", new DateOnly(2027, 3, 2), 1, [new("WEB", 100m), new("NOT-OURS", 5m)]));

        events.Projects.Select(p => p.ProjectCode).ShouldBe(["WEB"]);
        events.Projects.Single().Months.ShouldBe([new ProjectMonth(2027, 3, 800m, 0m)]);

        await ClaimAsync(context, events, new ClaimPosted("HQ", 1, "EX-1", new DateOnly(2027, 4, 2), 2, [new("WEB", 60m)]));   // the claim, corrected: a later date, less
        events.Projects.Last().Months.ShouldBe([new ProjectMonth(2027, 3, 700m, 0m), new ProjectMonth(2027, 4, 60m, 0m)]);

        await ClaimAsync(context, events, new ClaimPosted("HQ", 1, "EX-1", new DateOnly(2027, 4, 2), 3, []));                  // and now it names no project
        events.Projects.Last().Months.ShouldBe([new ProjectMonth(2027, 3, 700m, 0m)]);
    }

    [Fact]
    public async Task ThePostedInvoiceAndTheCreditNotesThatFreeItAreSentAsBilledAndNotBilled()
    {
        var (context, events) = await BilledAsync("rep10");
        await using var _c = context;
        events.Projects.Last(p => p.ProjectCode == "WEB").Months.ShouldBe([new ProjectMonth(2027, 3, 1300m, 0m), new ProjectMonth(2027, 4, 0m, 1200m)]);

        await SalesPostedAsync(context, events, new SalesPosted("HQ", "credit-note", "CN-1", 1200m, "INV-1"));   // takes it all back: the run is released

        events.Projects.Last(p => p.ProjectCode == "WEB").Months.ShouldBe([new ProjectMonth(2027, 3, 1300m, 0m)]);
    }

    [Fact]
    public async Task TheReplaySendsEveryProjectAgainAndChangesNothing()
    {
        var (context, _) = await BilledAsync("rep11");
        await using var _c = context;
        var events = new RecordingEvents();

        var done = await new ReplayHandler(Repo<Project>(context), Repo<ProjectCost>(context), Snap.Of(context, Time, events), Companies(context)).Handle(new ReplayCommand("hq"), Ct);

        (done.Value.Company, done.Value.Projects).ShouldBe(("HQ", 2));
        events.Projects.Select(p => p.ProjectCode).ShouldBe(["OTHER", "WEB"]);
        events.Projects.Single(p => p.ProjectCode == "WEB").Months.ShouldBe([new ProjectMonth(2027, 3, 1300m, 0m), new ProjectMonth(2027, 4, 0m, 1200m)]);
        (await new ReplayHandler(Repo<Project>(context), Repo<ProjectCost>(context), Snap.Of(context, Time, events), Companies(context)).Handle(new ReplayCommand("NOPE"), Ct)).Status.ShouldBe(Ardalis.Result.ResultStatus.NotFound);
    }
}
