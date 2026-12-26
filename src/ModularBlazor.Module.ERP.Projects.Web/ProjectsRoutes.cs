using Carter;
using ModularBlazor.Module.ERP.Projects.Web.Endpoints;

namespace ModularBlazor.Module.ERP.Projects.Web;

public sealed class ProjectsRoutes : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        // Problem details on the module's own groups (module code, unloads with it). One tag keeps one typed client (ProjectsClient).
        DashboardEndpoints.Map(app.MapGroup("/dashboard").WithTags("Projects").AddEndpointFilter<ProjectsProblemsFilter>());
        CustomerEndpoints.Map(app.MapGroup("/customers").WithTags("Projects").AddEndpointFilter<ProjectsProblemsFilter>());
        ProjectEndpoints.Map(app.MapGroup("/projects").WithTags("Projects").AddEndpointFilter<ProjectsProblemsFilter>());
        RateEndpoints.Map(app.MapGroup("/rates").WithTags("Projects").AddEndpointFilter<ProjectsProblemsFilter>());
        TimesheetEndpoints.Map(app.MapGroup("/timesheets").WithTags("Projects").AddEndpointFilter<ProjectsProblemsFilter>());
        CostEndpoints.Map(app.MapGroup("/costs").WithTags("Projects").AddEndpointFilter<ProjectsProblemsFilter>());
        BillingEndpoints.Map(app.MapGroup("/billing").WithTags("Projects").AddEndpointFilter<ProjectsProblemsFilter>());
        MilestoneEndpoints.Map(app.MapGroup("/milestones").WithTags("Projects").AddEndpointFilter<ProjectsProblemsFilter>());
        ReportEndpoints.Map(app.MapGroup("/reports").WithTags("Projects").AddEndpointFilter<ProjectsProblemsFilter>());
        ReplayEndpoints.Map(app.MapGroup("/replay").WithTags("Projects").AddEndpointFilter<ProjectsProblemsFilter>());
        SettingsEndpoints.Map(app.MapGroup("/settings").WithTags("Projects").AddEndpointFilter<ProjectsProblemsFilter>());
        CustomerEndpoints.MapEmployees(app.MapGroup("/employees").WithTags("Projects").AddEndpointFilter<ProjectsProblemsFilter>());
    }
}
