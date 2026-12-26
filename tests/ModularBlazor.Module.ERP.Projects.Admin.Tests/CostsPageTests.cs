using ModularBlazor.Module.ERP.Projects.Admin.Pages;

namespace ModularBlazor.Module.ERP.Projects.Admin.Tests;

public sealed class CostsPageTests : ProjectsTestContext
{
    public CostsPageTests()
    {
        Api.Answers["/api/erp-projects/costs/HQ/totals"] = """
            { "companyCode": "HQ", "year": 2027, "labour": 400, "expenses": 130, "purchases": 450, "total": 980,
              "rows": [ { "projectCode": "WEB", "nameEn": "Website", "nameAr": "موقع", "month": 3, "labour": 400, "expenses": 130, "purchases": 0, "total": 530 },
                        { "projectCode": "WEB", "nameEn": "Website", "nameAr": "موقع", "month": 4, "labour": 0, "expenses": 0, "purchases": 450, "total": 450 } ] }
            """;
        Api.Answers["/api/erp-projects/costs/HQ/documents"] = """
            [ { "projectCode": "WEB", "source": "expense-claim", "documentNumber": "EX-000007", "date": "2027-03-10", "amount": 130 },
              { "projectCode": "WEB", "source": "purchase-bill", "documentNumber": "DN-2027-000001", "date": "2027-04-09", "amount": -50 } ]
            """;
    }

    [Fact]
    public void TheTotalsAndTheDocumentsBehindThemAreShown() => InCulture("en", () =>
    {
        var page = Render<Costs>();

        page.WaitForAssertion(() => page.Find("#rp-docs"));
        page.Find("#rp-total-labour").TextContent.ShouldBe("400.00");
        page.Find("#rp-total-expenses").TextContent.ShouldBe("130.00");
        page.Find("#rp-total-purchases").TextContent.ShouldBe("450.00");
        page.Find("#rp-total-all").TextContent.ShouldBe("980.00");
        page.FindAll("#rp-docs tbody tr").Count.ShouldBe(2);
        page.FindAll("#rp-docs tbody tr")[0].TextContent.ShouldContain("Expense claim");
        page.FindAll("#rp-docs tbody tr")[1].TextContent.ShouldContain("-50.00");
    });

    [Fact]
    public void TheArabicScreenHasItsTitleAndLabels() => InCulture("ar", () =>
    {
        var page = Render<Costs>();

        page.WaitForAssertion(() => page.Find("#rp-docs"));
        page.Markup.ShouldContain("مطالبة مصروفات");
        page.Markup.ShouldContain("رمز المشروع");
    });
}
