using ModularBlazor.Module.ERP.Projects.Core.EmployeeAggregate;
using ModularBlazor.Module.ERP.Projects.Core.PartyAggregate;

namespace ModularBlazor.Module.ERP.Projects.UnitTests;

public sealed class PartyAndEmployeeCopyRules
{
    [Fact]
    public void APartyCopyKeepsTheCodeInUpperCaseAndOnlyAnActiveCustomerCanBeBilled()
    {
        var p = PartyCopy.Create(" cust-1 ", "Nile", "النيل", true, true, 3);

        (p.Code, p.NameEn, p.IsCustomer, p.SourceVersion, p.CanBeBilled).ShouldBe(("CUST-1", "Nile", true, 3, true));
        PartyCopy.Create("S1", "x", "x", false, true, 1).CanBeBilled.ShouldBeFalse();
        PartyCopy.Create("C2", "x", "x", true, false, 1).CanBeBilled.ShouldBeFalse();
    }

    [Fact]
    public void ANewerPartyVersionReplacesTheValuesAndAnOlderOrTheSameOneChangesNothing()
    {
        var p = PartyCopy.Create("C1", "Nile", "النيل", true, true, 2);

        p.Apply("Old", "قديم", false, false, 2).ShouldBeFalse();
        p.Apply("Old", "قديم", false, false, 1).ShouldBeFalse();
        (p.NameEn, p.IsCustomer).ShouldBe(("Nile", true));

        p.Apply("Nile Press", "دار النيل", true, true, 3).ShouldBeTrue();
        (p.NameEn, p.SourceVersion).ShouldBe(("Nile Press", 3));
    }

    [Fact]
    public void AnEmployeeCopyKeepsWhoAndWhereWithNumbersInUpperCaseAndNeverAnyPay()
    {
        var e = EmployeeCopy.Create(" hq ", " e-7 ", "Mona", "منى", "Active", null, 4, "Sales/Cairo");

        (e.CompanyCode, e.Number, e.Status, e.DepartmentPath, e.SourceVersion, e.CanWork).ShouldBe(("HQ", "E-7", "active", "Sales/Cairo", 4, true));
        typeof(EmployeeCopy).GetProperties().Select(p => p.Name).ShouldNotContain(n => n.Contains("Salary", StringComparison.OrdinalIgnoreCase) || n.Contains("Rate", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void AnEmployeeWhoHasLeftCannotWorkAndAnOlderVersionChangesNothing()
    {
        var e = EmployeeCopy.Create("HQ", "E1", "Mona", "منى", "active", null, 2);

        e.Apply("Mona", "منى", "left", new DateOnly(2027, 1, 1), 1).ShouldBeFalse();
        e.CanWork.ShouldBeTrue();
        e.Apply("Mona", "منى", "left", new DateOnly(2027, 1, 1), 3).ShouldBeTrue();
        (e.CanWork, e.LeftOn).ShouldBe((false, new DateOnly(2027, 1, 1)));
    }
}
