using ZiTech.Core.Calc;
using ZiTech.Core.Model;
using ZiTech.Documents.Layout;

namespace ZiTech.Documents.Forms;

/// <summary>
/// МК — маршрутная карта, ГОСТ 3.1118-82, первый лист ф.1 или ф.2, последующие ф.1б.
/// Строки: М (материал), А (операция), Б (оборудование и профессия); с параметром «печатать переходы» — О, Т, Р.
/// </summary>
internal sealed class RouteCardForm : GostForm
{
    private const double Pt = 10.8;
    private static readonly double[] TicksA = [28.9, 39.3, 49.7, 62.7, 138.1];
    private static readonly double[] TicksB = [138.1, 148.5, 166.7, 177.1, 190.1, 200.5, 213.5, 226.5, 239.5, 252.5, 270.7];
    private static readonly double[] TicksM = [138.1, 213.5, 226.5, 239.5, 252.5, 270.7];
    private static readonly double[] TicksEmpty = [.. TicksA.Union(TicksB).OrderBy(x => x)];
    private static readonly double[] NoTicks = [];

    private readonly string _formId;
    private readonly string _formNo;

    /// <param name="formNo">Номер формы первого листа: «1» или «2».</param>
    public RouteCardForm(string formId, string formNo)
    {
        _formId = formId;
        _formNo = formNo;
    }

    public override string FormId => _formId;
    public override string Title => $"МК (ГОСТ 3.1118-82 ф.{_formNo}/1б)";
    public override bool PerOperation => false;

    public override IEnumerable<Page> Layout(TechProcess p, CardDef card, DocContext ctx)
    {
        var s = CardSettings.From(card.Options);
        var rows = BuildRows(p, card, ctx, s);
        var first = FormGrid.Load("MK_3.1118-82_f2");
        var next = FormGrid.Load("MK_3.1118-82_f1b");
        var pages = RowPaginator.Paginate(rows, first.Rows, next.Rows);
        for (var i = 0; i < pages.Count; i++)
        {
            var g = i == 0 ? first : next;
            var w = Sheet(g, ctx, i == 0 ? $"ГОСТ 3.1118-82   Форма {_formNo}" : "ГОСТ 3.1118-82   Форма 1б");
            if (i == 0) CardData.FirstSheetStamp(w, g, p, card, null, ctx);
            else CardData.NextSheetStamp(w, g, p, card, null);
            w.Body(g.BodyTop, g.RowH, g.Rows, pages[i], Pt, TicksEmpty);
            yield return w.Build(i == 0 ? FormId : "MK_3.1118-82_f1b", null, "МК");
        }
    }

