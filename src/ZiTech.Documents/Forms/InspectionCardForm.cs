using ZiTech.Core.Model;
using ZiTech.Core.Text;
using ZiTech.Documents.Layout;

namespace ZiTech.Documents.Forms;

/// <summary>
/// ОКК — операционная карта технического контроля, ГОСТ 3.1502-85 ф.2 (первый лист) и 2а (последующие).
/// Графы строки: контролируемые параметры (переход), код и наименование средств ТО, То/Тв.
/// Сетки ф.2а в образцах нет: она собрана из штампа 0.2 (как ОК ф.2а) и шапки таблицы ф.2.
/// </summary>
internal sealed class InspectionCardForm : GostForm
{
    private const double Pt = 10.2;
    private const int NextRows = 17;
    private const double NextBodyTop = 52.75;
    private const double HeaderShift = 44.25 - 82.5;
    private static readonly double[] NoTicks = [];

    private static readonly Dictionary<string, string> Overrides = new()
    {
        ["ОК"] = "ОКК",
        ["Операционная карта"] = "Операционная карта технического контроля",
        ["Операционная карта контроля"] = "Операционная карта технического контроля",
    };

    public override string FormId => FormIds.InspectionCard;
    public override string Title => "ОКК (ГОСТ 3.1502-85 ф.2/2а)";
    public override bool PerOperation => true;

    public override IEnumerable<Page> Layout(TechProcess p, CardDef card, DocContext ctx)
    {
        var s = CardSettings.From(card.Options);
        var first = FormGrid.Load("OKK_3.1502-85_f2");
        var stamp = FormGrid.Load("OK_3.1404-86_f2a");
        foreach (var op in Ops(p, card))
        {
            var rows = BuildRows(op, ctx, s);
            var pages = RowPaginator.Paginate(rows, first.Rows, NextRows);
            for (var i = 0; i < pages.Count; i++)
            {
                if (i == 0)
                {
                    var w = Sheet(first, ctx, "ГОСТ 3.1502-85   Форма 2", overrides: Overrides);
                    CardData.FirstSheetStamp(w, first, p, card, op, ctx);
                    Header(w, first, p, op);
                    w.Body(first.BodyTop, first.RowH, first.Rows, pages[i], Pt, NoTicks);
                    yield return w.Build(FormId, op.Id, "ОКК");
                }
                else
                {
                    var w = NextSheet(first, stamp, ctx);
                    CardData.NextSheetStamp(w, stamp, p, card, op);
                    w.Body(NextBodyTop, 8.5, NextRows, pages[i], Pt, NoTicks);
                    yield return w.Build("OKK_3.1502-85_f2a", op.Id, "ОКК");
                }
            }
        }
    }

    /// <summary>Лист ф.2а: штамп последующего листа, шапка таблицы ОКК, 17 строк.</summary>
    private static SheetWriter NextSheet(FormGrid first, FormGrid stamp, DocContext ctx)
    {
        var w = new SheetWriter(stamp.W, stamp.H, ctx);
        w.Lines(stamp.Lines.Where(l => l.MaxY <= 44.25 + 0.01 || InBottomStrip(l) || IsFrameSide(l)));
        w.Lines(first.Lines.Where(l => l.MinY >= 82.5 - 0.01 && l.MaxY <= 91 + 0.01).Select(l => l.Shift(HeaderShift)));
        w.Lines([new Forms.GridLine(18.5, 44.25, 18.5, 201.5, 0.2), new Forms.GridLine(252.5, 44.25, 252.5, 52.75, 0.2)]);
        for (var k = 1; k <= NextRows; k++)
            w.Line(5.5, NextBodyTop + k * 8.5, 291.5, NextBodyTop + k * 8.5, 0.2);
        w.Labels(stamp.Labels.Where(l => l.Baseline <= 44.25 || l.Baseline >= 201.5), Overrides);
        w.Labels(first.Labels.Where(l => l.Baseline > 82.5 && l.Baseline <= 91).Select(l => l.Shift(HeaderShift)));
        w.Caption("ГОСТ 3.1502-85   Форма 2а");
        return w;
    }

