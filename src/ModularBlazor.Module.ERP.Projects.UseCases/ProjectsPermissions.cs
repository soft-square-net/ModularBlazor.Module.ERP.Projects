namespace ModularBlazor.Module.ERP.Projects.UseCases;

public static class ProjectsPermissions
{
    public const string Read = "erp-projects.read";

    public static IReadOnlyList<PermissionDefinition> All { get; } =
    [
        new(Read, "View the projects dashboard and the customers and employees a project may name")
    ];
}
