using ModularBlazor.Module.ERP.Projects.Core;
using ModularBlazor.Module.ERP.Projects.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Projects.Core.EmployeeAggregate;
using ModularBlazor.Module.ERP.Projects.Core.PartyAggregate;
using ModularBlazor.Module.ERP.Projects.Core.ProjectAggregate;

namespace ModularBlazor.Module.ERP.Projects.UnitTests;

public sealed class ProjectRules
{
    private static readonly DateTimeOffset Now = new(2027, 3, 1, 9, 0, 0, TimeSpan.Zero);
    private static readonly CompanyCopy Hq = CompanyCopy.Create("HQ", "Nile Press", "دار النيل", "EGP", true, 1);
    private static readonly EmployeeCopy Omar = EmployeeCopy.Create("HQ", "E-1", "Omar", "عمر", "active", null, 1);
    private static readonly PartyCopy Nile = PartyCopy.Create("C1", "Nile", "النيل", true, true, 1);

    private static ProjectDetails Details(BillingType billing = BillingType.TimeAndMaterials, string? customer = "C1", DateOnly? end = null) =>
        new("Website", "موقع", customer, "E-1", new DateOnly(2027, 3, 1), end, billing);

    private static Project NewProject(BillingType billing = BillingType.TimeAndMaterials) =>
        Project.Create(Hq, "web-1", Details(billing, billing == BillingType.Internal ? null : "C1"), billing == BillingType.Internal ? null : Nile, Omar, "ann", Now);

    private static TaskDetails Task(string name = "Design", int? parent = null, decimal hours = 40) => new(name, null, parent, hours);

    [Fact]
    public void AProjectStartsAsADraftInTheCompanyCurrencyWithAnUpperCaseCode()
    {
        var p = NewProject();

        (p.CompanyCode, p.Code, p.Currency, p.Status, p.CustomerCode, p.ManagerNumber, p.Version).ShouldBe(("HQ", "WEB-1", "EGP", ProjectStatus.Draft, "C1", "E-1", 0));
        (p.NameEn, p.NameAr).ShouldBe(("Website", "موقع"));
    }

    [Fact]
    public void TheManagerMustBeAnEmployeeOfTheCompanyWhoHasNotLeft()
    {
        var other = EmployeeCopy.Create("BR", "E-9", "Sara", "سارة", "active", null, 1);
        var left = EmployeeCopy.Create("HQ", "E-2", "Hana", "هناء", "left", new DateOnly(2027, 1, 1), 1);

        Should.Throw<DomainException>(() => Project.Create(Hq, "P1", Details(), Nile, null, null, Now));
        Should.Throw<DomainException>(() => Project.Create(Hq, "P1", Details(), Nile, other, null, Now)).Message.ShouldContain("of the company");
        Should.Throw<DomainException>(() => Project.Create(Hq, "P1", Details(), Nile, left, null, Now)).Message.ShouldContain("has left");
    }

    [Fact]
    public void ACustomerMustBeActiveAndAnInternalProjectHasNone()
    {
        var supplier = PartyCopy.Create("S1", "Sup", "مورد", false, true, 1);
        var closed = PartyCopy.Create("C2", "Old", "قديم", true, false, 1);

        Should.Throw<DomainException>(() => Project.Create(Hq, "P1", Details(customer: "S1"), supplier, Omar, null, Now));
        Should.Throw<DomainException>(() => Project.Create(Hq, "P1", Details(customer: "C2"), closed, Omar, null, Now));
        Should.Throw<DomainException>(() => Project.Create(Hq, "P1", Details(BillingType.Internal, "C1"), Nile, Omar, null, Now)).Message.ShouldContain("no customer");
        Project.Create(Hq, "P1", Details(BillingType.Internal, null), null, Omar, null, Now).CustomerCode.ShouldBeNull();
    }

