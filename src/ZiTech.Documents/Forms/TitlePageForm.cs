using ZiTech.Core.Model;
using ZiTech.Documents.Layout;

namespace ZiTech.Documents.Forms;

/// <summary>
/// ТЛ — титульный лист, ГОСТ 3.1105-84 ф.2 (горизонтальный A4). У Timeline ТЛ на A3; здесь — A4 по ГОСТ:
/// штамп первого листа (ГОСТ 3.1103), поле листа с «СОГЛАСОВАНО / УТВЕРЖДАЮ», видом документа и изделием.
/// «Листов» на ТЛ — число листов всего комплекта.
/// </summary>
internal sealed class TitlePageForm : GostForm
{
    private const double BigPt = 14.4;
    private const double MidPt = 12.6;

    private static readonly Dictionary<string, string> Overrides = new()
    {
        ["МК"] = "ТЛ",
        ["Маршрутная карта"] = "Титульный лист",
    };

    public override string FormId => FormIds.TitlePage;
    public override string Title => "ТЛ (ГОСТ 3.1105-84 ф.2)";
    public override bool PerOperation => false;

    public override IEnumerable<Page> Layout(TechProcess p, CardDef card, DocContext ctx)
    {
        var s = CardSettings.From(card.Options);
        var g = FormGrid.Load("MK_3.1118-82_f2");
        var w = Sheet(g, ctx, "ГОСТ 3.1105-84   Форма 2",
            StampOnly(g, 52.75),
            l => l.Baseline <= 52.75 || l.Baseline >= 201.5, Overrides);
        CardData.FirstSheetStamp(w, g, p, card, null, ctx, SheetSlotKind.SetTotal);

        var sigs = CardData.Signatures(p, null);
        // Левая колонка: СОГЛАСОВАНО — представитель заказчика; ниже — начальник БТК.
        w.Text(20, 62, 110, 6, "СОГЛАСОВАНО", BigPt, HAlign.Left, italic: false);
        w.Text(20, 69, 110, 5.5, "Представитель заказчика", MidPt, HAlign.Left, italic: false);
        SignLine(w, 20, 78, null);
        // Правая колонка: УТВЕРЖДАЮ.
        w.Text(180, 62, 100, 6, "УТВЕРЖДАЮ", BigPt, HAlign.Left, italic: false);
        SignLine(w, 180, 78, CardData.FindRole(sigs, "utv"));

        // Середина: вид документа, наименование, изделие.
        var kind = string.IsNullOrWhiteSpace(s.TitleDocumentKind) ? "Комплект документов" : s.TitleDocumentKind;
        w.Text(5.5, 104, 286, 7, kind.ToUpperInvariant(), BigPt, HAlign.Center, italic: false);
        w.Text(5.5, 111, 286, 7, s.TitleName, BigPt, HAlign.Center, italic: false);
        w.Text(5.5, 119, 286, 7, CardData.ProductName(p), BigPt, HAlign.Center, italic: false);
        w.Text(5.5, 126, 286, 6, CardData.ProductDesignation(p), MidPt, HAlign.Center, italic: false);
        var y = 134.0;
        foreach (var (label, value) in new[] { ("Исполнение", s.TitleExecution), ("Акт внедрения", s.TitleImplementationAct), ("Отметка о соответствии", s.TitleConformityMark) })
        {
            if (string.IsNullOrWhiteSpace(value)) continue;
            w.Text(5.5, y, 286, 5.5, $"{label}: {value}", MidPt, HAlign.Center, italic: false);
            y += 5.5;
        }

        w.Text(20, 160, 110, 5.5, "Начальник БТК", MidPt, HAlign.Left, italic: false);
        SignLine(w, 20, 169, CardData.FindRole(sigs, "btk"));

        yield return w.Build(FormId, null, "ТЛ");
    }

    /// <summary>Строка подписи «__________ Фамилия И. О.» и строка даты.</summary>
    private static void SignLine(SheetWriter w, double x, double y, Signature? sig)
    {
        w.Text(x, y, 110, 5.5, CardData.Join("________________", sig?.Name), MidPt, HAlign.Left, italic: false);
        var date = sig?.Date is { } d ? d.ToString("dd.MM.yyyy") : "«____» ______________ 20___ г.";
        w.Text(x, y + 6, 110, 5.5, date, MidPt, HAlign.Left, italic: false);
    }
}
