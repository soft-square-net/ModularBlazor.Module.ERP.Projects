using ModularBlazor.Module.ERP.Projects.UseCases;

namespace ModularBlazor.Module.ERP.Projects.UnitTests;

public sealed class PermissionsAndEvents
{
    [Fact]
    public void ThePermissionsAreUnderThePrefix()
    {
        ProjectsPermissions.All.Select(p => p.Name).ShouldBe(["erp-projects.read", "erp-projects.projects.read", "erp-projects.projects.write", "erp-projects.rates.read", "erp-projects.rates.write"]);
        ProjectsPermissions.All.ShouldAllBe(p => p.Name.StartsWith("erp-projects."));
    }

    [Fact]
    public void TheCompanyPartyAndEmployeeEventsAreRead() =>
        ProjectsEvents.Subscriptions.ShouldBe(["erp-masterdata.company-changed.v1", "erp-masterdata.party-changed.v1", "erp-hr.employee-changed.v1"]);
}
