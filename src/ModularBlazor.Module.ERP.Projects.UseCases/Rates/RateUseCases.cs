using ModularBlazor.Module.ERP.Projects.Core;
using ModularBlazor.Module.ERP.Projects.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Projects.Core.EmployeeAggregate;
using ModularBlazor.Module.ERP.Projects.Core.ProjectAggregate;
using ModularBlazor.Module.ERP.Projects.Core.RateAggregate;
using ModularBlazor.Module.ERP.Projects.UseCases.Companies;

namespace ModularBlazor.Module.ERP.Projects.UseCases.Rates;

/// <param name="ProjectCode">Null for the person's rate on any project that has none of its own.</param>
public sealed record RateDto(
    int Id, string CompanyCode, string EmployeeNumber, string? EmployeeNameEn, string? EmployeeNameAr, string? ProjectCode, DateOnly EffectiveFrom, decimal CostRate, decimal BillingRate,
    string? Role, string Currency, bool CanBeChanged, DateTimeOffset CreatedAt, string? CreatedBy, int Version);

/// <param name="ProjectCode">Left out for the person's default rate.</param>
public sealed record RateInput(string? EmployeeNumber, string? ProjectCode, DateOnly EffectiveFrom, decimal CostRate, decimal BillingRate, string? Role);

public sealed record RateChange(decimal CostRate, decimal BillingRate, string? Role);

internal sealed class RateReader(IReadRepository<EmployeeCopy> employees, TimeProvider clock)
{
    public DateOnly Today => DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);

    public async Task<IReadOnlyDictionary<string, EmployeeCopy>> EmployeesAsync(string company, IEnumerable<string> numbers, CancellationToken ct)
    {
        var wanted = numbers.Distinct().ToHashSet();
        return (await employees.ListAsync(new EmployeeCopiesSpec(company, null, false, 5000), ct)).Where(e => wanted.Contains(e.Number)).ToDictionary(e => e.Number);
    }

    public RateDto Dto(Rate r, string currency, IReadOnlyDictionary<string, EmployeeCopy> byNumber)
    {
        byNumber.TryGetValue(r.EmployeeNumber, out var employee);
        return new RateDto(r.Id, r.CompanyCode, r.EmployeeNumber, employee?.NameEn, employee?.NameAr, r.ProjectCode.Length == 0 ? null : r.ProjectCode, r.EffectiveFrom, r.CostRate, r.BillingRate,
            r.Role, currency, r.EffectiveFrom >= Today, r.CreatedAt, r.CreatedBy, r.Version);
    }
}

public sealed record ListRatesQuery(string Company, string? Employee, string? Project) : IQuery<Result<IReadOnlyList<RateDto>>>;