    /// <summary>Ряды карты по логическим строкам <see cref="RouteText.Lines"/> (тот же источник, что у «Текста технологии»).</summary>
    private static List<CardRow> BuildRows(TechProcess p, CardDef card, DocContext ctx, CardSettings s)
    {
        var rows = new List<CardRow>();
        var text = s.TextOptions(ctx);
        List<CardRow>? opRows = null;
        var headDone = false;
        var firstOp = true;

        // Пара А/Б не разрывается.
        void KeepHead()
        {
            if (opRows is null || headDone) return;
            for (var i = 0; i < opRows.Count - 1; i++) opRows[i] = opRows[i] with { KeepWithNext = true };
            headDone = true;
        }

        foreach (var line in RouteText.Lines(p, s, text, card.ExcludedOperations))
        {
            var target = line.Operation is null ? rows : opRows!;
            switch (line.Kind)
            {
                case RouteLineKind.Material:
                {
                    var m = line.Material!;
                    var other = new List<RowCell>
                    {
                        new(138.1, 213.5, m.Shape == BlankShape.None ? m.BlankCode : BlankAdvisor.BlankLine(m)),
                        new(226.5, 239.5, m.Unit, HAlign.Center),
                        new(252.5, 270.7, CardText.Num(m.Kim), HAlign.Center),
                        new(270.7, 291.5, CardText.Num(m.Rate), HAlign.Center),
                    };
                    rows.AddRange(Wrapped(ctx, Pt, RowSymbols.M, line.Text, 18.5, 138.1, other, TicksM, NoTicks, m.Id, true));
                    break;
                }
                case RouteLineKind.Operation:
                {
                    var op = line.Operation!;
                    opRows = [];
                    headDone = false;
                    // А: цех, участок, РМ, номер, код и наименование операции, обозначение документа.
                    var docColumn = s.DocColumn == DocColumnContent.IotAndNorm
                        ? CardData.Join(op.IotNumber, NormText(p, op))
                        : op.IotNumber;
                    var aCells = new List<RowCell>
                    {
                        new(18.5, 28.9, op.Workshop, HAlign.Center),
                        new(28.9, 39.3, op.Section, HAlign.Center),
                        new(39.3, 49.7, op.Workplace, HAlign.Center),
                        new(49.7, 62.7, op.Number, HAlign.Center),
                        new(138.1, 291.5, docColumn),
                    };
                    opRows.AddRange(Wrapped(ctx, Pt, RowSymbols.A, line.Text, 62.7, 138.1, aCells, TicksA, NoTicks, op.Id, true));
                    break;
                }
                case RouteLineKind.Equipment:
                {
                    // Б: оборудование и профессии — попарно.
                    var op = line.Operation!;
                    var wk = line.Worker;
                    var cells = new List<RowCell>();
                    if (wk != null)
                    {
                        cells.Add(new RowCell(138.1, 148.5, wk.Sm, HAlign.Center));
                        cells.Add(new RowCell(148.5, 166.7, string.IsNullOrWhiteSpace(wk.ProfessionCode) ? wk.Profession : wk.ProfessionCode));
                        cells.Add(new RowCell(166.7, 177.1, wk.Grade, HAlign.Center));
                        cells.Add(new RowCell(177.1, 190.1, wk.Ut, HAlign.Center));
                        cells.Add(new RowCell(190.1, 200.5, wk.Kr.ToString()));
                        cells.Add(new RowCell(239.5, 252.5, CardText.Num(wk.Kpc)));
                    }
                    if (line.PairIndex == 0)
                    {
                        var norms = CardData.Norms(p, op);
                        cells.Add(new RowCell(200.5, 213.5, op.Koid.ToString()));
                        // ЕН (единица нормирования) в модели операции нет — графа остаётся пустой.
                        cells.Add(new RowCell(226.5, 239.5, CardText.Num(norms.Batch)));
                        cells.Add(new RowCell(252.5, 270.7, CardText.Num(norms.Tpz), HAlign.Center));
                        cells.Add(new RowCell(270.7, 291.5, CardText.Num(norms.Tsht), HAlign.Center));
                    }
                    opRows!.AddRange(Wrapped(ctx, Pt, RowSymbols.B, line.Text, 18.5, 138.1, cells, TicksB, NoTicks, line.SourceId, true));
                    break;
                }
                case RouteLineKind.Tooling:
                    KeepHead();
                    target.AddRange(Wrapped(ctx, Pt, RowSymbols.T, line.Text, 18.5, 291.5, [], NoTicks, NoTicks, line.SourceId));
                    break;
                case RouteLineKind.Step:
                    KeepHead();
                    target.AddRange(Wrapped(ctx, Pt, RowSymbols.O, line.Text, 18.5, 291.5, [], NoTicks, NoTicks, line.SourceId, true));
                    break;
                case RouteLineKind.Mode:
                    KeepHead();
                    target.AddRange(Wrapped(ctx, Pt, RowSymbols.R, line.Text, 18.5, 291.5, [], NoTicks, NoTicks, line.SourceId));
                    break;
                case RouteLineKind.Comment:
                    if (line.Operation is not null) KeepHead();
                    target.AddRange(Wrapped(ctx, Pt, "", line.Text, 18.5, 291.5, [], NoTicks, NoTicks, line.SourceId, true));
                    break;
            }

            if (line.EndOfStep) EmptyRows(opRows!, s.EmptyRowsAfterStep, TicksEmpty);
            if (line.EndOfOperation && opRows is not null)
            {
                KeepHead();
                EmptyRows(opRows, s.EmptyRowsAfterOperation, TicksEmpty);
                if (s.OperationOnNewSheet && !firstOp) opRows[0] = opRows[0] with { BreakBefore = true };
                firstOp = false;
                rows.AddRange(opRows);
                opRows = null;
            }
        }
        return rows;
    }

    private static string NormText(TechProcess p, Operation op)
    {
        var n = CardData.Norms(p, op);
        return n.Tsht is { } t ? $"Тшт {CardText.Num(t)}" : "";
    }
}
