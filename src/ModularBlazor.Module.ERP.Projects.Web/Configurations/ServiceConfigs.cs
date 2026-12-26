using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using soft.square.net.WebApi.Contracts.Messaging;
using ModularBlazor.Module.ERP.Projects.Infrastructure;
using ModularBlazor.Module.ERP.Projects.UseCases;
using ModularBlazor.Module.ERP.Projects.UseCases.Companies;
using ModularBlazor.Module.ERP.Projects.UseCases.Employees;
using ModularBlazor.Module.ERP.Projects.UseCases.Parties;

namespace ModularBlazor.Module.ERP.Projects.Web.Configurations;

public static class ServiceConfigs
{
    public static IServiceCollection AddServiceConfigs(this IServiceCollection services, IConfiguration settings)
    {
        services.Configure<ProjectsOptions>(settings.GetSection("Projects"));
        services.AddInfrastructureServices();
        services.AddScoped<CompanyDirectory>();
        services.AddScoped<UseCases.Reports.ProjectSnapshots>();
        services.TryAddSingleton(TimeProvider.System);

        // Integration event handlers, by pattern; the same patterns are the manifest's Subscriptions.
        services.AddIntegrationHandler<CompanyChangedHandler>(ProjectsEvents.CompanyChanged);
        services.AddIntegrationHandler<PartyChangedHandler>(ProjectsEvents.PartyChanged);
        services.AddIntegrationHandler<EmployeeChangedHandler>(ProjectsEvents.EmployeeChanged);
        services.AddIntegrationHandler<UseCases.Timesheets.EntryPostedHandler>(ProjectsEvents.EntryPosted);
        services.AddIntegrationHandler<UseCases.Timesheets.PostingRejectedHandler>(ProjectsEvents.PostingRejected);
        services.AddIntegrationHandler<UseCases.Costs.ClaimPostedHandler>(ProjectsEvents.ClaimPosted);
        services.AddIntegrationHandler<UseCases.Costs.PurchasePostedHandler>(ProjectsEvents.PurchasePosted);
        services.AddIntegrationHandler<UseCases.Billing.SalesPostedHandler>(ProjectsEvents.SalesPosted);
        services.AddIntegrationHandler<UseCases.Billing.SalesDraftRemovedHandler>(ProjectsEvents.SalesDraftRemoved);

        services.AddMediatorSourceGen();
        return services;
    }
}
