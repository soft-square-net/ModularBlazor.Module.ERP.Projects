namespace ModularBlazor.Module.ERP.Projects.UseCases;

/// <summary>The events this module reads. It publishes none yet (P2 adds the cost entry request, P5 the project event for Reporting).</summary>
public static class ProjectsEvents
{
    /// <summary>MasterData's companies, to keep this module's copies.</summary>
    public const string CompanyChanged = "erp-masterdata.company-changed.v1";

    /// <summary>MasterData's parties, to keep the customers a project names.</summary>
    public const string PartyChanged = "erp-masterdata.party-changed.v1";

    /// <summary>HR's employees, to keep who may manage a project or book hours (never their pay).</summary>
    public const string EmployeeChanged = "erp-hr.employee-changed.v1";

    /// <summary>The patterns this module handles (the manifest's <c>Subscriptions</c>).</summary>
    public static IReadOnlyList<string> Subscriptions { get; } = [CompanyChanged, PartyChanged, EmployeeChanged];
}
