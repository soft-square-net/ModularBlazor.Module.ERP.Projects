using ModularBlazor.Module.ERP.Projects.Core;
using ModularBlazor.Module.ERP.Projects.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Projects.Core.EmployeeAggregate;
using ModularBlazor.Module.ERP.Projects.Core.PartyAggregate;
using ModularBlazor.Module.ERP.Projects.Core.ProjectAggregate;
using ModularBlazor.Module.ERP.Projects.Core.RateAggregate;
using ModularBlazor.Module.ERP.Projects.Core.SettingsAggregate;
using ModularBlazor.Module.ERP.Projects.Core.TimesheetAggregate;
using ModularBlazor.Module.ERP.Projects.UseCases.Timesheets;

namespace ModularBlazor.Module.ERP.Projects.UnitTests;

public sealed class TimesheetRules
{
    private static readonly DateTimeOffset Now = new(2027, 3, 3, 9, 0, 0, TimeSpan.Zero);
    private static readonly CompanyCopy Hq = CompanyCopy.Create("HQ", "Nile Press", "دار النيل", "EGP", true, 1);
    private static readonly EmployeeCopy Omar = EmployeeCopy.Create("HQ", "E-1", "Omar", "عمر", "active", null, 1);
    private static readonly PartyCopy Nile = PartyCopy.Create("C1", "Nile", "النيل", true, true, 1);
    private static readonly TimesheetSettings Rules = TimesheetSettings.Default; // week starts on Saturday, cap 12

    // 2027-03-01 is a Monday: its week (Saturday start) runs 2027-02-27 to 2027-03-05.
    private static readonly DateOnly Monday = new(2027, 3, 1);

    private static Project Active(string code = "WEB", BillingType billing = BillingType.TimeAndMaterials)
    {
        var p = Project.Create(Hq, code, new ProjectDetails("Web", null, billing == BillingType.Internal ? null : "C1", "E-1", new DateOnly(2027, 1, 1), null, billing),
            billing == BillingType.Internal ? null : Nile, Omar, "ann", Now);
        p.AddTask(new TaskDetails("Design", null, null, 40));
        p.Activate(billing == BillingType.Internal ? null : Nile, Omar, "ann", Now);
        return p;
    }

    private static IReadOnlyDictionary<string, Project> Projects(params Project[] all) => all.ToDictionary(p => p.Code);

    private static TimesheetLineDetails Line(string project = "WEB", int task = 1, int dayOffset = 0, decimal hours = 4, bool billable = true) =>
        new(project, task, Monday.AddDays(dayOffset), hours, null, billable);

    private static Timesheet Draft(params TimesheetLineDetails[] lines)
    {
        var sheet = Timesheet.Create("HQ", Omar, Monday, Rules, "ann", Now);
        if (lines.Length > 0) sheet.Edit(lines, Projects(Active(), Active("INT", BillingType.Internal)), Omar, Rules);
        return sheet;
    }

    private static Timesheet Submitted(string by = "ann", params TimesheetLineDetails[] lines)
    {
        var sheet = Draft(lines.Length == 0 ? [Line()] : lines);
        sheet.Submit(by, Now, Projects(Active(), Active("INT", BillingType.Internal)), Omar, Rules);
        return sheet;
    }

    private static Rate DefaultRate(decimal cost = 100m, DateOnly? from = null) => Rate.Create(Omar, null, from ?? new DateOnly(2027, 1, 1), cost, cost * 3, null, "ann", Now);

    [Fact]
    public void TheWeekStartsOnTheCompanysDayAndEveryDateFallsInOneWeek()
    {
        var saturday = TimesheetSettings.Default;
        var monday = new TimesheetSettings(DayOfWeek.Monday, 8m);

        saturday.WeekStartOf(Monday).ShouldBe(new DateOnly(2027, 2, 27));
        saturday.WeekStartOf(new DateOnly(2027, 2, 27)).ShouldBe(new DateOnly(2027, 2, 27));
        saturday.WeekStartOf(new DateOnly(2027, 3, 5)).ShouldBe(new DateOnly(2027, 2, 27));
        monday.WeekStartOf(new DateOnly(2027, 3, 7)).ShouldBe(Monday);
        Draft().WeekEnd.ShouldBe(new DateOnly(2027, 3, 5));
    }

