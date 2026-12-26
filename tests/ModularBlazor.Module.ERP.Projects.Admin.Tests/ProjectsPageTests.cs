using ModularBlazor.Module.ERP.Projects.Admin.Pages;

namespace ModularBlazor.Module.ERP.Projects.Admin.Tests;

public sealed class ProjectsPageTests : ProjectsTestContext
{
    private const string Project = """
        { "id": 7, "companyCode": "HQ", "code": "WEB", "nameEn": "Website", "nameAr": "موقع", "customerCode": "C1", "customerNameEn": "Nile", "customerNameAr": "النيل",
          "managerNumber": "E-1", "managerNameEn": "Omar", "managerNameAr": "عمر", "startDate": "2027-03-01", "endDate": null, "currency": "EGP", "billingType": "time-and-materials",
          "status": "draft", "budgetHours": 50,
          "tasks": [ { "number": 1, "nameEn": "Design", "nameAr": "تصميم", "parentNumber": null, "budgetHours": 40, "isActive": true },
                     { "number": 2, "nameEn": "Mockups", "nameAr": "نماذج", "parentNumber": 1, "budgetHours": 10, "isActive": false } ],
          "createdAt": "2027-03-01T09:00:00+00:00", "createdBy": "ann", "activatedAt": null, "closedAt": null, "closedBy": null, "closedReason": null, "version": 3 }
        """;

    public ProjectsPageTests()
    {
        Api.Answers["/api/erp-projects/projects/HQ"] = "[]";
        Api.Answers["/api/erp-projects/projects/HQ/7"] = Project;
        Api.Answers["/api/erp-projects/customers"] = """[ { "code": "C1", "nameEn": "Nile", "nameAr": "النيل", "isActive": true } ]""";
        Api.Answers["/api/erp-projects/employees/HQ"] = """[ { "number": "E-1", "nameEn": "Omar", "nameAr": "عمر", "status": "active", "departmentPath": null, "canWork": true } ]""";
        Api.Answers["POST /api/erp-projects/projects/HQ"] = Project;
        Api.Created.Add("/api/erp-projects/projects/HQ");
    }

    private IRenderedComponent<ProjectList> Render()
    {
        var page = Render<ProjectList>();
        page.WaitForAssertion(() => Api.Calls.ShouldContain(("GET", "/api/erp-projects/projects/HQ")));
        return page;
    }

    private void FillAndSave(IRenderedComponent<ProjectList> page, string billing)
    {
        page.Find("#rp-new").Click();
        page.WaitForAssertion(() => page.Find("#rp-project-form"));
        page.Find("#rp-p-code").Change("web");
        page.Find("#rp-p-en").Change("Website");
        page.Find("#rp-p-billing").Change(billing);
        if (billing != "internal") page.Find("#rp-p-customer").Change("C1");
        page.Find("#rp-p-manager").Change("E-1");
        page.Find("#rp-project-form").Submit();
    }

    [Fact]
    public void TheNewProjectFormSendsTheProjectAndShowsItsCardAsADraft() => InCulture("en", () =>
    {
        var page = Render();

        FillAndSave(page, "time-and-materials");

        page.WaitForAssertion(() => page.Find("#rp-project-status").TextContent.ShouldBe("Draft"));
        var body = Api.Bodies["POST /api/erp-projects/projects/HQ"];
        body.ShouldContain("\"code\":\"web\"");
        body.ShouldContain("\"billingType\":\"time-and-materials\"");
        body.ShouldContain("\"customerCode\":\"C1\"");
        body.ShouldContain("\"managerNumber\":\"E-1\"");
        page.Find("#rp-project-manager").TextContent.ShouldBe("E-1 - Omar");
        page.Find("#rp-project-budget").TextContent.ShouldBe("50");
    });

    [Fact]
    public void AnInternalProjectHasNoCustomerPickerAndSendsNoCustomer() => InCulture("en", () =>
    {
        var page = Render();

        page.Find("#rp-new").Click();
        page.WaitForAssertion(() => page.Find("#rp-project-form"));
        page.FindAll("#rp-p-customer").Count.ShouldBe(1);
        page.Find("#rp-p-billing").Change("internal");
        page.FindAll("#rp-p-customer").Count.ShouldBe(0);
        page.Find("#rp-p-code").Change("hr-1");
        page.Find("#rp-p-manager").Change("E-1");
        page.Find("#rp-project-form").Submit();

        page.WaitForAssertion(() => Api.Bodies.ShouldContainKey("POST /api/erp-projects/projects/HQ"));
        Api.Bodies["POST /api/erp-projects/projects/HQ"].ShouldContain("\"billingType\":\"internal\"");
        Api.Bodies["POST /api/erp-projects/projects/HQ"].ShouldNotContain("\"customerCode\":\"C1\"");
    });

    [Fact]
    public void TheCardListsTasksUnderTheirParentWithSwitchedOffOnesMarkedAndOffersTheDraftMoves() => InCulture("en", () =>
    {
        var page = Render();
        FillAndSave(page, "time-and-materials");
        page.WaitForAssertion(() => page.Find("#rp-tasks"));

        page.FindAll("#rp-tasks tbody tr").Select(r => r.GetAttribute("data-task")).ShouldBe(["1", "2"]);
        page.Find("#rp-tasks tr[data-task='2']").ClassList.ShouldContain("rp-off");
        page.Find("#rp-tasks tr[data-task='2']").ClassList.ShouldContain("rp-child");
        page.FindAll("#rp-activate").Count.ShouldBe(1);
        page.FindAll("#rp-delete").Count.ShouldBe(1);
        page.FindAll("#rp-hold").Count.ShouldBe(0);
    });

    [Fact]
    public void AddingATaskSendsTheProjectVersionAndTheTask() => InCulture("en", () =>
    {
        Api.Answers["POST /api/erp-projects/projects/HQ/7/tasks"] = Project;
        var page = Render();
        FillAndSave(page, "time-and-materials");
        page.WaitForAssertion(() => page.Find("#rp-add-task"));
        page.Find("#rp-add-task").Click();

        page.WaitForAssertion(() => page.Find("#rp-task-form"));
        page.Find("#rp-t-en").Change("Testing");
        page.Find("#rp-t-hours").Change("12.5");
        page.Find("#rp-task-form").Submit();

        page.WaitForAssertion(() => Api.Bodies.ShouldContainKey("POST /api/erp-projects/projects/HQ/7/tasks"));
        var body = Api.Bodies["POST /api/erp-projects/projects/HQ/7/tasks"];
        body.ShouldContain("\"version\":3");
        body.ShouldContain("\"nameEn\":\"Testing\"");
        body.ShouldContain("\"budgetHours\":12.5");
    });

    [Fact]
    public void InArabicTheCardShowsTheArabicNamesAndStatus() => InCulture("ar", () =>
    {
        var page = Render();
        FillAndSave(page, "time-and-materials");

        page.WaitForAssertion(() => page.Find("#rp-project-status").TextContent.ShouldBe("مسودة"));
        page.Find("#rp-project-manager").TextContent.ShouldBe("E-1 - عمر");
        page.Find("#rp-project-customer").TextContent.ShouldBe("C1 - النيل");
        page.Find("#rp-project-billing").TextContent.ShouldBe("الوقت والمواد");
    });
}
