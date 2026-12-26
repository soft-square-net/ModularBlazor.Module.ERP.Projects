using ModularBlazor.Module.ERP.Projects.Admin.Pages;

namespace ModularBlazor.Module.ERP.Projects.Admin.Tests;

public sealed class ReportsPageTests : ProjectsTestContext
{
    public ReportsPageTests()
    {
        Api.Answers["/api/erp-projects/reports/HQ/margin"] = """
            { "companyCode": "HQ", "nameEn": "Nile Press", "nameAr": "دار النيل", "currency": "EGP", "from": "2027-01-01", "to": "2027-12-31",
              "rows": [ { "projectCode": "WEB", "nameEn": "Website", "nameAr": "موقع", "status": "active", "billingType": "time-and-materials", "budgetHours": 160, "bookedHours": 7, "billableHours": 4, "billedHours": 4,
                          "labour": 700, "expenses": 100, "purchases": 500, "cost": 1300, "billed": 1200, "margin": -100, "marginPercent": -8.33 },
                        { "projectCode": "OTHER", "nameEn": "Other", "nameAr": "آخر", "status": "active", "billingType": "internal", "budgetHours": 1, "bookedHours": 2, "billableHours": 0, "billedHours": 0,
                          "labour": 200, "expenses": 0, "purchases": 0, "cost": 200, "billed": 0, "margin": -200, "marginPercent": null } ],
              "bookedHours": 9, "billedHours": 4, "cost": 1500, "billed": 1200, "margin": -300 }
            """;
        Api.Answers["/api/erp-projects/reports/HQ/overruns"] = """
            { "companyCode": "HQ", "rows": [ { "projectCode": "OTHER", "projectNameEn": "Other", "projectNameAr": "آخر", "taskNumber": null, "taskNameEn": null, "taskNameAr": null, "budgetHours": 1, "bookedHours": 2, "overHours": 1, "overPercent": 100 },
                                              { "projectCode": "OTHER", "projectNameEn": "Other", "projectNameAr": "آخر", "taskNumber": 1, "taskNameEn": "Work", "taskNameAr": "عمل", "budgetHours": 1, "bookedHours": 2, "overHours": 1, "overPercent": 100 } ] }
            """;
        Api.Answers["/api/erp-projects/reports/HQ/people"] = """
            { "companyCode": "HQ", "from": "2027-01-01", "to": "2027-12-31", "projectCode": null,
              "rows": [ { "employeeNumber": "E-1", "nameEn": "Omar", "nameAr": "عمر", "weekStart": "2027-02-27", "hours": 9, "billableHours": 6 } ], "hours": 9, "billableHours": 6 }
            """;
        Api.Answers["/api/erp-projects/reports/HQ/margin/export"] = """{ "fileName": "project-margin-HQ-20270101-20271231.xlsx", "content": "UEs=" }""";
    }

    [Fact]
    public void TheMarginAndTheOverrunsAreShownWithTheirTotals() => InCulture("en", () =>
    {
        var page = Render<Reports>();

        page.WaitForAssertion(() => page.Find("#rp-overruns"));
        var rows = page.FindAll("#rp-margin tbody tr");
        rows.Count.ShouldBe(2);
        rows[0].TextContent.ShouldContain("WEB - Website");
        rows[0].TextContent.ShouldContain("1,300.00");
        rows[0].TextContent.ShouldContain("-8.33");
        rows[1].TextContent.ShouldContain("-");   // no billing, no percent
        page.Find("#rp-total-cost").TextContent.ShouldBe("1,500.00");
        page.Find("#rp-total-billed").TextContent.ShouldBe("1,200.00");
        page.Find("#rp-total-margin").TextContent.ShouldBe("-300.00");
        var over = page.FindAll("#rp-overruns tbody tr");
        over.Count.ShouldBe(2);
        over[0].TextContent.ShouldContain("(whole project)");
        over[1].TextContent.ShouldContain("1 - Work");
    });

    [Fact]
    public void TheHoursOfPeopleAreOnlyLoadedWhenAskedFor() => InCulture("en", () =>
    {
        var page = Render<Reports>();
        page.WaitForAssertion(() => page.Find("#rp-margin"));
        Api.Calls.ShouldNotContain(("GET", "/api/erp-projects/reports/HQ/people"));

        page.Find("#rp-people-form").Submit();

        page.WaitForAssertion(() => page.Find("#rp-people"));
        page.Find("#rp-people tbody tr").TextContent.ShouldContain("E-1 - Omar");
        page.Find("#rp-people tbody tr").TextContent.ShouldContain("2027-02-27");
    });

    [Fact]
    public void ExportingOffersTheWorkbookAsADownload() => InCulture("en", () =>
    {
        var page = Render<Reports>();
        page.WaitForAssertion(() => page.Find("#rp-margin"));

        page.Find("#rp-margin-card .rp-export-button").Click();

        page.WaitForAssertion(() => page.Find("#rp-margin-card a.rp-download"));
        var link = page.Find("#rp-margin-card a.rp-download");
        link.GetAttribute("download").ShouldBe("project-margin-HQ-20270101-20271231.xlsx");
        link.GetAttribute("href")!.ShouldEndWith("base64,UEs=");
    });

    [Fact]
    public void TheArabicScreenHasItsTitlesAndNames() => InCulture("ar", () =>
    {
        var page = Render<Reports>();

        page.WaitForAssertion(() => page.Find("#rp-margin"));
        page.Markup.ShouldContain("هامش كل مشروع");
        page.Markup.ShouldContain("ساعات فوق الميزانية");
        page.Markup.ShouldContain("موقع");
    });
}