    [Fact]
    public void SettingsAreCheckedAndAnUnsavedCompanyHasTheDefaults()
    {
        TimesheetSettings.Of(null).ShouldBe(TimesheetSettings.Default);
        TimesheetSettings.Default.DailyCapHours.ShouldBe(12m);
        Should.Throw<DomainException>(() => ProjectSettings.Create("HQ", DayOfWeek.Monday, 0m));
        Should.Throw<DomainException>(() => ProjectSettings.Create("HQ", DayOfWeek.Monday, 25m));
        Should.Throw<DomainException>(() => ProjectSettings.Create("HQ", DayOfWeek.Monday, 7.3m)).Message.ShouldContain("quarter");
        Should.Throw<DomainException>(() => ProjectSettings.Create("HQ", (DayOfWeek)9, 8m));
        var s = ProjectSettings.Create("hq", DayOfWeek.Sunday, 10m);
        s.Change(DayOfWeek.Monday, 8m);
        (s.CompanyCode, s.WeekStartsOn, s.DailyCapHours, s.Version).ShouldBe(("HQ", DayOfWeek.Monday, 8m, 1));
    }

    [Fact]
    public void ASheetIsAPersonsWeekAndAPersonWhoHasLeftBooksNoHours()
    {
        var left = EmployeeCopy.Create("HQ", "E-2", "Hana", "هناء", "left", new DateOnly(2027, 1, 1), 1);
        var other = EmployeeCopy.Create("BR", "E-9", "Sara", "سارة", "active", null, 1);

        var sheet = Draft();
        (sheet.CompanyCode, sheet.EmployeeNumber, sheet.WeekStart, sheet.Status, sheet.Version).ShouldBe(("HQ", "E-1", new DateOnly(2027, 2, 27), TimesheetStatus.Draft, 0));
        Should.Throw<DomainException>(() => Timesheet.Create("HQ", left, Monday, Rules, null, Now)).Message.ShouldContain("has left");
        Should.Throw<DomainException>(() => Timesheet.Create("HQ", other, Monday, Rules, null, Now)).Message.ShouldContain("not an employee");
    }

    [Fact]
    public void LinesAreNumberedAndTheSheetKeepsTheirTotal()
    {
        var sheet = Draft(Line(hours: 4), Line(dayOffset: 1, hours: 3.5m), Line("INT", billable: false, hours: 2));

        sheet.Lines.Select(l => l.LineNumber).ShouldBe([1, 2, 3]);
        sheet.TotalHours.ShouldBe(9.5m);
        sheet.Version.ShouldBe(1);
    }

    [Fact]
    public void ALineNeedsAnActiveProjectAnActiveTaskADateInTheWeekAndQuarterHours()
    {
        var sheet = Draft();
        var all = Projects(Active(), Active("INT", BillingType.Internal));
        var held = Active("HELD"); held.Hold();
        var off = Active("OFF"); off.AddTask(new TaskDetails("Extra", null, null, 5)); off.SetTaskActive(2, false);
        var withHeld = Projects(Active(), held, off);

        Should.Throw<DomainException>(() => sheet.Edit([Line("NOPE")], all, Omar, Rules)).Message.ShouldContain("no project NOPE");
        Should.Throw<DomainException>(() => sheet.Edit([Line("HELD")], withHeld, Omar, Rules)).Message.ShouldContain("active project");
        Should.Throw<DomainException>(() => sheet.Edit([Line("OFF", 2)], withHeld, Omar, Rules)).Message.ShouldContain("switched off");
        Should.Throw<DomainException>(() => sheet.Edit([Line(task: 9)], all, Omar, Rules)).Message.ShouldContain("no task 9");
        Should.Throw<DomainException>(() => sheet.Edit([Line(dayOffset: 7)], all, Omar, Rules)).Message.ShouldContain("outside the week");
        Should.Throw<DomainException>(() => sheet.Edit([Line(dayOffset: -3)], all, Omar, Rules)).Message.ShouldContain("outside the week");
        Should.Throw<DomainException>(() => sheet.Edit([Line(hours: 0)], all, Omar, Rules)).Message.ShouldContain("more than 0");
        Should.Throw<DomainException>(() => sheet.Edit([Line(hours: 1.1m)], all, Omar, Rules)).Message.ShouldContain("quarter hours");
        Should.Throw<DomainException>(() => sheet.Edit([Line("INT", billable: true)], all, Omar, Rules)).Message.ShouldContain("not billable");
    }

