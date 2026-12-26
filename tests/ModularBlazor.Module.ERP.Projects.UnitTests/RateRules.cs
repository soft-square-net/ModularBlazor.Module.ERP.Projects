using ModularBlazor.Module.ERP.Projects.Core;
using ModularBlazor.Module.ERP.Projects.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Projects.Core.EmployeeAggregate;
using ModularBlazor.Module.ERP.Projects.Core.ProjectAggregate;
using ModularBlazor.Module.ERP.Projects.Core.RateAggregate;

namespace ModularBlazor.Module.ERP.Projects.UnitTests;

public sealed class RateRules
{
    private static readonly DateTimeOffset Now = new(2027, 3, 1, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2027, 3, 1);
    private static readonly EmployeeCopy Omar = EmployeeCopy.Create("HQ", "E-1", "Omar", "عمر", "active", null, 1);

    private static Project WebProject() =>
        Project.Create(CompanyCopy.Create("HQ", "Nile Press", "دار النيل", "EGP", true, 1), "WEB", new ProjectDetails("Web", null, null, "E-1", Today, null, BillingType.Internal), null, Omar, null, Now);

    private static Rate Row(DateOnly from, decimal cost, decimal billing, Project? project = null, string? role = null) =>
        Rate.Create(Omar, project, from, cost, billing, role, "ann", Now);

    [Fact]
    public void ARateKeepsWhoWhichProjectFromWhenAndBothAmounts()
    {
        var r = Row(new DateOnly(2027, 4, 1), 150m, 400m, WebProject(), " Designer ");

        (r.CompanyCode, r.EmployeeNumber, r.ProjectCode, r.EffectiveFrom, r.CostRate, r.BillingRate, r.Role).ShouldBe(("HQ", "E-1", "WEB", new DateOnly(2027, 4, 1), 150m, 400m, "Designer"));
        Row(Today, 1m, 2m).ProjectCode.ShouldBe("");
    }

    [Fact]
    public void ARateIsNotNegativeAndIsRoundedToTwoPlaces()
    {
        Should.Throw<DomainException>(() => Row(Today, -1m, 10m));
        Should.Throw<DomainException>(() => Row(Today, 10m, -0.01m));
        Should.Throw<DomainException>(() => Row(Today, 2_000_000m, 10m));
        Row(Today, 10.456m, 20.004m).CostRate.ShouldBe(10.46m);
    }

    [Fact]
    public void AProjectOfAnotherCompanyIsRefused()
    {
        var other = EmployeeCopy.Create("BR", "E-1", "Omar", "عمر", "active", null, 1);

        Should.Throw<DomainException>(() => Rate.Create(other, WebProject(), Today, 1m, 2m, null, null, Now)).Message.ShouldContain("different companies");
    }

    [Fact]
    public void TheRateOfTheDayIsTheLatestRowOnOrBeforeTheDate()
    {
        var rates = new[] { Row(new DateOnly(2027, 1, 1), 100m, 300m), Row(new DateOnly(2027, 6, 1), 120m, 350m) };

        Rate.Of(rates, "E-1", "", new DateOnly(2027, 5, 31))!.CostRate.ShouldBe(100m);
        Rate.Of(rates, "E-1", "", new DateOnly(2027, 6, 1))!.CostRate.ShouldBe(120m);
        Rate.Of(rates, "E-1", "", new DateOnly(2026, 12, 31)).ShouldBeNull();
    }

    [Fact]
    public void ARowForTheProjectBeatsTheDefaultRowEvenWhenTheDefaultIsNewer()
    {
        var web = WebProject();
        var rates = new[] { Row(new DateOnly(2027, 1, 1), 100m, 300m, web), Row(new DateOnly(2027, 3, 1), 999m, 999m) };

        Rate.Of(rates, "E-1", "WEB", new DateOnly(2027, 4, 1))!.CostRate.ShouldBe(100m);
        Rate.Of(rates, "E-1", "OTHER", new DateOnly(2027, 4, 1))!.CostRate.ShouldBe(999m);
        Rate.Of(rates, "E-1", "WEB", new DateOnly(2026, 6, 1)).ShouldBeNull();
    }

    [Fact]
    public void AProjectRowFromALaterDateDoesNotApplyBeforeItAndTheDefaultDoes()
    {
        var web = WebProject();
        var rates = new[] { Row(new DateOnly(2027, 1, 1), 100m, 300m), Row(new DateOnly(2027, 5, 1), 200m, 500m, web) };

        Rate.Of(rates, "E-1", "WEB", new DateOnly(2027, 4, 1))!.CostRate.ShouldBe(100m);
        Rate.Of(rates, "E-1", "WEB", new DateOnly(2027, 5, 1))!.CostRate.ShouldBe(200m);
    }

    [Fact]
    public void ARateThatTookEffectBeforeTodayIsHistoryAndOneFromTodayOrLaterCanChange()
    {
        var past = Row(new DateOnly(2027, 2, 28), 100m, 300m);
        var todays = Row(Today, 100m, 300m);

        Should.Throw<DomainException>(() => past.Change(1m, 2m, null, Today)).Message.ShouldContain("history");
        todays.Change(110m, 320m, "Lead", Today);
        (todays.CostRate, todays.BillingRate, todays.Role, todays.Version).ShouldBe((110m, 320m, "Lead", 1));
        Should.Throw<DomainException>(() => past.EnsureEditable(Today));
    }

    [Fact]
    public void ARateRowHasNoPaySourceAndNamesNoPayrollField()
    {
        typeof(Rate).GetProperties().Select(p => p.Name).ShouldNotContain(n => n.Contains("Salary", StringComparison.OrdinalIgnoreCase) || n.Contains("Payroll", StringComparison.OrdinalIgnoreCase));
    }
}
