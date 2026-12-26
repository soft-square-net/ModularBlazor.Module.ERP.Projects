using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using ModularBlazor.Module.ERP.Projects.Admin.Pages;

namespace ModularBlazor.Module.ERP.Projects.Admin.Tests;

public sealed class BillingPageTests : ProjectsTestContext
{
    private const string Draft = """
        { "number": 1, "companyCode": "HQ", "projectCode": "WEB", "projectNameEn": "Website", "projectNameAr": "موقع", "customerCode": "C1", "status": "draft", "periodFrom": "2027-03-01", "periodTo": "2027-03-31",
          "invoiceDate": "2027-04-01", "reference": "PRJ:WEB:1", "net": 1500, "financeDocumentId": null, "invoiceNumber": null, "invoicedNet": null, "creditedNet": 0,
          "lines": [ { "lineNumber": 1, "description": "Design - Developer", "quantity": 5, "unitPrice": 300, "net": 1500 } ], "credits": [],
          "createdAt": "2027-04-01T09:00:00+00:00", "createdBy": "ann", "sentAt": null, "sentBy": null, "releasedAt": null, "releasedReason": null, "version": 0 }
        """;

    public BillingPageTests()
    {
        Api.Answers["/api/erp-projects/billing/HQ/runs"] = """
            [ { "number": 1, "projectCode": "WEB", "projectNameEn": "Website", "projectNameAr": "موقع", "status": "draft", "periodFrom": "2027-03-01", "periodTo": "2027-03-31", "invoiceDate": "2027-04-01", "net": 1500, "invoiceNumber": null, "version": 0 } ]
            """;
        Api.Answers["/api/erp-projects/billing/HQ/runs/1"] = Draft;
    }

    /// <summary>The page with run 1 open (MudTail's table cannot be clicked in a test, so the run is opened by its link).</summary>
    private IRenderedComponent<Billing> OpenRun()
    {
        Services.GetRequiredService<NavigationManager>().NavigateTo("/erp-projects/billing?run=1");
        var page = Render<Billing>();
        page.WaitForAssertion(() => page.Find("#rp-run-card"));
        return page;
    }

    [Fact]
    public void ARunIsShownWithItsLinesAndCanBeSentOrDiscardedWhileItIsADraft() => InCulture("en", () =>
    {
        var page = OpenRun();

        page.Find("#rp-run-status").TextContent.ShouldBe("Draft");
        page.Find("#rp-run-net").TextContent.ShouldBe("1,500.00");
        page.Find("#rp-run-reference").TextContent.ShouldBe("PRJ:WEB:1");
        page.FindAll("#rp-run-lines tbody tr").Count.ShouldBe(1);
        page.FindAll("#rp-run-lines tbody tr")[0].TextContent.ShouldContain("Design - Developer");
        page.Find("#rp-run-send");
        page.Find("#rp-run-discard");
    });

    [Fact]
    public void SendingPostsTheRunsVersionAndShowsTheDraftInFinance() => InCulture("en", () =>
    {
        Api.Answers["POST /api/erp-projects/billing/HQ/runs/1/send"] = Draft.Replace("\"status\": \"draft\"", "\"status\": \"drafted\"").Replace("\"financeDocumentId\": null", "\"financeDocumentId\": 101");
        var page = OpenRun();

        page.Find("#rp-run-send").Click();

        page.WaitForAssertion(() => page.Find("#rp-run-draft").TextContent.ShouldBe("101"));
        Api.Bodies["POST /api/erp-projects/billing/HQ/runs/1/send"].ShouldContain("\"version\":0");
        page.Find("#rp-run-status").TextContent.ShouldBe("Draft in Finance");
        page.FindAll("#rp-run-send").Count.ShouldBe(0);
    });

    [Fact]
    public void NewRunSendsTheProjectPeriodAndWhetherToBillCosts() => InCulture("en", () =>
    {
        Api.Created.Add("/api/erp-projects/billing/HQ/runs");
        Api.Answers["POST /api/erp-projects/billing/HQ/runs"] = Draft;
        var page = Render<Billing>();
        page.WaitForAssertion(() => page.Find("#rp-new"));

        page.Find("#rp-new").Click();
        page.Find("#rp-r-project").Change("web");
        page.Find("#rp-r-from").Change("2027-03-01");
        page.Find("#rp-r-to").Change("2027-03-31");
        page.Find("#rp-r-costs").Change(false);
        page.Find("#rp-run-form").Submit();

        page.WaitForAssertion(() => Api.Bodies.ShouldContainKey("POST /api/erp-projects/billing/HQ/runs"));
        var body = Api.Bodies["POST /api/erp-projects/billing/HQ/runs"];
        body.ShouldContain("\"projectCode\":\"web\"");
        body.ShouldContain("\"from\":\"2027-03-01\"");
        body.ShouldContain("\"to\":\"2027-03-31\"");
        body.ShouldContain("\"includeCosts\":false");
        page.WaitForAssertion(() => page.Find("#rp-run-card"));
    });

    [Fact]
    public void TheArabicScreenHasItsTitleAndLabels() => InCulture("ar", () =>
    {
        var page = Render<Billing>();
        page.WaitForAssertion(() => page.Find("#rp-runs-card"));
        page.Find("#rp-new").Click();

        page.Markup.ShouldContain("تشغيل فوترة جديد");
        page.Markup.ShouldContain("رمز المشروع");
    });
}
