namespace ModularBlazor.Module.ERP.Projects.UseCases;

/// <summary>The events this module reads and publishes (P2: the cost entry of an approved timesheet; P5 adds the project event for Reporting).</summary>
public static class ProjectsEvents
{
    /// <summary>MasterData's companies, to keep this module's copies.</summary>
    public const string CompanyChanged = "erp-masterdata.company-changed.v1";

    /// <summary>MasterData's parties, to keep the customers a project names.</summary>
    public const string PartyChanged = "erp-masterdata.party-changed.v1";

    /// <summary>HR's employees, to keep who may manage a project or book hours (never their pay).</summary>
    public const string EmployeeChanged = "erp-hr.employee-changed.v1";

    /// <summary>Expenses' booked claims, with what each cost the projects they name (no pay, no employee).</summary>
    public const string ClaimPosted = "erp-expenses.claim-posted.v1";

    /// <summary>Finance's posted bills and debit notes, with what each cost the projects they name.</summary>
    public const string PurchasePosted = "erp-finance.purchase-posted.v1";

    /// <summary>Finance's posted invoices and credit notes; a billing run finds its invoice by the reference it gave the draft.</summary>
    public const string SalesPosted = "erp-finance.sales-posted.v1";

    /// <summary>A draft invoice with a reference was deleted in Finance, which frees the billing run's lines.</summary>
    public const string SalesDraftRemoved = "erp-finance.sales-draft-removed.v1";

    /// <summary>Published to Finance (the cost entry of an approved timesheet); Finance answers with the two events after it.</summary>
    public const string PostingRequested = "erp-projects.posting-requested.v1";

    /// <summary>Published after a project's figures change (status, hours approved, a claim or bill booked, an invoice posted or credited), totals per month, for Reporting's tile.</summary>
    public const string ProjectChanged = "erp-projects.project-changed.v1";

    public const string EntryPosted = "erp-finance.entry-posted.v1";

    public const string PostingRejected = "erp-finance.posting-rejected.v1";

    /// <summary>The patterns this module handles (the manifest's <c>Subscriptions</c>).</summary>
    public static IReadOnlyList<string> Subscriptions { get; } = [CompanyChanged, PartyChanged, EmployeeChanged, EntryPosted, PostingRejected, ClaimPosted, PurchasePosted, SalesPosted, SalesDraftRemoved];
}