    [Fact]
    public void TheEndDateCannotBeBeforeTheStartAndAnInactiveCompanyHasNoNewProjects()
    {
        Should.Throw<DomainException>(() => Project.Create(Hq, "P1", Details(end: new DateOnly(2027, 2, 1)), Nile, Omar, null, Now)).Message.ShouldContain("end date");
        var closed = CompanyCopy.Create("OLD", "Old", "قديم", "EGP", false, 1);
        Should.Throw<DomainException>(() => Project.Create(closed, "P1", Details(), Nile, Omar, null, Now)).Message.ShouldContain("not active");
    }

    [Fact]
    public void ACodeIsLettersDigitsAndHyphensOnly()
    {
        Should.Throw<DomainException>(() => Project.Create(Hq, "web 1", Details(), Nile, Omar, null, Now));
        Should.Throw<DomainException>(() => Project.Create(Hq, "", Details(), Nile, Omar, null, Now));
    }

    [Fact]
    public void ATaskIsNumberedInsideTheProjectAndSitsUnderOneTopTaskOnly()
    {
        var p = NewProject();

        p.AddTask(Task("Design")).Number.ShouldBe(1);
        p.AddTask(Task("Mockups", parent: 1, hours: 10)).Number.ShouldBe(2);
        Should.Throw<DomainException>(() => p.AddTask(Task("Deep", parent: 2))).Message.ShouldContain("one level");
        Should.Throw<DomainException>(() => p.AddTask(Task("Lost", parent: 9))).Message.ShouldContain("no task 9");
        p.AddTask(Task("Build")).Number.ShouldBe(3);
        p.BudgetHours.ShouldBe(90m);
    }

    [Fact]
    public void ABudgetIsInQuarterHoursAndNotNegative()
    {
        var p = NewProject();

        p.AddTask(Task(hours: 0.25m));
        Should.Throw<DomainException>(() => p.AddTask(Task(hours: 1.1m))).Message.ShouldContain("quarter hours");
        Should.Throw<DomainException>(() => p.AddTask(Task(hours: -1)));
        Should.Throw<DomainException>(() => p.AddTask(Task(hours: 100_001)));
    }

    [Fact]
    public void ATaskIsSwitchedOffNeverDeletedAndCountsNoMoreInTheBudget()
    {
        var p = NewProject();
        p.AddTask(Task("A", hours: 10));
        p.AddTask(Task("B", hours: 20));

        p.SetTaskActive(2, false);

        p.Tasks.Count.ShouldBe(2);
        p.BudgetHours.ShouldBe(10m);
        p.SetTaskActive(2, true);
        p.BudgetHours.ShouldBe(30m);
    }

    [Fact]
    public void ATaskWithActiveTasksUnderItCannotBeSwitchedOffNorMovedUnderAnother()
    {
        var p = NewProject();
        p.AddTask(Task("Top"));
        p.AddTask(Task("Child", parent: 1));
        p.AddTask(Task("Other"));

        Should.Throw<DomainException>(() => p.SetTaskActive(1, false)).Message.ShouldContain("under this one");
        Should.Throw<DomainException>(() => p.EditTask(1, Task("Top", parent: 3))).Message.ShouldContain("tasks under it");
        p.SetTaskActive(2, false);
        p.SetTaskActive(1, false);
        Should.Throw<DomainException>(() => p.SetTaskActive(2, true)).Message.ShouldContain("it sits under");
    }

    [Fact]
    public void AProjectNeedsAnActiveTaskAndAManagerWhoStillWorksBeforeItStarts()
    {
        var p = NewProject();
        Should.Throw<DomainException>(() => p.Activate(Nile, Omar, "ann", Now)).Message.ShouldContain("active task");
        p.AddTask(Task());
        var left = EmployeeCopy.Create("HQ", "E-1", "Omar", "عمر", "left", null, 2);
        Should.Throw<DomainException>(() => p.Activate(Nile, left, "ann", Now)).Message.ShouldContain("still work");
        var closed = PartyCopy.Create("C1", "Nile", "النيل", true, false, 2);
        Should.Throw<DomainException>(() => p.Activate(closed, Omar, "ann", Now)).Message.ShouldContain("active customer");

        p.Activate(Nile, Omar, "ann", Now);

        (p.Status, p.ActivatedAt).ShouldBe((ProjectStatus.Active, Now));
    }

