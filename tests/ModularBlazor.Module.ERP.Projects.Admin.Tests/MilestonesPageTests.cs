using ModularBlazor.Module.ERP.Projects.Admin.Pages;

namespace ModularBlazor.Module.ERP.Projects.Admin.Tests;

public sealed class MilestonesPageTests : ProjectsTestContext
{
    public MilestonesPageTests()
    {
        Api.Answers["/api/erp-projects/milestones/HQ/WEB"] = """
            [ { "number": 1, "projectCode": "WEB", "nameEn": "Design signed off", "nameAr": "اعتماد التصميم", "amount": 5000, "dueDate": "2027-04-01", "status": "done", "doneAt": "2027-04-02T09:00:00+00:00", "doneBy": "sara", "billed": true, "runNumber": 3, "version": 1 },
              { "number": 2, "projectCode": "WEB", "nameEn": "Go live", "nameAr": "الإطلاق", "amount": 7000, "dueDate": "2027-06-01", "status": "open", "doneAt": null, "doneBy": null, "billed": false, "runNumber": null, "version": 0 } ]
            """;
    }

    private IRenderedComponent<Milestones> Show()
    {
        var page = Render<Milestones>();
        page.WaitForAssertion(() => page.Find("#rp-f-project"));
        page.Find("#rp-f-project").Change("WEB");
        page.Find("#rp-filter").Submit();
        page.WaitForAssertion(() => page.Find("#rp-milestones"));
        return page;
    }

    [Fact]
    public void TheMilestonesAreListedAndOnlyTheOpenOneOffersToMarkItDone() => InCulture("en", () =>
    {
        var page = Show();

        var rows = page.FindAll("#rp-milestones tbody tr");
        rows.Count.ShouldBe(2);
        rows[0].TextContent.ShouldContain("In run 3");
        rows[0].QuerySelectorAll("button").Length.ShouldBe(0);   // done and billed: nothing to do until its run is released
        rows[1].TextContent.ShouldContain("Open");
        rows[1].QuerySelectorAll("button").Select(b => b.TextContent.Trim()).ShouldBe(["Mark done", "Change", "Delete"]);
    });

    [Fact]
    public void MarkingOneDonePostsItsVersion() => InCulture("en", () =>
    {
        Api.Answers["POST /api/erp-projects/milestones/HQ/WEB/2/done"] = """{ "number": 2, "projectCode": "WEB", "nameEn": "Go live", "nameAr": "الإطلاق", "amount": 7000, "dueDate": "2027-06-01", "status": "done", "doneAt": null, "doneBy": "sara", "billed": false, "runNumber": null, "version": 1 }""";
        var page = Show();

        page.FindAll("#rp-milestones tbody tr")[1].QuerySelectorAll("button")[0].Click();

        page.WaitForAssertion(() => Api.Bodies.ShouldContainKey("POST /api/erp-projects/milestones/HQ/WEB/2/done"));
        Api.Bodies["POST /api/erp-projects/milestones/HQ/WEB/2/done"].ShouldContain("\"version\":0");
    });

    [Fact]
    public void ANewMilestoneSendsItsNameAmountAndDueDate() => InCulture("en", () =>
    {
        Api.Created.Add("/api/erp-projects/milestones/HQ/WEB");
        Api.Answers["POST /api/erp-projects/milestones/HQ/WEB"] = """{ "number": 3, "projectCode": "WEB", "nameEn": "Training", "nameAr": "Training", "amount": 900, "dueDate": "2027-07-01", "status": "open", "doneAt": null, "doneBy": null, "billed": false, "runNumber": null, "version": 0 }""";
        var page = Show();

        page.Find("#rp-new").Click();
        page.Find("#rp-m-en").Change("Training");
        page.Find("#rp-m-amount").Change("900");
        page.Find("#rp-m-due").Change("2027-07-01");
        page.Find("#rp-milestone-form").Submit();

        page.WaitForAssertion(() => Api.Bodies.ShouldContainKey("POST /api/erp-projects/milestones/HQ/WEB"));
        var body = Api.Bodies["POST /api/erp-projects/milestones/HQ/WEB"];
        body.ShouldContain("\"nameEn\":\"Training\"");
        body.ShouldContain("\"amount\":900");
        body.ShouldContain("\"dueDate\":\"2027-07-01\"");
    });

    [Fact]
    public void TheArabicScreenShowsTheArabicNames() => InCulture("ar", () =>
    {
        var page = Show();

        page.Markup.ShouldContain("اعتماد التصميم");
        page.Markup.ShouldContain("تحديد كمنجزة");
    });
}
