using ModularBlazor.Module.ERP.Projects.Admin.Pages;

namespace ModularBlazor.Module.ERP.Projects.Admin.Tests;

public sealed class TimesheetsPageTests : ProjectsTestContext
{
    private static string Sheet(string status, string lines = "", int version = 1, string extra = "") => $$"""
        { "id": 5, "companyCode": "HQ", "employeeNumber": "E-1", "employeeNameEn": "Omar", "employeeNameAr": "عمر", "weekStart": "2027-02-27", "weekEnd": "2027-03-05", "status": "{{status}}",
          "lines": [ {{lines}} ], "totalHours": 4, "createdAt": "2027-03-01T09:00:00+00:00", "createdBy": "ann", "submittedAt": null, "submittedBy": null, "decidedAt": null, "decidedBy": null,
          "rejectedReason": null, "ledgerStatus": "none", "ledgerEntry": null, "ledgerCode": null, "ledgerReason": null, "version": {{version}} {{extra}} }
        """;

    private const string OneLine = """{ "lineNumber": 1, "projectCode": "WEB", "taskNumber": 1, "date": "2027-03-01", "hours": 4, "note": null, "billable": true }""";

    public TimesheetsPageTests()
    {
        Api.Answers["/api/erp-projects/employees/HQ"] = """[ { "number": "E-1", "nameEn": "Omar", "nameAr": "عمر", "status": "active", "departmentPath": null, "canWork": true } ]""";
        Api.Answers["/api/erp-projects/projects/HQ"] = """
            [ { "id": 7, "companyCode": "HQ", "code": "WEB", "nameEn": "Website", "nameAr": "موقع", "customerCode": "C1", "managerNumber": "E-1", "billingType": "time-and-materials", "status": "active",
                "startDate": "2027-03-01", "endDate": null, "tasks": 1, "budgetHours": 40 } ]
            """;
        Api.Answers["/api/erp-projects/projects/HQ/7"] = """
            { "id": 7, "companyCode": "HQ", "code": "WEB", "nameEn": "Website", "nameAr": "موقع", "customerCode": "C1", "managerNumber": "E-1", "startDate": "2027-03-01", "endDate": null,
              "currency": "EGP", "billingType": "time-and-materials", "status": "active", "budgetHours": 40,
              "tasks": [ { "number": 1, "nameEn": "Design", "nameAr": "تصميم", "parentNumber": null, "budgetHours": 40, "isActive": true } ],
              "createdAt": "2027-03-01T09:00:00+00:00", "version": 2 }
            """;
        Api.Answers["/api/erp-projects/timesheets/HQ"] = "[]";
        Api.Answers["POST /api/erp-projects/timesheets/HQ/open"] = Sheet("draft");
    }

    private IRenderedComponent<Timesheets> OpenWeek()
    {
        var page = Render<Timesheets>();
        page.WaitForAssertion(() => page.Find("#rp-person").InnerHtml.ShouldContain("E-1"));
        page.Find("#rp-person").Change("E-1");
        page.Find("#rp-day").Change("2027-03-01");
        page.Find("#rp-open-form").Submit();
        page.WaitForAssertion(() => page.Find("#rp-sheet-card"));
        return page;
    }

    [Fact]
    public void OpeningAWeekSendsThePersonAndTheDayAndShowsTheDraftWithItsWeek() => InCulture("en", () =>
    {
        var page = OpenWeek();

        var body = Api.Bodies["POST /api/erp-projects/timesheets/HQ/open"];
        body.ShouldContain("\"employee\":\"E-1\"");
        body.ShouldContain("\"date\":\"2027-03-01\"");
        page.Find("#rp-sheet-status").TextContent.ShouldBe("Draft");
        page.Find("#rp-sheet-week").TextContent.ShouldBe("2027-02-27 - 2027-03-05");
        page.FindAll("#rp-save").Count.ShouldBe(1);
        page.FindAll("#rp-approve").Count.ShouldBe(0);
    });

