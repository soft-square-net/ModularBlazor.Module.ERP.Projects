using soft.square.net.ModularBlazor.Abstractions;
using soft.square.net.ModularBlazor.Abstractions.Shell;

// Default settings of this client module: read by the WebApi's client-modules core module when the file is uploaded.
// Open to every signed-in user: what each one may do is decided by the API (erp-projects.* permissions in the user's
// tenant), and the page shows its answer.
[assembly: ClientModule(Name = "Projects", Layout = "default", RoutePrefixes = new[] { "erp-projects" },
    Dependencies = new[] { "ModularBlazor.Module.ERP.Projects.Client" }, Styles = new[] { "erp-projects.css" })]

// Its group in the main menu. The title is English; i18n/ar.json translates it.
[assembly: MenuGroup("projects", "Projects", Icon = "chart-bar", Order = 59)]
[assembly: MenuLink("erp-projects-dashboard", "Dashboard", "erp-projects/dashboard", Parent = "projects", Order = 0)]
[assembly: MenuLink("erp-projects-projects", "Projects", "erp-projects/projects", Parent = "projects", Order = 1)]
[assembly: MenuLink("erp-projects-rates", "Rates", "erp-projects/rates", Parent = "projects", Order = 2)]
[assembly: MenuLink("erp-projects-timesheets", "Timesheets", "erp-projects/timesheets", Parent = "projects", Order = 3)]
[assembly: MenuLink("erp-projects-costs", "Costs", "erp-projects/costs", Parent = "projects", Order = 4)]
[assembly: MenuLink("erp-projects-milestones", "Milestones", "erp-projects/milestones", Parent = "projects", Order = 5)]
[assembly: MenuLink("erp-projects-billing", "Billing", "erp-projects/billing", Parent = "projects", Order = 6)]
[assembly: MenuLink("erp-projects-reports", "Reports", "erp-projects/reports", Parent = "projects", Order = 7)]
[assembly: MenuLink("erp-projects-settings", "Settings", "erp-projects/settings", Parent = "projects", Order = 8)]
