using ZiTech.Core.Model;
using ZiTech.Core.Text;
using ZiTech.Documents;

namespace ZiTech.Tests.Documents;

public sealed class CardLayoutTests
{
    private static IReadOnlyList<Page> BuildSet(TechProcess p, ZiTech.Storage.ZitAssets a) =>
        new DocumentSetBuilder().Build(p, DocTestData.Context(a));

    [Fact]
    public void ThreeOperationsFourSteps_ExpectedPagesOfEachKind()
    {
        var (p, a) = DocTestData.Process(3, 4);
        var pages = BuildSet(p, a);
        // ТЛ 1; МК: М + 3×(А,Б) = 7 строк ≤ 16 → 1; ОК: 4×(О,Т) = 8 ≤ 13 → по 1 на операцию; КЭ: по эскизу.
        Assert.Equal(["ТЛ", "МК", "ОК", "КЭ", "ОК", "КЭ", "ОК", "КЭ"], pages.Select(x => x.DocCode));
        Assert.Equal(Enumerable.Range(1, 8), pages.Select(x => x.SeqNo ?? 0));
        Assert.Equal(8, pages[0].SheetsTotal);           // ТЛ: листов во всём комплекте
        Assert.Equal(2, pages[2].SheetsTotal);           // ОК 005 + КЭ 005 — один документ
        Assert.Equal(2, pages[3].SheetNo);
        Assert.Equal("KE_3.1105-84_f7a", pages[3].FormId);
        Assert.Equal(pages[2].OperationId, pages[3].OperationId);
    }

    [Fact]
    public void LongOperation_ContinuesOnSheet2a_WithRowNumbersFrom01()
    {
        var (p, _) = DocTestData.Process(1, 10, sketches: false);
        var ok = FormCatalog.Get(FormIds.OperationCard).Layout(p, DocTestData.Card(p, FormIds.OperationCard), DocTestData.Context()).ToList();
        // 10×(О,Т) = 20 строк: 13 на ф.3, 7 на ф.2а.
        Assert.Equal(2, ok.Count);
        Assert.Equal("OK_3.1404-86_f2a", ok[1].FormId);
        Assert.Equal(13, ok[0].Rows.Count);
        Assert.Equal(7, ok[1].Rows.Count);
        Assert.Equal(1, ok[1].Rows[0].Number);
    }

    [Fact]
    public void RouteCard_PairAB_NotSplitAcrossSheets()
    {
        var (p, _) = DocTestData.Process(9, 1, sketches: false);
        var mk = FormCatalog.Get(FormIds.RouteCard).Layout(p, DocTestData.Card(p, FormIds.RouteCard), DocTestData.Context()).ToList();
        // М + 7 пар = 15 строк; 8-я пара в оставшуюся одну строку не влезает → лист 1б.
        Assert.Equal(2, mk.Count);
        Assert.Equal(15, mk[0].Rows.Count);
        Assert.Equal("Б", mk[0].Rows[^1].Symbol);
        Assert.Equal(["А", "Б", "А", "Б"], mk[1].Rows.Select(r => r.Symbol));
        Assert.Equal("MK_3.1118-82_f1b", mk[1].FormId);
    }

    [Fact]
    public void Text300Chars_WrapsToNextRows_NotTruncated()
    {
        var (p, _) = DocTestData.Process(1, 1, sketches: false);
        var words = Enumerable.Range(1, 60).Select(i => $"слово{i:00}").ToList();
        var text = string.Join(" ", words);
        Assert.True(text.Length >= 300);
        var step = p.Operations().First().Children.OfType<Step>().First();
        step.Number = "";
        step.Text = new RichText(text);
        var ctx = DocTestData.Context();
        var ok = FormCatalog.Get(FormIds.OperationCard).Layout(p, DocTestData.Card(p, FormIds.OperationCard), ctx).ToList();
        var oRows = ok.SelectMany(x => x.Rows).Where(r => r.Symbol == "О").ToList();
        Assert.True(oRows.Count >= 2);
        Assert.Equal(text, string.Join(" ", oRows.Select(r => r.Text)));
        // Каждая строка помещается в графу 18.5–252.5 без сжатия.
        foreach (var r in oRows)
            Assert.True(CardText.WidthMm(r.Text, ctx.FontFamily, 10.2, ctx.Condense) <= 252.5 - 18.5 - 1.0 + 0.01);
    }