    [Fact]
    public void ALineIsAddedWithTheTasksOfItsProjectAndSavedWithTheWholeWeek() => InCulture("en", () =>
    {
        Api.Answers["PUT /api/erp-projects/timesheets/HQ/5"] = Sheet("draft", OneLine, 2);
        var page = OpenWeek();

        page.Find("#rp-add-line").Click();
        page.WaitForAssertion(() => page.FindAll(".rp-line").Count.ShouldBe(1));
        page.Find(".rp-l-project").Change("WEB");
        page.Find(".rp-l-day").Change("2027-03-02");
        page.WaitForAssertion(() => page.Find(".rp-l-task").InnerHtml.ShouldContain("1 - Design"));
        page.Find(".rp-l-hours").Change("4");
        page.Find("#rp-save").Click();

        page.WaitForAssertion(() => Api.Bodies.ShouldContainKey("PUT /api/erp-projects/timesheets/HQ/5"));
        var body = Api.Bodies["PUT /api/erp-projects/timesheets/HQ/5"];
        body.ShouldContain("\"version\":1");
        body.ShouldContain("\"projectCode\":\"WEB\"");
        body.ShouldContain("\"taskNumber\":1");
        body.ShouldContain("\"hours\":4");
        body.ShouldContain("\"date\":\"2027-03-02\"");
        body.ShouldContain("\"billable\":true");
    });

    [Fact]
    public void SubmittingSavesFirstAndThenHandsTheSheetIn() => InCulture("en", () =>
    {
        Api.Answers["POST /api/erp-projects/timesheets/HQ/open"] = Sheet("draft", OneLine);
        Api.Answers["PUT /api/erp-projects/timesheets/HQ/5"] = Sheet("draft", OneLine, 2);
        Api.Answers["POST /api/erp-projects/timesheets/HQ/5/submit"] = Sheet("submitted", OneLine, 3, ", \"submittedBy\": \"ann\"").Replace("\"submittedBy\": null,", "");
        var page = OpenWeek();

        page.Find("#rp-submit").Click();

        page.WaitForAssertion(() => page.Find("#rp-sheet-status").TextContent.ShouldBe("Submitted"));
        Api.Bodies["POST /api/erp-projects/timesheets/HQ/5/submit"].ShouldContain("\"version\":2");
        page.FindAll("#rp-save").Count.ShouldBe(0);
        page.FindAll("#rp-approve").Count.ShouldBe(1);
        page.FindAll(".rp-l-hours").Count.ShouldBe(0);
    });

    [Fact]
    public void ASubmittedSheetCanBeApprovedOrRejectedWithAReason() => InCulture("en", () =>
    {
        Api.Answers["POST /api/erp-projects/timesheets/HQ/open"] = Sheet("submitted", OneLine, 3);
        Api.Answers["POST /api/erp-projects/timesheets/HQ/5/reject"] = Sheet("rejected", OneLine, 4, ", \"rejectedReason\": \"Wrong day\"").Replace("\"rejectedReason\": null,", "");
        var page = OpenWeek();

        page.Find("#rp-reject").Click();
        page.WaitForAssertion(() => page.Find("#rp-reject-form"));
        page.Find("#rp-reject-reason").Change("Wrong day");
        page.Find("#rp-reject-form").Submit();

        page.WaitForAssertion(() => page.Find("#rp-sheet-status").TextContent.ShouldBe("Rejected"));
        Api.Bodies["POST /api/erp-projects/timesheets/HQ/5/reject"].ShouldContain("\"reason\":\"Wrong day\"");
        page.FindAll("#rp-reopen").Count.ShouldBe(1);
    });

    [Fact]
    public void AnApprovedSheetOffersTheCostToFinanceUntilItIsSentAndShowsNoRate() => InCulture("en", () =>
    {
        Api.Answers["POST /api/erp-projects/timesheets/HQ/open"] = Sheet("approved", OneLine, 4);
        Api.Answers["POST /api/erp-projects/timesheets/HQ/5/send-to-ledger"] = Sheet("approved", OneLine, 5).Replace("\"ledgerStatus\": \"none\"", "\"ledgerStatus\": \"pending\"");
        var page = OpenWeek();

        page.FindAll(".rp-l-hours").Count.ShouldBe(0);
        page.Find("#rp-sheet-ledger").TextContent.ShouldBe("Not sent yet");
        page.Markup.ShouldNotContain("costRate");
        page.Find("#rp-ledger").Click();

        page.WaitForAssertion(() => page.Find("#rp-sheet-ledger").TextContent.ShouldBe("Waiting for Finance"));
        Api.Bodies["POST /api/erp-projects/timesheets/HQ/5/send-to-ledger"].ShouldContain("\"version\":4");
        page.FindAll("#rp-ledger").Count.ShouldBe(0);
    });

    [Fact]
    public void InArabicTheStatusAndTheWeekWordsAreArabic() => InCulture("ar", () =>
    {
        Api.Answers["POST /api/erp-projects/timesheets/HQ/open"] = Sheet("submitted", OneLine, 3);
        var page = OpenWeek();

        page.Find("#rp-sheet-status").TextContent.ShouldBe("مُسلَّم");
        page.Find("#rp-sheet-card").TextContent.ShouldContain("الأسبوع");
    });
}
