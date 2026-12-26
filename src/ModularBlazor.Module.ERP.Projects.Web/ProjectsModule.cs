using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using soft.square.net.WebApi.Contracts;
using ModularBlazor.Module.ERP.Projects.Web.Configurations;

namespace ModularBlazor.Module.ERP.Projects.Web;

public sealed class ProjectsModule : IRuntimeModule
{
    public ModuleManifest Manifest { get; } = new("erp-projects", "Projects", "0.1.0", "erp-projects")
    {
        Description = "ERP projects and timesheets: projects with tasks, hours booked by people and approved by the project manager, billing. P0: the module, with company, customer and employee copies.",
        DefaultSettings = new Dictionary<string, string?> { ["Projects:ApiBaseUrl"] = "" },
        Permissions = ProjectsPermissions.All,
        Subscriptions = ProjectsEvents.Subscriptions
    };

    public void ConfigureServices(IServiceCollection services, IConfiguration settings) => services.AddServiceConfigs(settings);
}
