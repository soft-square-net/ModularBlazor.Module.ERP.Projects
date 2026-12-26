using Microsoft.EntityFrameworkCore;
using soft.square.net.WebApi.Contracts.Messaging;
using soft.square.net.WebApi.Data;
using ModularBlazor.Module.ERP.Projects.Core.EmployeeAggregate;
using ModularBlazor.Module.ERP.Projects.Core.PartyAggregate;
using ModularBlazor.Module.ERP.Projects.Infrastructure.Data;
using ModularBlazor.Module.ERP.Projects.UseCases;
using ModularBlazor.Module.ERP.Projects.UseCases.Employees;
using ModularBlazor.Module.ERP.Projects.UseCases.Parties;

namespace ModularBlazor.Module.ERP.Projects.IntegrationTests.Data;

/// <summary>The customer and employee copies, kept from MasterData's and HR's events, and the lists to pick from, on a real PostgreSQL built by the module's migrations.</summary>
public sealed class PartyAndEmployeeCopyTests(PostgreSqlDatabase database) : IClassFixture<PostgreSqlDatabase>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static IntegrationEnvelope Envelope(string type, string key, object data) =>
        new(Guid.NewGuid(), type, "copy", key, DateTimeOffset.UnixEpoch, "test", "erp", System.Text.Json.JsonSerializer.SerializeToElement(data, IntegrationEnvelope.JsonOptions));

    private static async Task HearParty(ProjectsDbContext context, PartyChanged p)
    {
        // The platform saves with the inbox row; the test saves in its place.
        await new PartyChangedHandler(new EfRepository<PartyCopy>(context)).HandleAsync(Envelope(ProjectsEvents.PartyChanged, $"party:{p.Code}", p), Ct);
        await context.SaveChangesAsync(Ct);
    }

    private static async Task HearEmployee(ProjectsDbContext context, EmployeeChanged e)
    {
        await new EmployeeChangedHandler(new EfRepository<EmployeeCopy>(context)).HandleAsync(Envelope(ProjectsEvents.EmployeeChanged, $"emp:{e.Number}", e), Ct);
        await context.SaveChangesAsync(Ct);
    }

    private static EmployeeChanged Emp(string number, string status, int version, string company = "HQ", DateOnly? left = null) =>
        new(company, number, "Mona " + number, "منى " + number, status, new DateOnly(2025, 1, 1), left, version, null, "Sales/Cairo");

    [Fact]
    public async Task ThePartyHandlerMakesTheCopyThenUpdatesItAndIgnoresAnOlderVersion()
    {
        await using var context = database.For("party1");

        await HearParty(context, new PartyChanged("c1", "Nile", "النيل", true, true, 1));
        await HearParty(context, new PartyChanged("C1", "Nile Press", "دار النيل", true, true, 3));
        await HearParty(context, new PartyChanged("C1", "Old", "قديم", false, false, 2));

        await using var read = database.For("party1");
        var copy = await read.Parties.SingleAsync(Ct);
        (copy.Code, copy.NameEn, copy.SourceVersion, copy.CanBeBilled).ShouldBe(("C1", "Nile Press", 3, true));
    }

    [Fact]
    public async Task TheCustomerListHoldsOnlyCustomersAndActiveOnlyDropsTheInactiveOnes()
    {
        await using var context = database.For("party2");
        await HearParty(context, new PartyChanged("A1", "Alpha", "ألفا", true, true, 1));
        await HearParty(context, new PartyChanged("B1", "Beta", "بيتا", true, false, 1));
        await HearParty(context, new PartyChanged("S1", "Supplier", "مورد", false, true, 1));
        var handler = new ListCustomersHandler(new EfRepository<PartyCopy>(context));

        (await handler.Handle(new ListCustomersQuery(null, false), Ct)).Value.Select(c => c.Code).ShouldBe(["A1", "B1"]);
        (await handler.Handle(new ListCustomersQuery(null, true), Ct)).Value.Select(c => c.Code).ShouldBe(["A1"]);
        (await handler.Handle(new ListCustomersQuery("بيتا", false), Ct)).Value.Select(c => c.Code).ShouldBe(["B1"]);
    }

    [Fact]
    public async Task TheEmployeeHandlerKeepsOneCopyPerCompanyAndNumberAndIgnoresAnOlderVersion()
    {
        await using var context = database.For("emp1");

        await HearEmployee(context, Emp("e1", "active", 1));
        await HearEmployee(context, Emp("E1", "left", 3, left: new DateOnly(2027, 2, 1)));
        await HearEmployee(context, Emp("E1", "active", 2));
        await HearEmployee(context, Emp("E1", "active", 1, company: "BR"));

        await using var read = database.For("emp1");
        (await read.Employees.OrderBy(e => e.CompanyCode).Select(e => new { e.CompanyCode, e.Status, e.SourceVersion, e.DepartmentPath }).ToListAsync(Ct))
            .Select(e => (e.CompanyCode, e.Status, e.SourceVersion, e.DepartmentPath)).ShouldBe([("BR", "active", 1, "Sales/Cairo"), ("HQ", "left", 3, "Sales/Cairo")]);
    }
}
