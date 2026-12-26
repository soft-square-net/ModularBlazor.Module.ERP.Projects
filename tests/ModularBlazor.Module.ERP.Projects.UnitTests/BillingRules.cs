using ModularBlazor.Module.ERP.Projects.Core;
using ModularBlazor.Module.ERP.Projects.Core.BillingAggregate;
using ModularBlazor.Module.ERP.Projects.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Projects.Core.EmployeeAggregate;
using ModularBlazor.Module.ERP.Projects.Core.MilestoneAggregate;
using ModularBlazor.Module.ERP.Projects.Core.PartyAggregate;
using ModularBlazor.Module.ERP.Projects.Core.ProjectAggregate;

namespace ModularBlazor.Module.ERP.Projects.UnitTests;

/// <summary>Milestones and billing runs: what they accept, and where Finance's events take a run.</summary>
public sealed class BillingRules
{
    private static readonly DateTimeOffset Now = new(2027, 3, 1, 9, 0, 0, TimeSpan.Zero);
    private static readonly CompanyCopy Hq = CompanyCopy.Create("HQ", "Nile Press", "دار النيل", "EGP", true, 1);
    private static readonly EmployeeCopy Omar = EmployeeCopy.Create("HQ", "E-1", "Omar", "عمر", "active", null, 1);
    private static readonly PartyCopy Nile = PartyCopy.Create("C1", "Nile", "النيل", true, true, 1);

    private static Project Fixed(bool active = true)
    {
        var p = Project.Create(Hq, "web-1", new ProjectDetails("Website", "موقع", "C1", "E-1", new DateOnly(2027, 3, 1), null, BillingType.FixedPrice), Nile, Omar, "ann", Now);
        p.AddTask(new TaskDetails("Design", null, null, 40));
        if (active) p.Activate(Nile, Omar, "ann", Now);
        return p;
    }

    private static Milestone Make(Project? project = null, decimal amount = 1000m) =>
        Milestone.Create(project ?? Fixed(), 1, new MilestoneDetails("Design signed off", null, amount, new DateOnly(2027, 4, 1)), "ann", Now);

    private static BillingRun Run(params (string Text, decimal Quantity, decimal Price)[] lines) =>
        BillingRun.Create("hq", 3, "web-1", "c1", new DateOnly(2027, 3, 1), new DateOnly(2027, 3, 31), new DateOnly(2027, 4, 1),
            [.. (lines.Length == 0 ? [("Design - Developer", 10m, 300m)] : lines).Select(l => new BillingLineDetails(l.Text, l.Quantity, l.Price))],
            [new BillingItemDetails(BillingSource.Hours, 11), new BillingItemDetails(BillingSource.Hours, 11), new BillingItemDetails(BillingSource.Hours, 12)], "ann", Now);

    [Fact]
    public void AMilestoneBelongsToAFixedPriceProjectThatIsNotOver()
    {
        var time = Project.Create(Hq, "T1", new ProjectDetails("T", null, "C1", "E-1", new DateOnly(2027, 3, 1), null, BillingType.TimeAndMaterials), Nile, Omar, null, Now);
        var over = Fixed(); over.Cancel("stopped", "ann", Now);

        Should.Throw<DomainException>(() => Make(time)).Message.ShouldContain("fixed-price");
        Should.Throw<DomainException>(() => Make(over)).Message.ShouldContain("completed or cancelled");
        var m = Make();
        (m.CompanyCode, m.ProjectCode, m.Number, m.NameEn, m.NameAr, m.Amount, m.Status).ShouldBe(("HQ", "WEB-1", 1, "Design signed off", "Design signed off", 1000m, MilestoneStatus.Open));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(10.005)]
    public void AMilestoneAmountIsAboveZeroWithTwoDecimals(double amount) =>
        Should.Throw<DomainException>(() => Make(amount: (decimal)amount));

    [Fact]
    public void ADoneMilestoneIsKeptWhoAndWhenAndIsNotChangedUntilReopened()
    {
        var project = Fixed();
        var m = Make(project);

        m.MarkDone(project, "sara", Now.AddDays(5));

        (m.Status, m.DoneBy, m.DoneAt).ShouldBe((MilestoneStatus.Done, "sara", Now.AddDays(5)));
        Should.Throw<DomainException>(() => m.Edit(new MilestoneDetails("x", null, 5m, new DateOnly(2027, 5, 1)))).Message.ShouldContain("reopen");
        Should.Throw<DomainException>(m.EnsureDeletable);
        m.Reopen();
        (m.Status, m.DoneBy).ShouldBe((MilestoneStatus.Open, null));
        m.EnsureDeletable();
    }

