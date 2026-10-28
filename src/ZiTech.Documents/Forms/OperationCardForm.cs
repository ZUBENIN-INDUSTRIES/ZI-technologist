using ZiTech.Core.Calc;
using ZiTech.Core.Model;
using ZiTech.Core.Text;
using ZiTech.Documents.Layout;

namespace ZiTech.Documents.Forms;

/// <summary>
/// ОК — операционная карта, ГОСТ 3.1404-86: первый лист ф.3 (станки с ЧПУ) или ф.2, последующие ф.2а.
/// Строки: Т (оснастка), О (переход, длинный текст переносится), Р (режимы), комментарии.
/// </summary>
internal sealed class OperationCardForm : GostForm
{
    private const double Pt = 10.2;
    /// <summary>Правая граница текста строки О — до тика 252.5 (графы n, v остаются свободными).</summary>
    private const double OTextRight = 252.5;
    private static readonly double[] TicksO = [252.5, 270.7];
    private static readonly double[] TicksR = [127.7, 145.9, 174.5, 197.9, 210.9, 226.5, 252.5, 270.7];
    private static readonly double[] NoTicks = [];

    private readonly string _formId;
    private readonly string _formNo;

    /// <param name="formNo">Номер формы первого листа: «3» или «2».</param>
    public OperationCardForm(string formId, string formNo)
    {
        _formId = formId;
        _formNo = formNo;
    }

    public override string FormId => _formId;
    public override string Title => $"ОК (ГОСТ 3.1404-86 ф.{_formNo}/2а)";
    public override bool PerOperation => true;

    public override IEnumerable<Page> Layout(TechProcess p, CardDef card, DocContext ctx)
    {
        var s = CardSettings.From(card.Options);
        var first = FormGrid.Load("OK_3.1404-86_f3");
        var next = FormGrid.Load("OK_3.1404-86_f2a");
        var overrides = _formNo == "3" ? null : new Dictionary<string, string> { ["Оборудование, устройство ЧПУ"] = "Оборудование" };
        foreach (var op in Ops(p, card))
        {
            var rows = BuildRows(op, ctx, s);
            var pages = RowPaginator.Paginate(rows, first.Rows, next.Rows);
            for (var i = 0; i < pages.Count; i++)
            {
                var g = i == 0 ? first : next;
                var w = Sheet(g, ctx, i == 0 ? $"ГОСТ 3.1404-86   Форма {_formNo}" : "ГОСТ 3.1404-86   Форма 2а", overrides: overrides);
                if (i == 0)
                {
                    CardData.FirstSheetStamp(w, g, p, card, op, ctx);
                    Header(w, g, p, op);
                }
                else CardData.NextSheetStamp(w, g, p, card, op);
                w.Body(g.BodyTop, g.RowH, g.Rows, pages[i], Pt, TicksR);
                yield return w.Build(i == 0 ? FormId : "OK_3.1404-86_f2a", op.Id, "ОК");
            }
        }
    }

    private static void Header(SheetWriter w, Forms.FormGrid g, TechProcess p, Operation op)
    {
        var m = p.Source.Materials.FirstOrDefault();
        var norms = CardData.Norms(p, op);
        w.Field(g.Field("op_name"), op.Name);
        if (m != null)
        {
            w.Field(g.Field("material"), CardData.MaterialText(m));
            w.Field(g.Field("hardness"), m.Hardness);
            w.Field(g.Field("ev"), m.Unit);
            w.Field(g.Field("profile"), BlankAdvisor.BlankLine(m));
            w.Field(g.Field("mz"), CardText.Num(m.BlankMass));
        }
        w.Field(g.Field("md"), CardText.Num(p.Source.Part.Mass));
        w.Field(g.Field("koid"), op.Koid.ToString());
        var eq = op.Equipment.FirstOrDefault();
        if (eq != null) w.Field(g.Field("equipment"), CardData.Join(eq.Name, eq.Model, eq.CncDevice));
        w.Field(g.Field("To"), CardText.Num(norms.To));
        w.Field(g.Field("Tv"), CardText.Num(norms.Tv));
        w.Field(g.Field("Tpz"), CardText.Num(norms.Tpz));
        w.Field(g.Field("Tsht"), CardText.Num(norms.Tsht));
        w.Field(g.Field("coolant"), string.Join(", ", op.Tooling.Concat(op.Children.OfType<Step>().SelectMany(st => st.Tooling))
            .Where(t => t.Kind == ToolingKind.Coolant).Select(t => t.Name).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct()));
    }

