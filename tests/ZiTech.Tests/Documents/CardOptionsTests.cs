using ZiTech.Core.Model;
using ZiTech.Core.Text;
using ZiTech.Documents;

namespace ZiTech.Tests.Documents;

/// <summary>Параметры карт (опись §8.1) влияют на раскладку.</summary>
public sealed class CardOptionsTests
{
    private static List<RowInfo> OkRows(TechProcess p, Action<CardSettings> set)
    {
        var card = DocTestData.Card(p, FormIds.OperationCard);
        var s = CardSettings.From(card.Options);
        set(s);
        s.WriteTo(card.Options);
        return FormCatalog.Get(FormIds.OperationCard).Layout(p, card, DocTestData.Context()).SelectMany(x => x.Rows).ToList();
    }

    private static TechProcess WithModeAndComment()
    {
        var (p, _) = DocTestData.Process(1, 2, sketches: false);
        var st = p.Operations().First().Children.OfType<Step>().First();
        st.Mode = new CuttingMode { Kind = "turning", Values = { ["n"] = new ModeValue { Value = 800 }, ["V"] = new ModeValue { Value = 120 } } };
        st.Children.Add(new Comment { Text = new RichText("Проверить биение") });
        return p;
    }

    [Fact]
    public void PrintModesAndComments_TurnOff()
    {
        var on = OkRows(WithModeAndComment(), _ => { });
        Assert.Contains(on, r => r.Symbol == "Р" && r.Text.Contains("800"));
        Assert.Contains(on, r => r.Text == "Проверить биение");
        var off = OkRows(WithModeAndComment(), s => { s.PrintModes = false; s.PrintComments = false; });
        Assert.DoesNotContain(off, r => r.Symbol == "Р");
        Assert.DoesNotContain(off, r => r.Text == "Проверить биение");
    }

    [Fact]
    public void EmptyRowsAfterStep_ShiftsFollowingRows()
    {
        var (p, _) = DocTestData.Process(1, 2, sketches: false);
        var rows = OkRows(p, s => s.EmptyRowsAfterStep = 2);
        // О01 Т02, две пустые, О05.
        Assert.Equal(5, rows.First(r => r.Symbol == "О" && r.Text.StartsWith("2.")).Number);
    }

    [Fact]
    public void ToolingSingleLine_OneRowForAllTools()
    {
        var (p, _) = DocTestData.Process(1, 1, sketches: false);
        var st = p.Operations().First().Children.OfType<Step>().First();
        st.Tooling.Add(new Tooling { Kind = ToolingKind.MeasuringTool, Name = "Штангенциркуль", Designation = "ШЦ-1", Standard = "ГОСТ 166-89" });
        Assert.Equal(2, OkRows(p, _ => { }).Count(r => r.Symbol == "Т"));
        var single = OkRows(p, s => { s.ToolingPrint = ToolingPrint.SingleLine; s.ToolingDesignation = false; });
        var t = Assert.Single(single, r => r.Symbol == "Т");
        Assert.Equal("Резец проходной; Штангенциркуль ГОСТ 166-89", t.Text);
    }

    [Fact]
    public void DimensionPrint_PassedToTextRendering()
    {
        var (p, _) = DocTestData.Process(1, 1, sketches: false);
        var st = p.Operations().First().Children.OfType<Step>().First();
        st.Text = new RichText { Segments = { new TextRun { Text = "Режим " }, new ModeProbe() } };
        var rows = OkRows(p, s => s.DimensionPrint = DimensionPrint.MarkerOnly);
        Assert.Contains(rows, r => r.Text == "1. Режим MarkerOnly");
    }

    [Fact]
    public void RouteCard_OperationOnNewSheet()
    {
        var (p, _) = DocTestData.Process(2, 1, sketches: false);
        var card = DocTestData.Card(p, FormIds.RouteCard);
        var form = FormCatalog.Get(FormIds.RouteCard);
        Assert.Single(form.Layout(p, card, DocTestData.Context()));
        new CardSettings { OperationOnNewSheet = true }.WriteTo(card.Options);
        Assert.Equal(2, form.Layout(p, card, DocTestData.Context()).Count());
    }

    [Fact]
    public void RouteCard_EmptyRowsAfterOperation()
    {
        var (p, _) = DocTestData.Process(2, 1, sketches: false);
        var card = DocTestData.Card(p, FormIds.RouteCard);
        new CardSettings { EmptyRowsAfterOperation = 1 }.WriteTo(card.Options);
        var rows = FormCatalog.Get(FormIds.RouteCard).Layout(p, card, DocTestData.Context()).Single().Rows;
        // М01, А02, Б03, пустая 04, А05.
        Assert.Equal(5, rows.Where(r => r.Symbol == "А").ElementAt(1).Number);
    }

    /// <summary>Объект текста, печатающий режим печати размеров, — чтобы увидеть, какой режим дошёл до рендера.</summary>
    private sealed class ModeProbe : InlineObject
    {
        public override string Render(TextRenderOptions o) => o.Mode.ToString();
    }
}
