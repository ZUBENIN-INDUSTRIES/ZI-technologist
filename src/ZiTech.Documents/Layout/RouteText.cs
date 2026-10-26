using ZiTech.Core.Model;
using ZiTech.Core.Text;
using ZiTech.Documents.Layout;

namespace ZiTech.Documents;

/// <summary>Вид логической строки маршрутной карты.</summary>
public enum RouteLineKind { Material, Operation, Equipment, Tooling, Step, Mode, Comment }

/// <summary>
/// Логическая строка маршрутной карты (до переноса по ширине графы): служебный символ, текст и объект-источник.
/// По этим строкам МК строит свои ряды, по ним же показывается «Текст технологии».
/// </summary>
/// <param name="Symbol">«М», «А», «Б», «Т», «О», «Р» или пусто (комментарий).</param>
/// <param name="SourceId">Узел или ресурс, к которому относится строка (подсветка в предпросмотре).</param>
public sealed record RouteLine(RouteLineKind Kind, string Symbol, string Text, Guid? SourceId)
{
    /// <summary>Операция, в блок которой входит строка; null — материал или комментарий верхнего уровня.</summary>
    public Operation? Operation { get; init; }
    /// <summary>Строка М: материал.</summary>
    public MaterialRow? Material { get; init; }
    /// <summary>Строка Б: оборудование пары (может не быть).</summary>
    public Equipment? Equipment { get; init; }
    /// <summary>Строка Б: профессия пары (может не быть).</summary>
    public Worker? Worker { get; init; }
    /// <summary>Строка Б: номер пары «оборудование — профессия» в операции (с 0).</summary>
    public int PairIndex { get; init; }
    /// <summary>Последняя строка блока перехода (после неё — пустые строки «после перехода»).</summary>
    public bool EndOfStep { get; init; }
    /// <summary>Последняя строка блока операции.</summary>
    public bool EndOfOperation { get; init; }
}

/// <summary>
/// Содержимое маршрутной карты (ГОСТ 3.1118-82) строками: М, затем по операциям А, Б (попарно оборудование и профессия),
/// при «печатать переходы» — Т операции, О, Т, Р переходов, комментарии по параметрам карты.
/// </summary>
public static class RouteText
{
    /// <param name="excluded">Операции, снятые с карты (применяемость); null — все.</param>
    public static IReadOnlyList<RouteLine> Lines(TechProcess p, CardSettings s, TextRenderOptions text, IReadOnlySet<Guid>? excluded = null)
    {
        var lines = new List<RouteLine>();
        foreach (var m in p.Source.Materials)
            lines.Add(new(RouteLineKind.Material, "М", CardData.MaterialText(m), m.Id) { Material = m });

        foreach (var node in p.Children)
        {
            if (node is Comment c)
            {
                if (s.PrintComments) AddComment(lines, c, text, null);
                continue;
            }
            if (node is not Operation op || (excluded?.Contains(op.Id) ?? false)) continue;

            lines.Add(new(RouteLineKind.Operation, "А", CardData.OperationTitle(op), op.Id) { Operation = op });
            var n = Math.Max(op.Equipment.Count, op.Workers.Count);
            for (var i = 0; i < n; i++)
            {
                var eq = i < op.Equipment.Count ? op.Equipment[i] : null;
                var wk = i < op.Workers.Count ? op.Workers[i] : null;
                lines.Add(new(RouteLineKind.Equipment, "Б", eq == null ? "" : CardData.EquipmentText(eq), eq?.Id ?? wk?.Id)
                {
                    Operation = op, Equipment = eq, Worker = wk, PairIndex = i,
                });
            }

            if (s.PrintSteps)
            {
                foreach (var t in CardData.ToolingLines(op.Tooling, s))
                    lines.Add(new(RouteLineKind.Tooling, "Т", t, op.Id) { Operation = op });
                foreach (var child in op.Children)
                {
                    if (child is Comment oc)
                    {
                        if (s.PrintComments) AddComment(lines, oc, text, op);
                        continue;
                    }
                    if (child is not Step st) continue;
                    lines.Add(new(RouteLineKind.Step, "О", CardData.StepText(st, text), st.Id) { Operation = op });
                    foreach (var t in CardData.ToolingLines(st.Tooling, s))
                        lines.Add(new(RouteLineKind.Tooling, "Т", t, st.Id) { Operation = op });
                    if (s.PrintModes && CardData.HasMode(st.Mode))
                        lines.Add(new(RouteLineKind.Mode, "Р", ModeLine(st.Mode), st.Id) { Operation = op });
                    if (s.PrintComments)
                        foreach (var sc in st.Children.OfType<Comment>()) AddComment(lines, sc, text, op);
                    lines[^1] = lines[^1] with { EndOfStep = true };
                }
            }
            else if (s.PrintComments)
            {
                foreach (var oc in op.Children.OfType<Comment>()) AddComment(lines, oc, text, op);
            }
            lines[^1] = lines[^1] with { EndOfOperation = true };
        }
        return lines;
    }

    /// <summary>Строка Р: заданная вручную или собранная из значений режима.</summary>
    public static string ModeLine(CuttingMode m)
    {
        if (!string.IsNullOrWhiteSpace(m.ModeLine)) return m.ModeLine;
        return string.Join("; ", m.Values.Where(v => v.Value.Value.HasValue)
            .Select(v => CardData.Join($"{v.Key}={CardText.Num(v.Value.Value)}", v.Value.Unit)));
    }

    private static void AddComment(List<RouteLine> lines, Comment c, TextRenderOptions o, Operation? op)
    {
        var t = c.Text.ToPlain(o).Trim();
        if (t.Length == 0) return;
        lines.Add(new(RouteLineKind.Comment, "", t, c.Id) { Operation = op });
    }
}
