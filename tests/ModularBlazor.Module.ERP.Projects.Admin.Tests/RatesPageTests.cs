using ModularBlazor.Module.ERP.Projects.Admin.Pages;

namespace ModularBlazor.Module.ERP.Projects.Admin.Tests;

public sealed class RatesPageTests : ProjectsTestContext
{
    public RatesPageTests()
    {
        Api.Answers["/api/erp-projects/employees/HQ"] = """[ { "number": "E-1", "nameEn": "Omar", "nameAr": "عمر", "status": "active", "departmentPath": null, "canWork": true } ]""";
        Api.Answers["/api/erp-projects/projects/HQ"] = """
            [ { "id": 7, "companyCode": "HQ", "code": "WEB", "nameEn": "Website", "nameAr": "موقع", "customerCode": "C1", "managerNumber": "E-1", "billingType": "internal", "status": "active",
                "startDate": "2027-03-01", "endDate": null, "tasks": 1, "budgetHours": 40 } ]
            """;
        Api.Answers["/api/erp-projects/rates/HQ"] = """
            [ { "id": 1, "companyCode": "HQ", "employeeNumber": "E-1", "employeeNameEn": "Omar", "employeeNameAr": "عمر", "projectCode": null, "effectiveFrom": "2027-01-01", "costRate": 100, "billingRate": 300,
                "role": "Designer", "currency": "EGP", "canBeChanged": false, "createdAt": "2027-01-01T09:00:00+00:00", "createdBy": "ann", "version": 0 },
              { "id": 2, "companyCode": "HQ", "employeeNumber": "E-1", "employeeNameEn": "Omar", "employeeNameAr": "عمر", "projectCode": "WEB", "effectiveFrom": "2999-01-01", "costRate": 150, "billingRate": 400,
                "role": null, "currency": "EGP", "canBeChanged": true, "createdAt": "2027-01-01T09:00:00+00:00", "createdBy": "ann", "version": 2 } ]
            """;
        Api.Answers["POST /api/erp-projects/rates/HQ"] = """
            { "id": 3, "companyCode": "HQ", "employeeNumber": "E-1", "effectiveFrom": "2027-06-01", "costRate": 160, "billingRate": 410, "currency": "EGP", "canBeChanged": true,
              "createdAt": "2027-01-01T09:00:00+00:00", "version": 0 }
            """;
        Api.Created.Add("/api/erp-projects/rates/HQ");
        Api.Answers["PUT /api/erp-projects/rates/HQ/2"] = Api.Answers["POST /api/erp-projects/rates/HQ"];
    }

    private IRenderedComponent<Rates> Render()
    {
        var page = Render<Rates>();
        page.WaitForAssertion(() => page.Find("#rp-rates"));
        return page;
    }

    [Fact]
    public void TheTableShowsEveryRowAndOnlyOffersEditAndDeleteOnRowsThatCanBeChanged() => InCulture("en", () =>
    {
        var page = Render();

        page.FindAll("#rp-rates tbody tr").Select(r => r.GetAttribute("data-rate")).ShouldBe(["1", "2"]);
        page.Find("#rp-rates tr[data-rate='1']").TextContent.ShouldContain("Every project");
        page.Find("#rp-rates tr[data-rate='2']").TextContent.ShouldContain("WEB");
        page.FindAll("#rp-rates tr[data-rate='1'] button").Count.ShouldBe(0);
        page.FindAll("#rp-rates tr[data-rate='2'] button").Count.ShouldBe(2);
    });

    [Fact]
    public void TheNewRateFormSendsThePersonProjectAndBothRates() => InCulture("en", () =>
    {
        var page = Render();

        page.Find("#rp-new").Click();
        page.WaitForAssertion(() => page.Find("#rp-rate-form"));
        page.Find("#rp-r-employee").Change("E-1");
        page.Find("#rp-r-project").Change("WEB");
        page.Find("#rp-r-cost").Change("160");
        page.Find("#rp-r-billing").Change("410");
        page.Find("#rp-r-role").Change("Lead");
        page.Find("#rp-rate-form").Submit();

        page.WaitForAssertion(() => Api.Bodies.ShouldContainKey("POST /api/erp-projects/rates/HQ"));
        var body = Api.Bodies["POST /api/erp-projects/rates/HQ"];
        body.ShouldContain("\"employeeNumber\":\"E-1\"");
        body.ShouldContain("\"projectCode\":\"WEB\"");
        body.ShouldContain("\"costRate\":160");
        body.ShouldContain("\"billingRate\":410");
        body.ShouldContain("\"role\":\"Lead\"");
    });

    [Fact]
    public void EditingARowSendsOnlyTheAmountsAndTheRowVersion() => InCulture("en", () =>
    {
        var page = Render();

        page.Find("#rp-rates tr[data-rate='2'] .rp-r-edit").Click();
        page.WaitForAssertion(() => page.Find("#rp-rate-form"));
        page.Find("#rp-r-employee").HasAttribute("disabled").ShouldBeTrue();
        page.Find("#rp-r-from").HasAttribute("disabled").ShouldBeTrue();
        page.Find("#rp-r-cost").Change("155");
        page.Find("#rp-rate-form").Submit();

        page.WaitForAssertion(() => Api.Bodies.ShouldContainKey("PUT /api/erp-projects/rates/HQ/2"));
        var body = Api.Bodies["PUT /api/erp-projects/rates/HQ/2"];
        body.ShouldContain("\"version\":2");
        body.ShouldContain("\"costRate\":155");
        body.ShouldNotContain("employeeNumber");
    });

    [Fact]
    public void InArabicTheTableShowsTheArabicNameAndTheEveryProjectWords() => InCulture("ar", () =>
    {
        var page = Render();

        page.Find("#rp-rates tr[data-rate='1']").TextContent.ShouldContain("E-1 - عمر");
        page.Find("#rp-rates tr[data-rate='1']").TextContent.ShouldContain("كل المشاريع");
    });
}