    [Fact]
    public void NoDayGoesOverTheCompanysDailyCap()
    {
        var sheet = Draft();
        var all = Projects(Active());

        sheet.Edit([Line(hours: 8), Line(hours: 4)], all, Omar, Rules);
        Should.Throw<DomainException>(() => sheet.Edit([Line(hours: 8), Line(hours: 4.25m)], all, Omar, Rules)).Message.ShouldContain("most one person books in a day is 12");
        sheet.Edit([Line(hours: 8), Line(dayOffset: 1, hours: 8)], all, Omar, Rules); // another day: fine
        Should.Throw<DomainException>(() => sheet.Edit([Line(hours: 9)], all, Omar, new TimesheetSettings(DayOfWeek.Saturday, 8m))).Message.ShouldContain("is 8");
    }

    [Fact]
    public void OnlyADraftIsChangedAndOnlyOneWithLinesIsSubmitted()
    {
        var empty = Draft();
        Should.Throw<DomainException>(() => empty.Submit("ann", Now, Projects(Active()), Omar, Rules)).Message.ShouldContain("at least one line");

        var sheet = Submitted();
        sheet.Status.ShouldBe(TimesheetStatus.Submitted);
        (sheet.SubmittedBy, sheet.SubmittedAt).ShouldBe(("ann", Now));
        Should.Throw<DomainException>(() => sheet.Edit([Line()], Projects(Active()), Omar, Rules)).Message.ShouldContain("Only a draft");
        Should.Throw<DomainException>(() => sheet.Submit("ann", Now, Projects(Active()), Omar, Rules));
        Should.Throw<DomainException>(() => sheet.EnsureDeletable());
    }

    [Fact]
    public void SubmittingChecksTheProjectsAgainBecauseTheyMayHaveMovedOn()
    {
        var sheet = Draft(Line());
        var held = Active(); held.Hold();

        Should.Throw<DomainException>(() => sheet.Submit("ann", Now, Projects(held), Omar, Rules)).Message.ShouldContain("active project");
        sheet.Status.ShouldBe(TimesheetStatus.Draft);
    }

    [Fact]
    public void ThePersonWhoSubmittedCannotApproveOrReject()
    {
        var sheet = Submitted("ann");

        Should.Throw<DomainException>(() => sheet.Approve("ann", Now, [DefaultRate()])).Message.ShouldContain("cannot approve");
        Should.Throw<DomainException>(() => sheet.Reject("no", "ann", Now)).Message.ShouldContain("cannot reject");
        sheet.Status.ShouldBe(TimesheetStatus.Submitted);
    }

    [Fact]
    public void ApprovingCostsEachLineAtTheRateOfItsDayAndKeepsTheRate()
    {
        var sheet = Submitted("ann", Line(hours: 4), Line(dayOffset: 2, hours: 2));
        var rates = new[] { DefaultRate(100m), DefaultRate(120m, new DateOnly(2027, 3, 3)) }; // rises on the Wednesday (day offset 2)

        sheet.Approve("bob", Now, rates);

        sheet.Status.ShouldBe(TimesheetStatus.Approved);
        (sheet.DecidedBy, sheet.DecidedAt).ShouldBe(("bob", Now));
        sheet.Lines.Select(l => (l.CostRate, l.Cost)).ShouldBe([((decimal?)100m, (decimal?)400m), ((decimal?)120m, (decimal?)240m)]);
        sheet.TotalCost.ShouldBe(640m);
    }

