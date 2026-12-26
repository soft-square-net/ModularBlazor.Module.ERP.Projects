namespace ModularBlazor.Module.ERP.Projects.UseCases;

public static class ProjectsPermissions
{
    public const string Read = "erp-projects.read";
    public const string ProjectsRead = "erp-projects.projects.read";
    public const string ProjectsWrite = "erp-projects.projects.write";
    public const string RatesRead = "erp-projects.rates.read";
    public const string RatesWrite = "erp-projects.rates.write";

    public static IReadOnlyList<PermissionDefinition> All { get; } =
    [
        new(Read, "View the projects dashboard and the customers and employees a project may name"),
        new(ProjectsRead, "View projects and their tasks, for the companies the user may see"),
        new(ProjectsWrite, "Make, change, start, hold, complete, cancel and delete projects, and add, change and switch off their tasks"),
        new(RatesRead, "View the cost and billing rates of people (kept apart from viewing projects, as a cost rate is sensitive)"),
        new(RatesWrite, "Add, change and delete the cost and billing rates of people")
    ];
}
