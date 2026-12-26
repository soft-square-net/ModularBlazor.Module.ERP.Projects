using ModularBlazor.Module.ERP.Projects.UseCases.Rates;

namespace ModularBlazor.Module.ERP.Projects.Web.Endpoints;

/// <summary>The cost and billing rates of people, as dated rows. Typed here; never read from Payroll.</summary>
public static class RateEndpoints
{
    public sealed record NewRate(RateInput Input);
    public sealed record RateEdit(int Version, RateChange Change);

    public static void Map(IEndpointRouteBuilder group)
    {
        group.MapGet("/{company}", ListAsync).RequirePermission(ProjectsPermissions.RatesRead).WithName("Projects_ListRates");
        group.MapGet("/{company}/of-the-day", OfTheDayAsync).RequirePermission(ProjectsPermissions.RatesRead).WithName("Projects_GetRateOfTheDay");
        group.MapPost("/{company}", CreateAsync).RequirePermission(ProjectsPermissions.RatesWrite).WithName("Projects_CreateRate");
        group.MapPut("/{company}/{id:int}", UpdateAsync).RequirePermission(ProjectsPermissions.RatesWrite).WithName("Projects_UpdateRate");
        group.MapDelete("/{company}/{id:int}", DeleteAsync).RequirePermission(ProjectsPermissions.RatesWrite).WithName("Projects_DeleteRate");
    }

    /// <param name="employee">Only this person's rows.</param>
    /// <param name="project">Only this project's rows; an empty value lists only the default rows; left out, all.</param>
    private static async Task<Results<Ok<IReadOnlyList<RateDto>>, ProblemHttpResult>> ListAsync(string company, ISender sender, CancellationToken ct, string? employee = null, string? project = null) =>
        (await sender.Send(new ListRatesQuery(company, employee, project), ct)).ToOkResult();

    /// <param name="date">The day the hours were worked.</param>
    private static async Task<Results<Ok<RateOfTheDayDto>, ProblemHttpResult>> OfTheDayAsync(string company, string employee, DateOnly date, ISender sender, CancellationToken ct, string? project = null) =>
        (await sender.Send(new GetRateOfTheDayQuery(company, employee, project, date), ct)).ToOkResult();

    private static async Task<Results<Created<RateDto>, ProblemHttpResult>> CreateAsync(string company, NewRate b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new CreateRateCommand(company, b.Input), ct)).ToCreatedResult(x => $"rates/{x.CompanyCode}/{x.Id}");

    private static async Task<Results<Ok<RateDto>, ProblemHttpResult>> UpdateAsync(string company, int id, RateEdit b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new UpdateRateCommand(company, id, b.Version, b.Change), ct)).ToOkResult();

    private static async Task<Results<NoContent, ProblemHttpResult>> DeleteAsync(string company, int id, ISender sender, CancellationToken ct) =>
        (await sender.Send(new DeleteRateCommand(company, id), ct)).ToNoContentResult();
}