    [Fact]
    public void ABilledProjectWithNoCustomerCannotStartButAnInternalOneCan()
    {
        var billed = Project.Create(Hq, "P1", Details(customer: null), null, Omar, null, Now);
        billed.AddTask(Task());
        Should.Throw<DomainException>(() => billed.Activate(null, Omar, null, Now)).Message.ShouldContain("needs a customer");

        var internalProject = NewProject(BillingType.Internal);
        internalProject.AddTask(Task());
        internalProject.Activate(null, Omar, null, Now);
        internalProject.Status.ShouldBe(ProjectStatus.Active);
    }

    [Fact]
    public void AProjectGoesActiveOnHoldActiveAgainThenCompletedAndNothingMovesAfterThat()
    {
        var p = NewProject();
        p.AddTask(Task());
        p.Activate(Nile, Omar, null, Now);

        p.Hold();
        p.Status.ShouldBe(ProjectStatus.OnHold);
        Should.Throw<DomainException>(() => p.Hold());
        p.Resume();
        p.Complete("ann", Now);

        (p.Status, p.ClosedBy, p.ClosedAt).ShouldBe((ProjectStatus.Completed, "ann", Now));
        Should.Throw<DomainException>(() => p.Hold());
        Should.Throw<DomainException>(() => p.Cancel("x", null, Now));
        Should.Throw<DomainException>(() => p.AddTask(Task("Late"))).Message.ShouldContain("cannot be changed");
        Should.Throw<DomainException>(() => p.Edit(Details(), Nile, Omar)).Message.ShouldContain("cannot be changed");
    }

    [Fact]
    public void ACancellationNeedsAReason()
    {
        var p = NewProject();

        Should.Throw<DomainException>(() => p.Cancel(" ", null, Now)).Message.ShouldContain("reason");
        p.Cancel("Customer withdrew", "ann", Now);

        (p.Status, p.ClosedReason).ShouldBe((ProjectStatus.Cancelled, "Customer withdrew"));
    }

    [Fact]
    public void TheBillingTypeChangesOnlyWhileTheProjectIsADraft()
    {
        var p = NewProject();
        p.Edit(Details(BillingType.FixedPrice), Nile, Omar);
        p.BillingType.ShouldBe(BillingType.FixedPrice);
        p.AddTask(Task());
        p.Activate(Nile, Omar, null, Now);

        Should.Throw<DomainException>(() => p.Edit(Details(BillingType.TimeAndMaterials), Nile, Omar)).Message.ShouldContain("billing type");
        p.Edit(Details(BillingType.FixedPrice, end: new DateOnly(2027, 9, 1)), Nile, Omar);
        p.EndDate.ShouldBe(new DateOnly(2027, 9, 1));
    }

    [Fact]
    public void OnlyADraftProjectCanBeDeletedAndTheLastActiveTaskOfAStartedProjectStaysOn()
    {
        var p = NewProject();
        p.AddTask(Task());
        p.EnsureDeletable();
        p.Activate(Nile, Omar, null, Now);

        Should.Throw<DomainException>(() => p.EnsureDeletable());
        Should.Throw<DomainException>(() => p.SetTaskActive(1, false)).Message.ShouldContain("at least one active task");
    }

    [Fact]
    public void EveryChangeRaisesTheVersionByOne()
    {
        var p = NewProject();
        var start = p.Version;
        p.AddTask(Task());
        p.EditTask(1, Task("Design 2", hours: 5));
        p.SetTaskActive(1, true);

        p.Version.ShouldBe(start + 2);
    }
}
