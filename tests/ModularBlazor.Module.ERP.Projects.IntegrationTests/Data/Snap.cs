using System.Text.Json;
using soft.square.net.WebApi.Contracts.Messaging;
using soft.square.net.WebApi.Data;
using ModularBlazor.Module.ERP.Projects.Core.BillingAggregate;
using ModularBlazor.Module.ERP.Projects.Core.CostAggregate;
using ModularBlazor.Module.ERP.Projects.Core.ProjectAggregate;
using ModularBlazor.Module.ERP.Projects.Core.TimesheetAggregate;
using ModularBlazor.Module.ERP.Projects.Infrastructure.Data;
using ModularBlazor.Module.ERP.Projects.UseCases.Reports;

namespace ModularBlazor.Module.ERP.Projects.IntegrationTests.Data;

/// <summary>Keeps what a handler published, as the platform's bus would be given it.</summary>
public sealed class RecordingEvents : IIntegrationEvents
{
    public List<(string Type, object Data, string Subject)> Sent { get; } = [];

    public IntegrationEnvelope Publish(string type, object data, string subject, string? unitPath = null, string? orgId = null)
    {
        Sent.Add((type, data, subject));
        return new IntegrationEnvelope(Guid.NewGuid(), type, "t", subject, DateTimeOffset.UnixEpoch, "x", "erp-projects", JsonSerializer.SerializeToElement(data, IntegrationEnvelope.JsonOptions));
    }

    /// <summary>The project events sent so far, in order.</summary>
    public IReadOnlyList<ProjectChanged> Projects => [.. Sent.Where(s => s.Type == "erp-projects.project-changed.v1").Select(s => (ProjectChanged)s.Data)];
}

/// <summary>The project snapshots service the handlers take, over the test's context.</summary>
public static class Snap
{
    public static ProjectSnapshots Of(ProjectsDbContext c, TimeProvider time, RecordingEvents? events = null) =>
        new(new EfRepository<Project>(c), new EfRepository<Timesheet>(c), new EfRepository<ProjectCost>(c), new EfRepository<BillingRun>(c), events ?? new RecordingEvents(), time);
}