/// <summary>The company's rate rows, newest first within a person and project. <c>Project</c> left out lists all; an empty value lists only the defaults.</summary>
public sealed class ListRatesHandler(IReadRepository<Rate> rates, IReadRepository<EmployeeCopy> employees, CompanyDirectory companies, TimeProvider clock)
    : IQueryHandler<ListRatesQuery, Result<IReadOnlyList<RateDto>>>
{
    public async ValueTask<Result<IReadOnlyList<RateDto>>> Handle(ListRatesQuery query, CancellationToken ct)
    {
        var company = await companies.FindAsync(query.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, IReadOnlyList<RateDto>>();
        var found = await rates.ListAsync(new RatesSpec(company.Value.Code, query.Employee, query.Project), ct);
        var reader = new RateReader(employees, clock);
        var byNumber = await reader.EmployeesAsync(company.Value.Code, found.Select(r => r.EmployeeNumber), ct);
        return Result<IReadOnlyList<RateDto>>.Success([.. found.Select(r => reader.Dto(r, company.Value.BaseCurrency, byNumber))]);
    }
}

/// <summary>The rate that holds for a person on a project on a date, or none.</summary>
public sealed record RateOfTheDayDto(string EmployeeNumber, string? ProjectCode, DateOnly Date, bool Found, RateDto? Rate);

public sealed record GetRateOfTheDayQuery(string Company, string Employee, string? Project, DateOnly Date) : IQuery<Result<RateOfTheDayDto>>;

public sealed class GetRateOfTheDayHandler(IReadRepository<Rate> rates, IReadRepository<EmployeeCopy> employees, CompanyDirectory companies, TimeProvider clock)
    : IQueryHandler<GetRateOfTheDayQuery, Result<RateOfTheDayDto>>
{
    public async ValueTask<Result<RateOfTheDayDto>> Handle(GetRateOfTheDayQuery query, CancellationToken ct)
    {
        var company = await companies.FindAsync(query.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, RateOfTheDayDto>();
        var number = Rules.PartyCode(query.Employee);
        var project = string.IsNullOrWhiteSpace(query.Project) ? "" : Rules.Code(query.Project);
        var found = Rate.Of(await rates.ListAsync(new RatesOfEmployeeSpec(company.Value.Code, number), ct), number, project, query.Date);
        var reader = new RateReader(employees, clock);
        return new RateOfTheDayDto(number, project.Length == 0 ? null : project, query.Date, found is not null,
            found is null ? null : reader.Dto(found, company.Value.BaseCurrency, await reader.EmployeesAsync(company.Value.Code, [number], ct)));
    }
}

public sealed record CreateRateCommand(string Company, RateInput Input) : ICommand<Result<RateDto>>;

/// <summary>Adds a rate row for a person (and a project, or none) from a date. A second row for the same person, project and date is refused.</summary>
public sealed class CreateRateHandler(
    IRepository<Rate> rates, IReadRepository<EmployeeCopy> employees, IReadRepository<Project> projects, CompanyDirectory companies, IAccessScopes access, TimeProvider clock)
    : ICommandHandler<CreateRateCommand, Result<RateDto>>
{
    public async ValueTask<Result<RateDto>> Handle(CreateRateCommand command, CancellationToken ct)
    {
        var company = await companies.FindAsync(command.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, RateDto>();
        var input = command.Input;
        var number = Rules.PartyCode(input.EmployeeNumber);
        var employee = await employees.FirstOrDefaultAsync(new EmployeeCopyByNumberSpec(company.Value.Code, number), ct);
        if (employee is null) return Result<RateDto>.NotFound($"There is no employee {number} in {company.Value.Code}.");
        Project? project = null;
        if (!string.IsNullOrWhiteSpace(input.ProjectCode))
        {
            project = await projects.FirstOrDefaultAsync(new ProjectByCodeSpec(company.Value.Code, Rules.Code(input.ProjectCode)), ct);
            if (project is null) return Result<RateDto>.NotFound($"There is no project {input.ProjectCode} in {company.Value.Code}.");
        }
        if (await rates.FirstOrDefaultAsync(new RateOnDateSpec(company.Value.Code, number, project?.Code ?? "", input.EffectiveFrom), ct) is not null)
            return Result<RateDto>.Conflict($"{number} already has a rate from {input.EffectiveFrom:yyyy-MM-dd}{(project is null ? "" : $" on {project.Code}")}; change that one or choose another date.");
        var rate = Rate.Create(employee, project, input.EffectiveFrom, input.CostRate, input.BillingRate, input.Role, access.UserId, clock.GetUtcNow());
        await rates.AddAsync(rate, ct);
        var reader = new RateReader(employees, clock);
        return reader.Dto(rate, company.Value.BaseCurrency, new Dictionary<string, EmployeeCopy> { [employee.Number] = employee });
    }
}

public sealed record UpdateRateCommand(string Company, int Id, int Version, RateChange Change) : ICommand<Result<RateDto>>;

/// <summary>Changes the amounts and role of a row that takes effect today or later. Who, which project and from when do not change (add a new row).</summary>
public sealed class UpdateRateHandler(IRepository<Rate> rates, IReadRepository<EmployeeCopy> employees, CompanyDirectory companies, TimeProvider clock) : ICommandHandler<UpdateRateCommand, Result<RateDto>>
{
    public async ValueTask<Result<RateDto>> Handle(UpdateRateCommand command, CancellationToken ct)
    {
        var company = await companies.FindAsync(command.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, RateDto>();
        var rate = await rates.FirstOrDefaultAsync(new RateByIdSpec(company.Value.Code, command.Id), ct);
        if (rate is null) return Result<RateDto>.NotFound($"There is no rate {command.Id} in {command.Company}.");
        if (rate.Version != command.Version) return Result<RateDto>.Conflict(Stale.Message($"The rate of {rate.EmployeeNumber}"));
        var reader = new RateReader(employees, clock);
        rate.Change(command.Change.CostRate, command.Change.BillingRate, command.Change.Role, reader.Today);
        await rates.UpdateAsync(rate, ct);
        return reader.Dto(rate, company.Value.BaseCurrency, await reader.EmployeesAsync(company.Value.Code, [rate.EmployeeNumber], ct));
    }
}

public sealed record DeleteRateCommand(string Company, int Id) : ICommand<Result>;

/// <summary>Deletes a row that takes effect today or later; an earlier one is history.</summary>
public sealed class DeleteRateHandler(IRepository<Rate> rates, TimeProvider clock) : ICommandHandler<DeleteRateCommand, Result>
{
    public async ValueTask<Result> Handle(DeleteRateCommand command, CancellationToken ct)
    {
        var rate = await rates.FirstOrDefaultAsync(new RateByIdSpec(Rules.PartyCode(command.Company), command.Id), ct);
        if (rate is null) return Result.NotFound($"There is no rate {command.Id} in {command.Company}.");
        rate.EnsureEditable(DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime));
        await rates.DeleteAsync(rate, ct);
        return Result.Success();
    }
}
