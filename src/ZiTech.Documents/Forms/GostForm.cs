using ZiTech.Core.Model;
using ZiTech.Documents.Layout;

namespace ZiTech.Documents.Forms;

/// <summary>Общее для форм ГОСТ: лист по сетке, операции карты, строки с переносом.</summary>
internal abstract class GostForm : ICardForm
{
    public abstract string FormId { get; }
    public abstract string Title { get; }
    public abstract bool PerOperation { get; }
    public abstract IEnumerable<Page> Layout(TechProcess p, CardDef card, DocContext ctx);

    /// <summary>Операции, попадающие в карту (применяемость).</summary>
    protected static IEnumerable<Operation> Ops(TechProcess p, CardDef card) =>
        p.Operations().Where(o => !card.ExcludedOperations.Contains(o.Id));

    /// <summary>Новый лист: линии и подписи сетки (с фильтрами) и подпись формы.</summary>
    protected static SheetWriter Sheet(FormGrid g, DocContext ctx, string caption,
        IEnumerable<GridLine>? lines = null, Func<GridLabel, bool>? labelFilter = null,
        IReadOnlyDictionary<string, string>? overrides = null, double captionPt = SheetWriter.CaptionPt)
    {
        var w = new SheetWriter(g.W, g.H, ctx);
        w.Lines(lines ?? g.Lines);
        w.Labels(labelFilter == null ? g.Labels : g.Labels.Where(labelFilter), overrides);
        w.Caption(caption, captionPt);
        return w;
    }

    /// <summary>
    /// Строки с переносом длинного текста одной графы: первая строка несёт все графы,
    /// продолжения — только переносимую графу, с тем же символом. Строки группы не разрываются только если
    /// <paramref name="keepTogether"/>.
    /// </summary>
    protected static List<CardRow> Wrapped(DocContext ctx, double pt, string symbol, string text, double x1, double x2,
        IReadOnlyList<RowCell> otherCells, IReadOnlyList<double> ticks, IReadOnlyList<double> continuationTicks, Guid? source,
        bool keepTogether = false)
    {
        var lines = CardText.Wrap(text, x2 - x1 - 1.0, ctx.FontFamily, pt, ctx.Condense);
        if (lines.Count == 0) lines.Add("");
        var rows = new List<CardRow>();
        for (var i = 0; i < lines.Count; i++)
        {
            var cells = new List<RowCell>();
            if (i == 0) cells.AddRange(otherCells);
            if (lines[i].Length > 0) cells.Add(new RowCell(x1, x2, lines[i]));
            rows.Add(new CardRow(symbol, cells, i == 0 ? ticks : continuationTicks, source)
            {
                KeepWithNext = keepTogether && i < lines.Count - 1,
            });
        }
        return rows;
    }

    protected static void EmptyRows(List<CardRow> rows, int n, IReadOnlyList<double> ticks)
    {
        for (var i = 0; i < n; i++) rows.Add(CardRow.Empty(ticks));
    }

    /// <summary>
    /// Только штамп первого листа (выше <paramref name="limit"/>), нижняя полоса и боковые линии рамки;
    /// вертикали, уходящие ниже штампа в таблицу, обрезаются по <paramref name="limit"/>.
    /// </summary>
    protected static IEnumerable<GridLine> StampOnly(FormGrid g, double limit) =>
        g.Lines.Where(l => l.MinY < limit - 0.01 || InBottomStrip(l) || IsFrameSide(l))
            .Select(l => IsFrameSide(l) || InBottomStrip(l) || l.MaxY <= limit ? l
                : l with { Y1 = Math.Min(l.Y1, limit), Y2 = Math.Min(l.Y2, limit) })
            .Append(new GridLine(5.5, limit, 291.5, limit, 0.2));

    protected static bool InBottomStrip(GridLine l) => l.MinY >= 201.5 - 0.01;
    protected static bool IsFrameSide(GridLine l) => l.IsVertical && (Math.Abs(l.X1 - 5.5) < 0.01 || Math.Abs(l.X1 - 291.5) < 0.01);
}
