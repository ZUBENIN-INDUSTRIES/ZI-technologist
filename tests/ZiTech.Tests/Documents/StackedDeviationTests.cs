using ClosedXML.Excel;
using ZiTech.Core.Model;
using ZiTech.Core.Text;
using ZiTech.Documents;

namespace ZiTech.Tests.Documents;

/// <summary>Отклонения размера в картах — столбиком (верхний и нижний индекс), а не через «/»; курсив шрифта карт в PDF.</summary>
public sealed class StackedDeviationTests
{
    private static DimensionObj K6() => new() { Nominal = 30, Diameter = true, Deviation = "k", Grade = 6, Upper = 0.015, Lower = 0.002 };

    [Fact]
    public void Dimension_prints_deviations_stacked_only_when_asked()
    {
        var d = K6();
        Assert.Equal("⌀30k6(+0,015/+0,002)", d.Render(new TextRenderOptions()));
        var stacked = d.Render(new TextRenderOptions { StackedDeviations = true });
        Assert.Equal("⌀30k6(" + StackedText.Make("+0,015", "+0,002") + ")", stacked);
        Assert.Equal("⌀30k6(+0,015/+0,002)", StackedText.Flatten(stacked));
        var pieces = StackedText.Split(stacked);
        Assert.Equal(3, pieces.Count);
        Assert.Equal(("+0,015", "+0,002"), (pieces[1].Upper, pieces[1].Lower));
    }

    [Fact]
    public void Symmetric_stays_inline_and_zero_deviation_keeps_its_place()
    {
        var o = new TextRenderOptions { StackedDeviations = true };
        Assert.Equal("50±0,2", new DimensionObj { Nominal = 50, Upper = 0.2, Lower = -0.2 }.Render(o));
        // h12: верхнее 0 не пишется, нижнее остаётся внизу
        var h = new DimensionObj { Nominal = 25, Diameter = true, Deviation = "h", Grade = 12, Upper = 0, Lower = -0.21 }.Render(o);
        Assert.Equal("⌀25h12(" + StackedText.Make("", "−0,21") + ")", h);
        Assert.Equal("⌀25h12(−0,21)", StackedText.Flatten(h));
        Assert.Equal("30" + StackedText.Make("+0,1", "−0,05"), new DimensionObj { Nominal = 30, Upper = 0.1, Lower = -0.05 }.Render(o));
    }

    [Fact]
    public void Stack_is_narrower_than_slash_form_and_wrap_never_splits_it()
    {
        var ctx = DocTestData.Context();
        var stacked = "Точить " + K6().Render(new TextRenderOptions { StackedDeviations = true });
        var flat = StackedText.Flatten(stacked);
        var ws = CardText.WidthMm(stacked, ctx.FontFamily, 10.2, ctx.Condense);
        Assert.True(ws < CardText.WidthMm(flat, ctx.FontFamily, 10.2, ctx.Condense));
        Assert.True(ws > CardText.WidthMm("Точить ⌀30k6()", ctx.FontFamily, 10.2, ctx.Condense));
        // Узкая графа: слово режется по знакам, но пара отклонений целиком в одной строке
        foreach (var line in CardText.Wrap(stacked, 12, ctx.FontFamily, 10.2, ctx.Condense))
            Assert.Equal(line.Count(c => c == StackedText.Open), line.Count(c => c == StackedText.Close));
    }

    [Fact]
    public void Operation_card_row_keeps_the_stack_and_row_info_is_plain()
    {
        var (p, _) = DocTestData.Process(1, 1, sketches: false);
        var step = p.Operations().First().Children.OfType<Step>().First();
        step.Text = new RichText { Segments = { new TextRun { Text = "Точить " }, K6() } };
        var ok = FormCatalog.Get(FormIds.OperationCard).Layout(p, DocTestData.Card(p, FormIds.OperationCard), DocTestData.Context()).Single();
        Assert.Contains(ok.Items.OfType<PText>(), t => t.Text.Contains("⌀30k6(" + StackedText.Make("+0,015", "+0,002") + ")"));
        Assert.Contains(ok.Rows, r => r.Text.Contains("⌀30k6(+0,015/+0,002)"));
        Assert.DoesNotContain(ok.Rows, r => StackedText.HasStack(r.Text));

        // PDF и XLSX собираются; в XLSX верхнее — верхним индексом, нижнее — нижним
        using var pdf = new MemoryStream();
        PdfRenderer.Save([ok], pdf, "");
        Assert.True(pdf.Length > 1000);
        var path = Path.Combine(Path.GetTempPath(), "zitech-stack-" + Guid.NewGuid().ToString("N") + ".xlsx");
        try
        {
            XlsxRenderer.Save([ok], path);
            using var wb = new XLWorkbook(path);
            var cell = wb.Worksheets.First().CellsUsed().First(c => c.HasRichText && c.GetRichText().Text.Contains("⌀30k6("));
            var runs = cell.GetRichText().ToList();
            Assert.Contains(runs, r => r.Text == "+0,015" && r.VerticalAlignment == XLFontVerticalTextAlignmentValues.Superscript);
            Assert.Contains(runs, r => r.Text == "+0,002" && r.VerticalAlignment == XLFontVerticalTextAlignmentValues.Subscript);
            Assert.DoesNotContain("/", cell.GetRichText().Text);
        }
        finally { File.Delete(path); }
    }

    [Theory]
    [InlineData(CardFonts.GostTypeA)]
    [InlineData(CardFonts.GostTypeB)]
    public void Gost_fonts_are_italic_in_pdf_like_in_preview(string family)
    {
        if (!CardFonts.IsInstalled(family)) return;   // без шрифта проверять нечего
        Assert.True(CardFonts.PdfSimulatesItalic(family));
    }
}
