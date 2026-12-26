using ModularBlazor.Module.ERP.Projects.UseCases;

namespace ModularBlazor.Module.ERP.Projects.UnitTests;

public sealed class PermissionsAndEvents
{
    [Fact]
    public void ThePermissionsAreUnderThePrefix()
    {
        ProjectsPermissions.All.Select(p => p.Name).ShouldBe(["erp-projects.read", "erp-projects.projects.read", "erp-projects.projects.write", "erp-projects.rates.read", "erp-projects.rates.write",
            "erp-projects.settings.write", "erp-projects.timesheets.read", "erp-projects.timesheets.write", "erp-projects.timesheets.approve", "erp-projects.costs.read", "erp-projects.milestones.complete", "erp-projects.billing.read", "erp-projects.billing.write",
            "erp-projects.reports.read", "erp-projects.reports.people", "erp-projects.reports.export", "erp-projects.replay"]);
        ProjectsPermissions.All.ShouldAllBe(p => p.Name.StartsWith("erp-projects."));
    }

    [Fact]
    public void TheCompanyPartyEmployeeFinanceAnswerClaimBillAndInvoiceEventsAreRead() =>
        ProjectsEvents.Subscriptions.ShouldBe(["erp-masterdata.company-changed.v1", "erp-masterdata.party-changed.v1", "erp-hr.employee-changed.v1",
            "erp-finance.entry-posted.v1", "erp-finance.posting-rejected.v1", "erp-expenses.claim-posted.v1", "erp-finance.purchase-posted.v1", "erp-finance.sales-posted.v1", "erp-finance.sales-draft-removed.v1"]);
}
