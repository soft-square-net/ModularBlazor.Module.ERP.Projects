namespace ModularBlazor.Module.ERP.Projects.UseCases;

/// <summary>Module settings (section <c>Projects</c>; defaults in the manifest, changed on the Host Modules page).</summary>
public sealed class ProjectsOptions
{
    /// <summary>The gateway's address, to ask MasterData about a company this module has no copy of yet.</summary>
    public string ApiBaseUrl { get; set; } = "";
}