    private static List<CardRow> BuildRows(Operation op, DocContext ctx, CardSettings s)
    {
        var rows = new List<CardRow>();
        var text = s.TextOptions(ctx);
        AddTooling(rows, ctx, op.Tooling, s, op.Id);
        foreach (var child in op.Children)
        {
            if (child is Comment c)
            {
                if (s.PrintComments) AddComment(rows, ctx, c, text);
                continue;
            }
            if (child is not Step st) continue;
            rows.AddRange(Wrapped(ctx, Pt, RowSymbols.O, CardData.StepText(st, text), 18.5, OTextRight, [], TicksO, TicksO, st.Id, true));
            AddTooling(rows, ctx, st.Tooling, s, st.Id);
            if (s.PrintModes && CardData.HasMode(st.Mode)) rows.Add(ModeRow(ctx, st));
            if (s.PrintComments)
                foreach (var sc in st.Children.OfType<Comment>()) AddComment(rows, ctx, sc, text);
            EmptyRows(rows, s.EmptyRowsAfterStep, TicksR);
        }
        return rows;
    }

    private static void AddTooling(List<CardRow> rows, DocContext ctx, IEnumerable<Tooling> items, CardSettings s, Guid source)
    {
        var list = items.ToList();
        foreach (var t in CardData.ToolingLines(list, s))
            rows.AddRange(Wrapped(ctx, Pt, RowSymbols.T, t, 18.5, 291.5, [], NoTicks, NoTicks, source));
        // Материалы перехода — строки М.
        foreach (var m in list.Where(t => t.Kind == ToolingKind.Material))
        {
            var line = CardData.Join(CardData.ToolingText(m, s), m.ConsumptionRate is { } r ? $"{CardText.Num(r)} {m.ConsumptionUnit}".Trim() : "");
            rows.AddRange(Wrapped(ctx, Pt, RowSymbols.M, line, 18.5, 291.5, [], NoTicks, NoTicks, source));
        }
    }

    private static CardRow ModeRow(DocContext ctx, Step st)
    {
        var m = st.Mode;
        var cells = new List<RowCell>
        {
            new(127.7, 145.9, CardData.ModeValue(m, "PI", "ПИ"), HAlign.Center),
            new(145.9, 174.5, CardData.ModeValue(m, "D", "B", "DB"), HAlign.Center),
            new(174.5, 197.9, CardData.ModeValue(m, "L"), HAlign.Center),
            new(197.9, 210.9, CardData.ModeValue(m, "t"), HAlign.Center),
            new(210.9, 226.5, CardData.ModeValue(m, "i"), HAlign.Center),
            new(226.5, 252.5, CardData.ModeValue(m, "So", "S", "s", "Sm", "Sм"), HAlign.Center),
            new(252.5, 270.7, CardData.ModeValue(m, "n"), HAlign.Center),
            new(270.7, 291.5, CardData.ModeValue(m, "V", "v"), HAlign.Center),
        };
        if (cells.All(c => c.Text.Length == 0))
        {
            // Значений нет — печатаем строку режима как есть.
            var line = CardText.Wrap(m.ModeLine, 127.7 - 18.5 - 1.0, ctx.FontFamily, Pt, ctx.Condense);
            cells = [new RowCell(18.5, line.Count > 1 ? 291.5 : 127.7, line.Count > 1 ? m.ModeLine : line.FirstOrDefault() ?? "")];
        }
        return new CardRow(RowSymbols.R, cells, TicksR, st.Id);
    }

    private static void AddComment(List<CardRow> rows, DocContext ctx, Comment c, TextRenderOptions o)
    {
        var t = c.Text.ToPlain(o).Trim();
        if (t.Length == 0) return;
        rows.AddRange(Wrapped(ctx, Pt, "", t, 18.5, 291.5, [], NoTicks, NoTicks, c.Id, true));
    }
}
