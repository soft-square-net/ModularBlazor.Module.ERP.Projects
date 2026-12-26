namespace ModularBlazor.Module.ERP.Projects.UseCases;

public static class ProjectsPermissions
{
    public const string Read = "erp-projects.read";
    public const string ProjectsRead = "erp-projects.projects.read";
    public const string ProjectsWrite = "erp-projects.projects.write";
    public const string RatesRead = "erp-projects.rates.read";
    public const string RatesWrite = "erp-projects.rates.write";
    public const string SettingsWrite = "erp-projects.settings.write";
    public const string TimesheetsRead = "erp-projects.timesheets.read";
    public const string TimesheetsWrite = "erp-projects.timesheets.write";
    public const string TimesheetsApprove = "erp-projects.timesheets.approve";
    public const string CostsRead = "erp-projects.costs.read";
    public const string MilestonesComplete = "erp-projects.milestones.complete";
    public const string BillingRead = "erp-projects.billing.read";
    public const string BillingWrite = "erp-projects.billing.write";
    public const string ReportsRead = "erp-projects.reports.read";
    public const string ReportsPeople = "erp-projects.reports.people";
    public const string ReportsExport = "erp-projects.reports.export";
    public const string Replay = "erp-projects.replay";

    public static IReadOnlyList<PermissionDefinition> All { get; } =
    [
        new(Read, "View the projects dashboard and the customers and employees a project may name"),
        new(ProjectsRead, "View projects and their tasks, for the companies the user may see"),
        new(ProjectsWrite, "Make, change, start, hold, complete, cancel and delete projects, and add, change and switch off their tasks"),
        new(RatesRead, "View the cost and billing rates of people (kept apart from viewing projects, as a cost rate is sensitive)"),
        new(RatesWrite, "Add, change and delete the cost and billing rates of people"),
        new(SettingsWrite, "Change a company's timesheet settings: the day the week starts on and the daily cap of hours"),
        new(TimesheetsRead, "View timesheets, for the companies the user may see"),
        new(TimesheetsWrite, "Open, write, submit, reopen and delete timesheets"),
        new(TimesheetsApprove, "Approve or reject a submitted timesheet (not the person who submitted it) and send its cost entry to Finance"),
        new(CostsRead, "View what each project cost by month: the cost of hours (from the cost rates), expense claims and supplier bills (kept apart, as it shows rates)"),
        new(MilestonesComplete, "Mark a fixed-price project's milestone done, or take it back to open (defining milestones needs the project write permission)"),
        new(BillingRead, "View billing runs: the invoice lines, their billing rates and where Finance took each invoice"),
        new(BillingWrite, "Make a billing run, discard one that was not sent, and send it to Finance as a draft invoice (Finance's own permission to write invoices is needed too)"),
        new(ReportsRead, "View the project margin (hours, cost, billed, margin) and the list of tasks over their budget: it shows what hours cost"),
        new(ReportsPeople, "View the approved hours of each person by week (kept apart: it is about people; it shows no pay and no rate)"),
        new(ReportsExport, "Download the project reports as Excel, in English or Arabic"),
        new(Replay, "Send the projects to Reporting again, for a module added later")
    ];
}
