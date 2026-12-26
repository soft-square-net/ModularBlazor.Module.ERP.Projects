using ModularBlazor.Module.ERP.Projects.UseCases.Settings;
using ModularBlazor.Module.ERP.Projects.UseCases.Timesheets;

namespace ModularBlazor.Module.ERP.Projects.Web.Endpoints;

/// <summary>Weekly timesheets: open a week, write its lines, submit, approve or reject, and send the cost to Finance.</summary>
public static class TimesheetEndpoints
{
    public sealed record OpenBody(string Employee, DateOnly Date);
    public sealed record SaveBody(int Version, IReadOnlyList<TimesheetLineInput> Lines);
    public sealed record VersionBody(int Version);
    public sealed record RejectBody(int Version, string? Reason);

    public static void Map(IEndpointRouteBuilder group)
    {
        group.MapGet("/{company}", ListAsync).RequirePermission(ProjectsPermissions.TimesheetsRead).WithName("Projects_ListTimesheets");
        group.MapGet("/{company}/{id:int}", GetAsync).RequirePermission(ProjectsPermissions.TimesheetsRead).WithName("Projects_GetTimesheet");
        group.MapPost("/{company}/open", OpenAsync).RequirePermission(ProjectsPermissions.TimesheetsWrite).WithName("Projects_OpenTimesheet");
        group.MapPut("/{company}/{id:int}", SaveAsync).RequirePermission(ProjectsPermissions.TimesheetsWrite).WithName("Projects_SaveTimesheet");
        group.MapDelete("/{company}/{id:int}", DeleteAsync).RequirePermission(ProjectsPermissions.TimesheetsWrite).WithName("Projects_DeleteTimesheet");
        group.MapPost("/{company}/{id:int}/submit", SubmitAsync).RequirePermission(ProjectsPermissions.TimesheetsWrite).WithName("Projects_SubmitTimesheet");
        group.MapPost("/{company}/{id:int}/reopen", ReopenAsync).RequirePermission(ProjectsPermissions.TimesheetsWrite).WithName("Projects_ReopenTimesheet");
        group.MapPost("/{company}/{id:int}/approve", ApproveAsync).RequirePermission(ProjectsPermissions.TimesheetsApprove).WithName("Projects_ApproveTimesheet");
        group.MapPost("/{company}/{id:int}/reject", RejectAsync).RequirePermission(ProjectsPermissions.TimesheetsApprove).WithName("Projects_RejectTimesheet");
        group.MapPost("/{company}/{id:int}/send-to-ledger", SendToLedgerAsync).RequirePermission(ProjectsPermissions.TimesheetsApprove).WithName("Projects_SendTimesheetToLedger");
    }

    /// <param name="status">draft, submitted, approved or rejected.</param>
    /// <param name="from">Weeks starting on or after this day.</param>
    /// <param name="to">Weeks starting on or before this day.</param>
    private static async Task<Results<Ok<IReadOnlyList<TimesheetSummaryDto>>, ProblemHttpResult>> ListAsync(
        string company, ISender sender, CancellationToken ct, string? employee = null, string? status = null, DateOnly? from = null, DateOnly? to = null) =>
        (await sender.Send(new ListTimesheetsQuery(company, employee, status, from, to), ct)).ToOkResult();

    private static async Task<Results<Ok<TimesheetDto>, ProblemHttpResult>> GetAsync(string company, int id, ISender sender, CancellationToken ct) =>
        (await sender.Send(new GetTimesheetQuery(company, id), ct)).ToOkResult();

    /// <summary>The sheet of the week the date falls in, made as a draft if there is none.</summary>
    private static async Task<Results<Ok<TimesheetDto>, ProblemHttpResult>> OpenAsync(string company, OpenBody b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new OpenTimesheetCommand(company, b.Employee, b.Date), ct)).ToOkResult();

    private static async Task<Results<Ok<TimesheetDto>, ProblemHttpResult>> SaveAsync(string company, int id, SaveBody b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new SaveTimesheetCommand(company, id, b.Version, b.Lines), ct)).ToOkResult();

    private static async Task<Results<NoContent, ProblemHttpResult>> DeleteAsync(string company, int id, ISender sender, CancellationToken ct) =>
        (await sender.Send(new DeleteTimesheetCommand(company, id), ct)).ToNoContentResult();

    private static async Task<Results<Ok<TimesheetDto>, ProblemHttpResult>> SubmitAsync(string company, int id, VersionBody b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new MoveTimesheetCommand(company, id, b.Version, TimesheetStep.Submit), ct)).ToOkResult();

    private static async Task<Results<Ok<TimesheetDto>, ProblemHttpResult>> ReopenAsync(string company, int id, VersionBody b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new MoveTimesheetCommand(company, id, b.Version, TimesheetStep.Reopen), ct)).ToOkResult();

    private static async Task<Results<Ok<TimesheetDto>, ProblemHttpResult>> ApproveAsync(string company, int id, VersionBody b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new MoveTimesheetCommand(company, id, b.Version, TimesheetStep.Approve), ct)).ToOkResult();

    private static async Task<Results<Ok<TimesheetDto>, ProblemHttpResult>> RejectAsync(string company, int id, RejectBody b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new MoveTimesheetCommand(company, id, b.Version, TimesheetStep.Reject, b.Reason), ct)).ToOkResult();

    private static async Task<Results<Ok<TimesheetDto>, ProblemHttpResult>> SendToLedgerAsync(string company, int id, VersionBody b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new SendTimesheetToLedgerCommand(company, id, b.Version), ct)).ToOkResult();
}

/// <summary>A company's timesheet settings: the day the week starts on and the daily cap of hours.</summary>
public static class SettingsEndpoints
{
    public static void Map(IEndpointRouteBuilder group)
    {
        group.MapGet("/{company}", GetAsync).RequirePermission(ProjectsPermissions.Read).WithName("Projects_GetSettings");
        group.MapPut("/{company}", UpdateAsync).RequirePermission(ProjectsPermissions.SettingsWrite).WithName("Projects_UpdateSettings");
    }

    private static async Task<Results<Ok<SettingsDto>, ProblemHttpResult>> GetAsync(string company, ISender sender, CancellationToken ct) =>
        (await sender.Send(new GetSettingsQuery(company), ct)).ToOkResult();

    private static async Task<Results<Ok<SettingsDto>, ProblemHttpResult>> UpdateAsync(string company, SettingsInput input, ISender sender, CancellationToken ct) =>
        (await sender.Send(new UpdateSettingsCommand(company, input), ct)).ToOkResult();
}
