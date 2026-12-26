using ModularBlazor.Module.ERP.Projects.Admin.Pages;

namespace ModularBlazor.Module.ERP.Projects.Admin.Tests;

public sealed class SettingsPageTests : ProjectsTestContext
{
    public SettingsPageTests()
    {
        Api.Answers["/api/erp-projects/settings/HQ"] = """{ "companyCode": "HQ", "weekStartsOn": "saturday", "dailyCapHours": 12, "isDefault": true, "version": 0 }""";
        Api.Answers["PUT /api/erp-projects/settings/HQ"] = """{ "companyCode": "HQ", "weekStartsOn": "monday", "dailyCapHours": 8, "isDefault": false, "version": 0 }""";
    }

    [Fact]
    public void TheDefaultsAreShownAndSavingSendsTheDayTheCapAndVersionZero() => InCulture("en", () =>
    {
        var page = Render<Settings>();
        page.WaitForAssertion(() => page.Find("#rp-settings-default"));
        page.Find("#rp-week-start").GetAttribute("value").ShouldBe("saturday");
        page.Find("#rp-daily-cap").GetAttribute("value").ShouldBe("12");

        page.Find("#rp-week-start").Change("monday");
        page.Find("#rp-daily-cap").Change("8");
        page.Find("#rp-settings-form").Submit();

        page.WaitForAssertion(() => Api.Bodies.ShouldContainKey("PUT /api/erp-projects/settings/HQ"));
        var body = Api.Bodies["PUT /api/erp-projects/settings/HQ"];
        body.ShouldContain("\"weekStartsOn\":\"monday\"");
        body.ShouldContain("\"dailyCapHours\":8");
        body.ShouldContain("\"version\":0");
    });
}
