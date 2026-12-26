using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using soft.square.net.WebApi.Contracts.Messaging;
using soft.square.net.WebApi.Contracts.Security;
using soft.square.net.WebApi.Data;
using ModularBlazor.Module.ERP.Projects.Core;
using ModularBlazor.Module.ERP.Projects.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Projects.Core.EmployeeAggregate;
using ModularBlazor.Module.ERP.Projects.Core.PartyAggregate;
using ModularBlazor.Module.ERP.Projects.Core.ProjectAggregate;
using ModularBlazor.Module.ERP.Projects.Core.RateAggregate;
using ModularBlazor.Module.ERP.Projects.Core.SettingsAggregate;
using ModularBlazor.Module.ERP.Projects.Core.TimesheetAggregate;
using ModularBlazor.Module.ERP.Projects.Infrastructure.Data;
using ModularBlazor.Module.ERP.Projects.UseCases;
using ModularBlazor.Module.ERP.Projects.UseCases.Companies;
using ModularBlazor.Module.ERP.Projects.UseCases.Rates;
using ModularBlazor.Module.ERP.Projects.UseCases.Settings;
using ModularBlazor.Module.ERP.Projects.UseCases.Timesheets;

namespace ModularBlazor.Module.ERP.Projects.IntegrationTests.Data;