    [Fact]
    public void RowSymbolT_IsCyrillic_AndSymbolsAreUnicode()
    {
        var (p, _) = DocTestData.Process(1, 1, sketches: false);
        var step = p.Operations().First().Children.OfType<Step>().First();
        step.Text = new RichText { Segments = { new TextRun { Text = "Точить " }, new DimensionObj { Nominal = 20, Diameter = true, Upper = 0.1, Lower = -0.1 } } };
        step.Tooling[0].Designation = "75";   // ⌀ из шрифта SDISymbols (импорт Timeline)
        var ok = FormCatalog.Get(FormIds.OperationCard).Layout(p, DocTestData.Card(p, FormIds.OperationCard), DocTestData.Context()).Single();
        var texts = ok.Items.OfType<PText>().Select(t => t.Text).ToList();
        Assert.Contains("Т02", texts);
        Assert.DoesNotContain(texts, t => t.StartsWith("T0", StringComparison.Ordinal)); // латинская T
        Assert.Contains(texts, t => t.Contains("⌀20±0,1"));
        Assert.Contains(texts, t => t.StartsWith("⌀75", StringComparison.Ordinal));
    }

    [Fact]
    public void OperationCard_blank_profile_is_the_assembled_blank_line()
    {
        var (p, _) = DocTestData.Process(1, 1, sketches: false);
        var m = p.Source.Materials[0];
        m.Shape = BlankShape.Round;
        m.BlankSize = "50";
        m.BlankStandard = "ГОСТ 2590-2006";
        var ok = FormCatalog.Get(FormIds.OperationCard).Layout(p, DocTestData.Card(p, FormIds.OperationCard), DocTestData.Context()).Single();
        Assert.Contains(ok.Items.OfType<PText>().Select(t => t.Text), t => t == "Круг 50 ГОСТ 2590-2006");
    }

    [Fact]
    public void RouteCard_blank_cell_is_the_assembled_blank_line_when_shape_is_chosen()
    {
        var (p, _) = DocTestData.Process(1, 1, sketches: false);
        var m = p.Source.Materials[0];
        m.Shape = BlankShape.Round;
        m.BlankCode = "КР50";
        m.BlankSize = "50";
        m.BlankStandard = "ГОСТ 2590-2006";
        var mk = FormCatalog.Get(FormIds.RouteCard).Layout(p, DocTestData.Card(p, FormIds.RouteCard), DocTestData.Context()).First();
        var texts = mk.Items.OfType<PText>().Select(t => t.Text).ToList();
        Assert.Contains("Круг 50 ГОСТ 2590-2006", texts);
        Assert.DoesNotContain("КР50", texts);
    }

    [Fact]
    public void RouteCard_blank_cell_keeps_blank_code_without_shape()
    {
        var (p, _) = DocTestData.Process(1, 1, sketches: false);
        var m = p.Source.Materials[0];
        m.Shape = BlankShape.None;
        m.BlankCode = "КР50";
        m.BlankSize = "50";
        var mk = FormCatalog.Get(FormIds.RouteCard).Layout(p, DocTestData.Card(p, FormIds.RouteCard), DocTestData.Context()).First();
        Assert.Contains("КР50", mk.Items.OfType<PText>().Select(t => t.Text));
    }

    [Fact]
    public void AllForms_FrameCentered_WithMarginsOf3mm_CaptionAtRightAboveFrame()
    {
        var (p, a) = DocTestData.Process(2, 15);
        p.Cards.Cards.Add(new CardDef { FormId = FormIds.InspectionCard });
        var pages = BuildSet(p, a);
        Assert.Contains(pages, x => x.FormId == "OKK_3.1502-85_f2a");
        foreach (var page in pages)
        {
            var lines = page.Items.OfType<PLine>().ToList();
            // Рамка формы (y 6…210 по образцу) — по центру листа: поля 3 мм сверху и снизу.
            Assert.Equal(3.0, lines.Min(l => Math.Min(l.Y1, l.Y2)), 3);
            Assert.Equal(page.HeightMm - 3.0, lines.Max(l => Math.Max(l.Y1, l.Y2)), 3);
            foreach (var item in page.Items)
            {
                var (top, bottom) = item switch
                {
                    PText t => (t.Y, t.Y + t.H),
                    PImage i => (i.Y, i.Y + i.H),
                    _ => (3.0, 3.0),
                };
                Assert.True(bottom <= page.HeightMm - 3 + 1e-6, $"{page.FormId}: {item}");
                Assert.True(top >= 0, $"{page.FormId}: {item}");
            }
            var caption = page.Items.OfType<PText>().Single(t => t.Text.StartsWith("ГОСТ", StringComparison.Ordinal));
            Assert.Equal(240.65, caption.X, 2);
            Assert.True(caption.Baseline <= 3.0, page.FormId);
        }
    }

    [Fact]
    public void ExcludedOperation_NotInCard_AndMergedOperationCardsNumberedTogether()
    {
        var (p, a) = DocTestData.Process(3, 1, sketches: false);
        var ops = p.Operations().ToList();
        DocTestData.Card(p, FormIds.OperationCard).ExcludedOperations.Add(ops[1].Id);
        p.Cards.MergeOperationCards = true;
        p.Cards.FirstPage = 5;
        var pages = BuildSet(p, a);
        var ok = pages.Where(x => x.DocCode == "ОК").ToList();
        Assert.Equal([ops[0].Id, ops[2].Id], ok.Select(x => x.OperationId!.Value));
        Assert.Equal([1, 2], ok.Select(x => x.SheetNo ?? 0));
        Assert.Equal(2, ok[0].SheetsTotal);
        Assert.Null(ok[1].SheetsTotal);
        Assert.Equal(5, pages[0].SeqNo);
    }