    private static void Header(SheetWriter w, FormGrid g, TechProcess p, Operation op)
    {
        var m = p.Source.Materials.FirstOrDefault();
        var norms = CardData.Norms(op);
        w.Field(g.Field("op_name"), op.Name);
        if (m != null) w.Field(g.Field("material"), CardData.MaterialText(m));
        w.Field(g.Field("md"), CardText.Num(p.Source.Part.Mass));
        var eq = op.Equipment.FirstOrDefault();
        if (eq != null) w.Field(g.Field("equipment"), CardData.Join(eq.Name, eq.Model));
        w.Field(g.Field("To"), CardText.Num(norms.To));
        w.Field(g.Field("Tv"), CardText.Num(norms.Tv));
        w.Field(g.Field("iot"), op.IotNumber);
    }

    private static List<CardRow> BuildRows(Operation op, DocContext ctx, CardSettings s)
    {
        var rows = new List<CardRow>();
        var text = s.TextOptions(ctx);
        rows.AddRange(Block(ctx, "", ToolPairs(ctx, op.Tooling, s), "", op.Id));
        foreach (var child in op.Children)
        {
            if (child is Comment c)
            {
                if (s.PrintComments) AddComment(rows, ctx, c, text);
                continue;
            }
            if (child is not Step st) continue;
            var time = st.Norm.To.HasValue || st.Norm.Tv.HasValue ? $"{CardText.Num(st.Norm.To)}/{CardText.Num(st.Norm.Tv)}" : "";
            rows.AddRange(Block(ctx, CardData.StepText(st, text), ToolPairs(ctx, st.Tooling, s), time, st.Id));
            if (s.PrintComments)
                foreach (var sc in st.Children.OfType<Comment>()) AddComment(rows, ctx, sc, text);
            EmptyRows(rows, s.EmptyRowsAfterStep, NoTicks);
        }
        return rows;
    }

    /// <summary>Строки средств контроля: пары (код, наименование) с переносом каждой графы.</summary>
    private static List<(string Code, string Name)> ToolPairs(DocContext ctx, IEnumerable<Tooling> items, CardSettings s)
    {
        var pairs = new List<(string, string)>();
        var list = items.Where(t => t.Kind is not (ToolingKind.Material or ToolingKind.Coolant)).ToList();
        if (s.ToolingPrint != ToolingPrint.MultiLine)
        {
            foreach (var line in CardData.ToolingLines(list, s))
                foreach (var l in CardText.Wrap(line, 252.5 - 148.5 - 1.0, ctx.FontFamily, Pt, ctx.Condense)) pairs.Add(("", l));
            return pairs;
        }
        foreach (var t in list)
        {
            var code = CardText.Wrap(s.ToolingDesignation ? t.Designation : "", 148.5 - 83.5 - 1.0, ctx.FontFamily, Pt, ctx.Condense);
            var name = CardText.Wrap(CardData.Join(t.Name, t.Standard), 252.5 - 148.5 - 1.0, ctx.FontFamily, Pt, ctx.Condense);
            var n = Math.Max(code.Count, name.Count);
            for (var i = 0; i < n; i++)
                pairs.Add((i < code.Count ? code[i] : "", i < name.Count ? name[i] : ""));
        }
        return pairs;
    }

    private static IEnumerable<CardRow> Block(DocContext ctx, string param, List<(string Code, string Name)> tools, string time, Guid source)
    {
        var lines = CardText.Wrap(param, 83.5 - 18.5 - 1.0, ctx.FontFamily, Pt, ctx.Condense);
        var n = Math.Max(lines.Count, tools.Count);
        for (var i = 0; i < n; i++)
        {
            var cells = new List<RowCell>();
            if (i < lines.Count) cells.Add(new RowCell(18.5, 83.5, lines[i]));
            if (i < tools.Count)
            {
                if (tools[i].Code.Length > 0) cells.Add(new RowCell(83.5, 148.5, tools[i].Code));
                if (tools[i].Name.Length > 0) cells.Add(new RowCell(148.5, 252.5, tools[i].Name));
            }
            if (i == 0 && time.Length > 0) cells.Add(new RowCell(273.3, 291.5, time, HAlign.Center));
            yield return new CardRow("", cells, NoTicks, source) { KeepWithNext = i < n - 1 };
        }
    }

    private static void AddComment(List<CardRow> rows, DocContext ctx, Comment c, TextRenderOptions o)
    {
        var t = c.Text.ToPlain(o).Trim();
        if (t.Length == 0) return;
        rows.AddRange(Wrapped(ctx, Pt, "", t, 18.5, 252.5, [], NoTicks, NoTicks, c.Id, true));
    }
}