/// <summary>Timesheets and settings through the handlers, on a real PostgreSQL built by the module's migrations.</summary>
public sealed class TimesheetTests(PostgreSqlDatabase database) : IClassFixture<PostgreSqlDatabase>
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

    private sealed class Events : IIntegrationEvents
    {
        public List<(string Type, object Data, string Subject)> Sent { get; } = [];

        public IntegrationEnvelope Publish(string type, object data, string subject, string? unitPath = null, string? orgId = null)
        {
            Sent.Add((type, data, subject));
            return new IntegrationEnvelope(Guid.NewGuid(), type, "t", subject, DateTimeOffset.UnixEpoch, "x", "erp-projects", JsonSerializer.SerializeToElement(data, IntegrationEnvelope.JsonOptions));
        }
    }

    private static readonly Clock Time = new();
    private static readonly DateOnly Monday = new(2027, 3, 1); // its week, Saturday to Friday, starts 2027-02-27

    private static EfRepository<T> Repo<T>(ProjectsDbContext c) where T : class, IAggregateRoot => new(c);

    private static CompanyDirectory Companies(ProjectsDbContext c) => new(Repo<CompanyCopy>(c), new NoCompanies());

    /// <summary>Two people, an active project WEB (task 1) and a rate for the first person.</summary>
    private async Task<ProjectsDbContext> SeededAsync(string tenant)
    {
        var context = database.For(tenant);
        var hq = CompanyCopy.Create("HQ", "Nile Press", "دار النيل", "EGP", true, 1);
        var nile = PartyCopy.Create("C1", "Nile", "النيل", true, true, 1);
        var omar = EmployeeCopy.Create("HQ", "E-1", "Omar", "عمر", "active", null, 1);
        context.AddRange(hq, nile, omar, EmployeeCopy.Create("HQ", "E-2", "Mona", "منى", "active", null, 1));
        var web = Project.Create(hq, "WEB", new ProjectDetails("Website", null, "C1", "E-1", new DateOnly(2027, 1, 1), null, BillingType.TimeAndMaterials), nile, omar, "ann", Time.GetUtcNow());
        web.AddTask(new TaskDetails("Design", null, null, 80));
        web.Activate(nile, omar, "ann", Time.GetUtcNow());
        context.Add(web);
        context.Add(Rate.Create(omar, null, new DateOnly(2027, 1, 1), 100m, 300m, null, "ann", Time.GetUtcNow()));
        await context.SaveChangesAsync(Ct);
        return context;
    }

    private static OpenTimesheetHandler Open(ProjectsDbContext c) =>
        new(Repo<Timesheet>(c), Repo<EmployeeCopy>(c), Repo<Project>(c), Repo<ProjectSettings>(c), Companies(c), new Access("ann"), Time);

    private static SaveTimesheetHandler Save(ProjectsDbContext c) => new(Repo<Timesheet>(c), Repo<EmployeeCopy>(c), Repo<Project>(c), Repo<ProjectSettings>(c), Companies(c));

    private static MoveTimesheetHandler Move(ProjectsDbContext c, string user) =>
        new(Repo<Timesheet>(c), Repo<Rate>(c), Repo<EmployeeCopy>(c), Repo<Project>(c), Repo<ProjectSettings>(c), Companies(c), new Access(user), Time, Snap.Of(c, Time));

    private static TimesheetLineInput Line(int dayOffset = 0, decimal hours = 4) => new("web", 1, Monday.AddDays(dayOffset), hours, "work", true);

    private static async Task<TimesheetDto> DraftAsync(ProjectsDbContext c, params TimesheetLineInput[] lines)
    {
        var opened = await Open(c).Handle(new OpenTimesheetCommand("hq", "e-1", Monday), Ct);
        opened.IsSuccess.ShouldBeTrue(string.Join(";", opened.Errors));
        await c.SaveChangesAsync(Ct);
        if (lines.Length == 0) return opened.Value;
        var saved = await Save(c).Handle(new SaveTimesheetCommand("HQ", opened.Value.Id, opened.Value.Version, lines), Ct);
        saved.IsSuccess.ShouldBeTrue(string.Join(";", saved.Errors));
        await c.SaveChangesAsync(Ct);
        return saved.Value;
    }

    private static async Task<TimesheetDto> StepAsync(ProjectsDbContext c, string user, TimesheetDto sheet, TimesheetStep step, string? reason = null)
    {
        var done = await Move(c, user).Handle(new MoveTimesheetCommand("HQ", sheet.Id, sheet.Version, step, reason), Ct);
        done.IsSuccess.ShouldBeTrue(string.Join(";", done.Errors));
        await c.SaveChangesAsync(Ct);
        return done.Value;
    }

    [Fact]
    public async Task OpeningAWeekMakesOneDraftAndOpeningItAgainReturnsTheSame()
    {
        await using var context = await SeededAsync("ts1");

        var first = await DraftAsync(context);
        var again = await DraftAsync(context);

        (first.Status, first.WeekStart, first.WeekEnd, first.EmployeeNameEn, first.CreatedBy).ShouldBe(("draft", new DateOnly(2027, 2, 27), new DateOnly(2027, 3, 5), "Omar", "ann"));
        again.Id.ShouldBe(first.Id);
        (await context.Timesheets.CountAsync(Ct)).ShouldBe(1);
    }

    [Fact]
    public async Task LinesAreSavedWithTheWholeWeekAndReadBackInOrder()
    {
        await using var context = await SeededAsync("ts2");

        var sheet = await DraftAsync(context, Line(), Line(2, 3.5m));
        var read = await new GetTimesheetHandler(Repo<Timesheet>(context), Repo<EmployeeCopy>(context), Repo<Project>(context), Repo<ProjectSettings>(context), Companies(context))
            .Handle(new GetTimesheetQuery("HQ", sheet.Id), Ct);

        read.Value.TotalHours.ShouldBe(7.5m);
        read.Value.Lines.Select(l => (l.LineNumber, l.ProjectCode, l.Hours, l.Billable)).ShouldBe([(1, "WEB", 4m, true), (2, "WEB", 3.5m, true)]);

        var replaced = await Save(context).Handle(new SaveTimesheetCommand("HQ", sheet.Id, sheet.Version, [Line(1, 2)]), Ct);
        await context.SaveChangesAsync(Ct);
        replaced.Value.Lines.Count.ShouldBe(1);
        (await context.Timesheets.Include(t => t.Lines).SingleAsync(Ct)).Lines.Count.ShouldBe(1);
    }

    [Fact]
    public async Task AStaleVersionIsAConflictAndABrokenRuleIsRefusedWithItsReason()
    {
        await using var context = await SeededAsync("ts3");
        var sheet = await DraftAsync(context, Line());

        var stale = await Save(context).Handle(new SaveTimesheetCommand("HQ", sheet.Id, sheet.Version - 1, [Line()]), Ct);
        stale.Status.ShouldBe(Ardalis.Result.ResultStatus.Conflict);
        await Should.ThrowAsync<DomainException>(async () => await Save(context).Handle(new SaveTimesheetCommand("HQ", sheet.Id, sheet.Version, [Line(hours: 13)]), Ct));
    }

    [Fact]
    public async Task TheFullRoundSubmitApproveByAnotherPersonThenTheCostEntryAndFinancesAnswer()
    {
        await using var context = await SeededAsync("ts4");
        var sheet = await DraftAsync(context, Line(hours: 4), Line(1, 2));

        sheet = await StepAsync(context, "ann", sheet, TimesheetStep.Submit);
        sheet.Status.ShouldBe("submitted");
        await Should.ThrowAsync<DomainException>(async () => await Move(context, "ann").Handle(new MoveTimesheetCommand("HQ", sheet.Id, sheet.Version, TimesheetStep.Approve), Ct));
        sheet = await StepAsync(context, "bob", sheet, TimesheetStep.Approve);
        (sheet.Status, sheet.DecidedBy, sheet.LedgerStatus).ShouldBe(("approved", "bob", "none"));
        (await context.Timesheets.Include(t => t.Lines).SingleAsync(Ct)).TotalCost.ShouldBe(600m);

        var events = new Events();
        var send = new SendTimesheetToLedgerHandler(Repo<Timesheet>(context), Repo<EmployeeCopy>(context), Repo<Project>(context), Repo<ProjectSettings>(context), Companies(context), events);
        var sent = await send.Handle(new SendTimesheetToLedgerCommand("HQ", sheet.Id, sheet.Version), Ct);
        await context.SaveChangesAsync(Ct);
        sent.Value.LedgerStatus.ShouldBe("pending");
        var request = events.Sent.Single();
        request.Type.ShouldBe("erp-projects.posting-requested.v1");
        var posting = (PostingRequested)request.Data;
        (posting.Document.DocumentType, posting.Document.DocumentId, posting.Document.Version, posting.Currency, posting.Date).ShouldBe(("timesheet-cost", "HQ:E-1:2027-02-27", 1, "EGP", new DateOnly(2027, 3, 3)));
        posting.Lines.Select(l => (l.Role, l.Amount, l.CostCentre)).ShouldBe([("project-cost", 600m, "WEB"), ("labour-applied", 600m, (string?)null)]);
        (await send.Handle(new SendTimesheetToLedgerCommand("HQ", sent.Value.Id, sent.Value.Version), Ct)).Status.ShouldBe(Ardalis.Result.ResultStatus.Conflict);

        await AnswerAsync(context, ProjectsEvents.EntryPosted, new EntryPosted(posting.Document, "HQ", "JE-77", posting.Date), new EntryPostedHandler(Repo<Timesheet>(context)));
        var booked = await context.Timesheets.AsNoTracking().SingleAsync(Ct);
        (booked.LedgerStatus, booked.LedgerEntry).ShouldBe((LedgerStatus.Posted, "JE-77"));
    }

    private static async Task AnswerAsync(ProjectsDbContext context, string type, object answer, IIntegrationEventHandler handler)
    {
        await handler.HandleAsync(new IntegrationEnvelope(Guid.NewGuid(), type, "t", "answer", DateTimeOffset.UnixEpoch, "x", "erp-finance", JsonSerializer.SerializeToElement(answer, IntegrationEnvelope.JsonOptions)), Ct);
        await context.SaveChangesAsync(Ct);
    }

    [Fact]
    public async Task FinanceRefusingShowsTheReasonAndTheEntryCanBeSentAgainAndAnotherModulesAnswerIsIgnored()
    {
        await using var context = await SeededAsync("ts5");
        var sheet = await DraftAsync(context, Line());
        sheet = await StepAsync(context, "ann", sheet, TimesheetStep.Submit);
        sheet = await StepAsync(context, "bob", sheet, TimesheetStep.Approve);
        var events = new Events();
        var send = new SendTimesheetToLedgerHandler(Repo<Timesheet>(context), Repo<EmployeeCopy>(context), Repo<Project>(context), Repo<ProjectSettings>(context), Companies(context), events);
        await send.Handle(new SendTimesheetToLedgerCommand("HQ", sheet.Id, sheet.Version), Ct);
        await context.SaveChangesAsync(Ct);
        var document = ((PostingRequested)events.Sent[0].Data).Document;

        var other = document with { SourceModule = "erp-manufacturing" };
        await AnswerAsync(context, ProjectsEvents.PostingRejected, new PostingRejected(other, "HQ", "x", "not ours"), new PostingRejectedHandler(Repo<Timesheet>(context)));
        (await context.Timesheets.AsNoTracking().SingleAsync(Ct)).LedgerStatus.ShouldBe(LedgerStatus.Pending);

        await AnswerAsync(context, ProjectsEvents.PostingRejected, new PostingRejected(document, "HQ", "missing-rule", "There is no posting rule"), new PostingRejectedHandler(Repo<Timesheet>(context)));
        var refused = await context.Timesheets.AsNoTracking().SingleAsync(Ct);
        (refused.LedgerStatus, refused.LedgerCode, refused.LedgerReason).ShouldBe((LedgerStatus.Rejected, "missing-rule", "There is no posting rule"));

        var again = await send.Handle(new SendTimesheetToLedgerCommand("HQ", refused.Id, refused.Version), Ct);
        await context.SaveChangesAsync(Ct);
        again.IsSuccess.ShouldBeTrue();
        ((PostingRequested)events.Sent[1].Data).Document.Version.ShouldBe(2);
    }

    [Fact]
    public async Task RejectingNeedsAReasonAndAReopenedSheetCanBeCorrectedAndSubmittedAgain()
    {
        await using var context = await SeededAsync("ts6");
        var sheet = await DraftAsync(context, Line());
        sheet = await StepAsync(context, "ann", sheet, TimesheetStep.Submit);

        await Should.ThrowAsync<DomainException>(async () => await Move(context, "bob").Handle(new MoveTimesheetCommand("HQ", sheet.Id, sheet.Version, TimesheetStep.Reject, " "), Ct));
        sheet = await StepAsync(context, "bob", sheet, TimesheetStep.Reject, "Wrong day");
        (sheet.Status, sheet.RejectedReason).ShouldBe(("rejected", "Wrong day"));
        sheet = await StepAsync(context, "ann", sheet, TimesheetStep.Reopen);
        sheet.Status.ShouldBe("draft");
    }

    [Fact]
    public async Task ADayWithNoCostRateRefusesTheApprovalAndOnlyADraftIsDeleted()
    {
        await using var context = await SeededAsync("ts7");
        context.Rates.RemoveRange(context.Rates);
        await context.SaveChangesAsync(Ct);
        var sheet = await DraftAsync(context, Line());
        sheet = await StepAsync(context, "ann", sheet, TimesheetStep.Submit);

        var refused = await Should.ThrowAsync<DomainException>(async () => await Move(context, "bob").Handle(new MoveTimesheetCommand("HQ", sheet.Id, sheet.Version, TimesheetStep.Approve), Ct));
        refused.Message.ShouldContain("no cost rate");
        var delete = new DeleteTimesheetHandler(Repo<Timesheet>(context));
        await Should.ThrowAsync<DomainException>(async () => await delete.Handle(new DeleteTimesheetCommand("HQ", sheet.Id), Ct));
    }

    [Fact]
    public async Task ADraftIsDeletedAndTheListFiltersByPersonAndStatus()
    {
        await using var context = await SeededAsync("ts8");
        var sheet = await DraftAsync(context, Line());
        var list = new ListTimesheetsHandler(Repo<Timesheet>(context), Repo<EmployeeCopy>(context), Companies(context));

        (await list.Handle(new ListTimesheetsQuery("HQ", "E-1", "draft", null, null), Ct)).Value.Single().TotalHours.ShouldBe(4m);
        (await list.Handle(new ListTimesheetsQuery("HQ", "E-2", null, null, null), Ct)).Value.ShouldBeEmpty();
        (await list.Handle(new ListTimesheetsQuery("HQ", null, "approved", null, null), Ct)).Value.ShouldBeEmpty();

        (await new DeleteTimesheetHandler(Repo<Timesheet>(context)).Handle(new DeleteTimesheetCommand("HQ", sheet.Id), Ct)).IsSuccess.ShouldBeTrue();
        await context.SaveChangesAsync(Ct);
        (await context.Timesheets.CountAsync(Ct)).ShouldBe(0);
    }

    [Fact]
    public async Task SettingsDefaultUntilSavedAndTheWeekDayIsFixedOnceThereAreTimesheets()
    {
        await using var context = await SeededAsync("ts9");
        var get = new GetSettingsHandler(Repo<ProjectSettings>(context), Companies(context));
        var update = new UpdateSettingsHandler(Repo<ProjectSettings>(context), Repo<Timesheet>(context), Companies(context));

        var none = (await get.Handle(new GetSettingsQuery("HQ"), Ct)).Value;
        (none.WeekStartsOn, none.DailyCapHours, none.IsDefault).ShouldBe(("saturday", 12m, true));

        var saved = await update.Handle(new UpdateSettingsCommand("HQ", new SettingsInput("monday", 8m, 0, null, null)), Ct);
        await context.SaveChangesAsync(Ct);
        (saved.Value.WeekStartsOn, saved.Value.DailyCapHours, saved.Value.IsDefault, saved.Value.Version).ShouldBe(("monday", 8m, false, 0));
        (await update.Handle(new UpdateSettingsCommand("HQ", new SettingsInput("monday", 6m, 5, null, null)), Ct)).Status.ShouldBe(Ardalis.Result.ResultStatus.Conflict); // stale

        var week = await DraftAsync(context); // Monday's sheet now starts on 2027-03-01 under the new rule
        week.WeekStart.ShouldBe(new DateOnly(2027, 3, 1));
        var reload = (await get.Handle(new GetSettingsQuery("HQ"), Ct)).Value;
        (await update.Handle(new UpdateSettingsCommand("HQ", new SettingsInput("sunday", 6m, reload.Version, null, null)), Ct)).Status.ShouldBe(Ardalis.Result.ResultStatus.Conflict);
        (await update.Handle(new UpdateSettingsCommand("HQ", new SettingsInput("monday", 6m, reload.Version, null, null)), Ct)).IsSuccess.ShouldBeTrue();
    }
}