    [Fact]
    public void Stamp_HasSignatureAndDesignations()
    {
        var (p, a) = DocTestData.Process(1, 1, sketches: false);
        var mk = BuildSet(p, a).First(x => x.DocCode == "МК");
        var texts = mk.Items.OfType<PText>().Select(t => t.Text).ToList();
        Assert.Contains("Иванов И. И.", texts);
        Assert.Contains("24.10.2026", texts);
        Assert.Contains("АБВГ.10001.00001 ТП", texts);
        Assert.Contains("Фланец", texts);
    }

    [Fact]
    public void DefaultSet_IsTlMkF2OkKe_AndEveryFormHasOwnGrid()
    {
        Assert.Equal(["TL_3.1105-84_f2", "MK_3.1118-82_f2", "OK_3.1404-86_f3", "KE_3.1105-84_f7"], FormCatalog.DefaultSet().Select(c => c.FormId));
        Assert.Equal(FormCatalog.DefaultSet().Select(c => c.FormId), TechProcess.CreateNew().Cards.Cards.Select(c => c.FormId));
        Assert.Null(FormCatalog.TryGet("MK_3.1118-82_f1"));   // ф.1 без своей сетки не выдаётся за ф.1
        var (p, a) = DocTestData.Process(1, 1, sketches: false);
        var mk = BuildSet(p, a).First(x => x.DocCode == "МК");
        Assert.Contains(mk.Items.OfType<PText>(), t => t.Text == "ГОСТ 3.1118-82   Форма 2");
    }

    [Fact]
    public void RouteCard_UnitColumnEN_EmptyWithoutModelValue()
    {
        var (p, a) = DocTestData.Process(1, 1, sketches: false);
        var mk = BuildSet(p, a).First(x => x.DocCode == "МК");
        var bRow = mk.Rows.Single(r => r.Symbol == "Б");
        // Графа ЕН строки Б: x 213.5–226.5; данных в ней нет (в теле таблицы, ниже шапки).
        var bodyTop = 65.5 - 3.0;
        Assert.DoesNotContain(mk.Items.OfType<PText>(), t => t.Y >= bodyTop && t.X > 213.5 && t.X < 226.5);
        Assert.Contains("19149", bRow.Text);
    }

    [Fact]
    public void SketchCard_SeparatedFromOperationCard_StartsOwnDocumentOnForm7()
    {
        var (p, a) = DocTestData.Process(2, 1);
        var cards = p.Cards.Cards;
        var mk = cards.First(c => c.FormId == FormIds.RouteCard);
        cards.Remove(mk);
        cards.Insert(cards.FindIndex(c => c.FormId == FormIds.SketchCard), mk);   // ТЛ, ОК, МК, КЭ
        var pages = BuildSet(p, a);
        Assert.Equal(["ТЛ", "ОК", "ОК", "МК", "КЭ", "КЭ"], pages.Select(x => x.DocCode));
        foreach (var ke in pages.Where(x => x.DocCode == "КЭ"))
        {
            Assert.Equal("KE_3.1105-84_f7", ke.FormId);
            Assert.Equal(1, ke.SheetNo);
            Assert.Equal(1, ke.SheetsTotal);
        }
        Assert.All(pages.Where(x => x.DocCode == "ОК"), ok => Assert.Equal(1, ok.SheetsTotal));
    }

    [Fact]
    public void SketchCard_NextToOperationCard_IsContinuationOnForm7a()
    {
        var (p, a) = DocTestData.Process(1, 1);
        var pages = BuildSet(p, a);
        var ke = pages.Single(x => x.DocCode == "КЭ");
        Assert.Equal("KE_3.1105-84_f7a", ke.FormId);
        Assert.Equal(2, ke.SheetNo);
        Assert.Null(ke.FirstSheetVariant);
        // Операция снята с ОК — КЭ этой операции открывает свой документ на ф.7.
        DocTestData.Card(p, FormIds.OperationCard).ExcludedOperations.Add(p.Operations().First().Id);
        Assert.Equal("KE_3.1105-84_f7", BuildSet(p, a).Single(x => x.DocCode == "КЭ").FormId);
    }

    [Fact]
    public void WithoutContinuousNumbering_SeqNoIsSheetNumberInDocument()
    {
        var (p, a) = DocTestData.Process(2, 1);
        p.Cards.ContinuousNumbering = false;
        p.Cards.FirstPage = 7;
        var pages = BuildSet(p, a);
        Assert.Equal([1, 1, 1, 2, 1, 2], pages.Select(x => x.SeqNo ?? 0));
        Assert.All(pages, x => Assert.Equal(x.SheetNo, x.SeqNo));
    }
}