    [Fact]
    public void AMilestoneIsMarkedDoneOnlyWhileTheProjectRuns()
    {
        var draft = Fixed(active: false);

        Should.Throw<DomainException>(() => Make(draft).MarkDone(draft, "sara", Now)).Message.ShouldContain("active or on hold");
    }

    [Fact]
    public void ARunIsBuiltFromLinesAtTwoDecimalsWithAReferenceAndOneMarkPerSource()
    {
        var run = Run(("Design - Developer", 10.5m, 300m), ("Expense claim EX-1", 1m, 114.5m));

        (run.CompanyCode, run.Number, run.ProjectCode, run.CustomerCode, run.Status, run.Reference, run.Net).ShouldBe(("HQ", 3, "WEB-1", "C1", RunStatus.Draft, "PRJ:WEB-1:3", 3264.5m));
        run.Lines.Select(l => (l.LineNumber, l.Net)).ShouldBe([(1, 3150m), (2, 114.5m)]);
        run.Items.Select(i => (i.Source, i.SourceId)).ShouldBe([("hours", 11), ("hours", 12)]);
    }

    [Fact]
    public void ARunNeedsLinesWithAQuantityAboveZeroAndATotalAboveZero()
    {
        Should.Throw<DomainException>(() => BillingRun.Create("HQ", 1, "P", "C1", null, null, new DateOnly(2027, 4, 1), [], [], null, Now)).Message.ShouldContain("nothing to bill");
        Should.Throw<DomainException>(() => Run(("x", 0m, 5m)));
        Should.Throw<DomainException>(() => Run(("x", 1m, -5m)));
        Should.Throw<DomainException>(() => Run(("x", 5m, 0m))).Message.ShouldContain("above zero");
        Should.Throw<DomainException>(() => Run((" ", 1m, 5m))).Message.ShouldContain("describe");
    }

    [Fact]
    public void ARunGoesToFinanceThenIsInvoicedAndCreditNotesThatTakeItAllBackFreeTheLines()
    {
        var run = Run();   // net 3000

        run.Sent(42, "ann", Now);
        run.Invoiced("INV-1", 3000m).ShouldBeTrue();
        run.Invoiced("INV-1", 3000m).ShouldBeFalse();   // the same news again
        (run.Status, run.FinanceDocumentId, run.InvoiceNumber, run.InvoicedNet).ShouldBe((RunStatus.Invoiced, 42, "INV-1", 3000m));

        run.Credited("CN-1", 1000m, Now).ShouldBe((true, false));
        run.Credited("CN-1", 1000m, Now).ShouldBe((false, false));   // counted once
        (run.Status, run.CreditedNet, run.Items.Count).ShouldBe((RunStatus.Invoiced, 1000m, 2));
        run.Credited("CN-2", 2000m, Now).ShouldBe((true, true));

        (run.Status, run.Items.Count, run.ReleasedReason).ShouldBe((RunStatus.Released, 0, "The invoice was taken back by credit notes."));
        run.Invoiced("INV-9", 1m).ShouldBeFalse();   // a released run stays released
    }

    [Fact]
    public void AnInvoiceCanBeNotedFromADraftRunWhoseAnswerWasLostButNotAfterTheRunWasReleased()
    {
        var lost = Run();
        lost.Invoiced("INV-1", 3000m).ShouldBeTrue();
        lost.Status.ShouldBe(RunStatus.Invoiced);

        var freed = Run();
        freed.Release("The draft invoice was deleted in Finance.", Now).ShouldBeTrue();
        freed.Release("again", Now).ShouldBeFalse();
        freed.Invoiced("INV-2", 3000m).ShouldBeFalse();
        freed.Items.ShouldBeEmpty();
    }

    [Fact]
    public void OnlyARunThatWasNotSentIsDiscardedOrSent()
    {
        var run = Run();
        run.EnsureDiscardable();
        run.Sent(1, "ann", Now);

        Should.Throw<DomainException>(run.EnsureDiscardable);
        Should.Throw<DomainException>(() => run.Sent(2, "ann", Now));
    }
}
