using Ardalis.Specification;
using ModularBlazor.Module.ERP.Projects.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Projects.Core.ProjectAggregate;
using ModularBlazor.Module.ERP.Projects.Core.TimesheetAggregate;
using ModularBlazor.Module.ERP.Projects.UseCases;
using ModularBlazor.Module.ERP.Projects.UseCases.Companies;
using ModularBlazor.Module.ERP.Projects.UseCases.Dashboard;

namespace ModularBlazor.Module.ERP.Projects.UnitTests;

public sealed class DashboardQuery
{
    private sealed class Clock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2027, 3, 15, 9, 0, 0, TimeSpan.Zero);
    }

    private static GetDashboardHandler Handler(CompanyCopy? known, CompanyInfo? atMasterData = null)
    {
        var copies = Substitute.For<IRepository<CompanyCopy>>();
        copies.FirstOrDefaultAsync(Arg.Any<ISpecification<CompanyCopy>>(), Arg.Any<CancellationToken>()).Returns(known);
        var lookup = Substitute.For<ICompanyLookup>();
        lookup.FindAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(atMasterData);
        var projects = Substitute.For<IReadRepository<Project>>();
        projects.ListAsync(Arg.Any<ISpecification<Project>>(), Arg.Any<CancellationToken>()).Returns(new List<Project>());
        var sheets = Substitute.For<IReadRepository<Timesheet>>();
        sheets.ListAsync(Arg.Any<ISpecification<Timesheet>>(), Arg.Any<CancellationToken>()).Returns(new List<Timesheet>());
        return new GetDashboardHandler(new CompanyDirectory(copies, lookup), projects, sheets, new Clock());
    }

    [Fact]
    public async Task AKnownCompanyGivesItsHeaderAndThreeTilesAtZero()
    {
        var result = await Handler(CompanyCopy.Create("HQ", "Nile Press", "دار النيل", "EGP", true, 1)).Handle(new GetDashboardQuery("hq"), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        (result.Value.CompanyCode, result.Value.NameEn, result.Value.BaseCurrency, result.Value.Tiles.Count).ShouldBe(("HQ", "Nile Press", "EGP", 3));
        result.Value.Tiles.Select(t => (t.Code, t.Value)).ShouldBe([("active-projects", "0"), ("hours-month", "0"), ("overruns", "0")]);
        result.Value.GeneratedAt.ShouldBe(new DateTimeOffset(2027, 3, 15, 9, 0, 0, TimeSpan.Zero));
    }

    [Fact]
    public async Task AnUnknownCompanyIsNotFound()
    {
        var result = await Handler(null).Handle(new GetDashboardQuery("NOPE"), CancellationToken.None);

        result.Status.ShouldBe(ResultStatus.NotFound);
    }
}