    [Fact]
    public void AProjectRateBeatsTheDefaultAndADayWithNoRateRefusesTheApproval()
    {
        var web = Active();
        var projectRate = Rate.Create(Omar, web, new DateOnly(2027, 1, 1), 150m, 400m, null, "ann", Now);
        var sheet = Submitted("ann", Line(hours: 2));

        sheet.Approve("bob", Now, [DefaultRate(100m), projectRate]);
        sheet.Lines[0].CostRate.ShouldBe(150m);

        var none = Submitted("ann", Line(hours: 2));
        Should.Throw<DomainException>(() => none.Approve("bob", Now, [DefaultRate(100m, new DateOnly(2027, 6, 1))])).Message.ShouldContain("WEB on 2027-03-01");
        none.Status.ShouldBe(TimesheetStatus.Submitted);
        none.Lines[0].Cost.ShouldBeNull();
    }

    [Fact]
    public void ARejectionNeedsAReasonAndTheSheetCanBeReopenedAndSubmittedAgain()
    {
        var sheet = Submitted("ann");

        Should.Throw<DomainException>(() => sheet.Reject(" ", "bob", Now)).Message.ShouldContain("needs a reason");
        sheet.Reject("Wrong task", "bob", Now);
        (sheet.Status, sheet.RejectedReason, sheet.DecidedBy).ShouldBe((TimesheetStatus.Rejected, "Wrong task", "bob"));
        sheet.Reopen();
        (sheet.Status, sheet.SubmittedBy, sheet.DecidedBy).ShouldBe((TimesheetStatus.Draft, null, null));
        sheet.Submit("ann", Now, Projects(Active()), Omar, Rules);
        sheet.Status.ShouldBe(TimesheetStatus.Submitted);
        sheet.RejectedReason.ShouldBeNull();
        Should.Throw<DomainException>(() => Draft().Reopen());
    }

    [Fact]
    public void AnApprovedSheetIsNeverChangedAndOnlyADraftIsDeleted()
    {
        var sheet = Submitted("ann");
        sheet.Approve("bob", Now, [DefaultRate()]);

        Should.Throw<DomainException>(() => sheet.Edit([Line()], Projects(Active()), Omar, Rules));
        Should.Throw<DomainException>(() => sheet.Reject("x", "bob", Now));
        Should.Throw<DomainException>(() => sheet.Reopen());
        Should.Throw<DomainException>(() => sheet.EnsureDeletable());
        Draft().EnsureDeletable();
    }

    [Fact]
    public void TheCostEntryIsOneDebitPerProjectAndOneCreditForTheWholeAndGoesOnlyOnceIfPostedAndTheAnswerOfAnOldAttemptIsIgnored()
    {
        var sheet = Submitted("ann", Line(hours: 4), Line("INT", dayOffset: 1, hours: 2, billable: false));
        Should.Throw<DomainException>(() => sheet.SendToLedger()).Message.ShouldContain("approved");
        sheet.Approve("bob", Now, [DefaultRate(100m)]);

        var lines = LedgerRequests.Lines(sheet);
        lines.Select(l => (l.Role, l.Amount, l.CostCentre)).ShouldBe([("project-cost", 200m, "INT"), ("project-cost", 400m, "WEB"), ("labour-applied", 600m, (string?)null)]);
        LedgerRequests.IdOf(sheet).ShouldBe("HQ:E-1:2027-02-27");

        var attempt = sheet.SendToLedger();
        attempt.ShouldBe(1);
        Should.Throw<DomainException>(() => sheet.SendToLedger()).Message.ShouldContain("waiting");
        sheet.LedgerBooked(0, "JE-1").ShouldBeFalse();
        sheet.LedgerRefused(1, "missing-rule", "No rule").ShouldBeTrue();
        sheet.LedgerStatus.ShouldBe(LedgerStatus.Rejected);
        sheet.SendToLedger().ShouldBe(2);
        sheet.LedgerBooked(1, "JE-OLD").ShouldBeFalse();
        sheet.LedgerBooked(2, "JE-2").ShouldBeTrue();
        (sheet.LedgerStatus, sheet.LedgerEntry).ShouldBe((LedgerStatus.Posted, "JE-2"));
        Should.Throw<DomainException>(() => sheet.SendToLedger()).Message.ShouldContain("already booked");
    }
}
