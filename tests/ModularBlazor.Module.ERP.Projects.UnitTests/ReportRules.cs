using System.IO.Compression;
using System.Text;
using ModularBlazor.Module.ERP.Projects.UseCases.Reports;

namespace ModularBlazor.Module.ERP.Projects.UnitTests;

public sealed class ReportRules
{
    private static string Sheet1(byte[] workbook)
    {
        using var zip = new ZipArchive(new MemoryStream(workbook));
        using var reader = new StreamReader(zip.GetEntry("xl/worksheets/sheet1.xml")!.Open(), Encoding.UTF8);
        return reader.ReadToEnd();
    }

    [Theory]
    [InlineData(-100, 1200, -8.33)]
    [InlineData(1, 3, 33.33)]
    [InlineData(2, 3, 66.67)]
    public void APercentIsOfTheWholeAndRoundedToTwoDecimals(int part, int whole, double expected) =>
        Reports.Percent(part, whole).ShouldBe((decimal)expected);

    [Fact]
    public void NumbersAreWrittenAsNumbersAndTextAsEscapedTextNeverAsAFormula()
    {
        var bytes = WorkbookWriter.Write([new("Margin: [2027]", [new(["=1+1 & <b>", 1200.5m, 3, null], true)])], false);

        var xml = Sheet1(bytes);
        xml.ShouldContain("<t>=1+1 &amp; &lt;b&gt;</t>");
        xml.ShouldContain("<v>1200.5</v>");
        xml.ShouldNotContain("<f>");
        xml.ShouldNotContain("rightToLeft");
    }

    [Fact]
    public void ArabicWorkbooksRunRightToLeft() =>
        Sheet1(WorkbookWriter.Write([new("x", [new(["a"])])], true)).ShouldContain("rightToLeft=\"1\"");

    [Fact]
    public void TheMarginSheetHasEnglishOrArabicHeadingsAndATotalsRow()
    {
        var report = new ProjectMarginDto("HQ", "Nile Press", "دار النيل", "EGP", new DateOnly(2027, 1, 1), new DateOnly(2027, 12, 31),
            [new("WEB", "Website", "موقع", "active", "internal", 160, 7, 4, 4, 700, 100, 500, 1300, 1200, -100, -8.33m)], 7, 4, 1300, 1200, -100);

        var english = Reports.MarginSheets(report, false).Single();
        var arabic = Reports.MarginSheets(report, true).Single();

        english.Name.ShouldBe("Margin");
        arabic.Name.ShouldBe("الهامش");
        english.Rows[3].Cells[1].ShouldBe("Website");
        arabic.Rows[3].Cells[1].ShouldBe("موقع");
        english.Rows[^1].Bold.ShouldBeTrue();
        english.Rows[^1].Cells[^3].ShouldBe(1200m);
    }
}
