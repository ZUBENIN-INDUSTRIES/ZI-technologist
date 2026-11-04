using System.Globalization;
using ZiTech.Core.Calc;
using ZiTech.Core.Model;

namespace ZiTech.Core.Validation;

public enum IssueSeverity { Info, Warning, Error }

/// <summary>Замечание проверки. <see cref="TargetId"/> — Id узла (или самого ТП) для перехода к объекту.</summary>
public sealed record Issue(IssueSeverity Severity, string Message, Guid? TargetId);

/// <summary>
/// Проверка ТП (история 27): оборудование и профессия операции, наличие и текст переходов, нормы,
/// эскизы (если в комплекте есть КЭ), пропуски номеров, обозначения и подписи. Замечания идут в порядке обхода ТП.
/// </summary>
public static class ProcessValidator
{
    public static IReadOnlyList<Issue> Validate(TechProcess p)
    {
        var list = new List<Issue>();
        CheckDesignations(p, list);

        var ops = p.Operations().ToList();
        if (ops.Count == 0)
            list.Add(new(IssueSeverity.Warning, "В техпроцессе нет ни одной операции.", p.Id));

        var sketchCard = p.Cards.Cards.FirstOrDefault(c => c.FormId == FormIds.SketchCard);
        OperationNumbering on = p.Numbering.Op;
        StepNumbering sn = p.Numbering.Step;

        int? prevOp = null;
        foreach (var op in ops)
        {
            var title = OpTitle(op);
            if (op.Equipment.Count == 0 && NeedsEquipment(op))
                list.Add(new(IssueSeverity.Warning, $"{title}: не указано оборудование.", op.Id));
            if (op.Workers.Count == 0)
                list.Add(new(IssueSeverity.Warning, $"{title}: не указана профессия.", op.Id));

            var steps = op.Children.OfType<Step>().ToList();
            if (steps.Count == 0)
                list.Add(new(IssueSeverity.Warning, $"{title}: нет переходов.", op.Id));

            foreach (var st in steps)
                if (st.Text.IsEmpty)
                    list.Add(new(IssueSeverity.Warning, $"{title}, переход {Label(st.Number)}: пустой текст.", st.Id));

            if (NormCalculator.Compute(p, op).Tsht <= 0)
                list.Add(new(IssueSeverity.Info, $"{title}: не заданы нормы времени.", op.Id));

            if (sketchCard is not null && !sketchCard.ExcludedOperations.Contains(op.Id) && op.Sketches.Count == 0)
                list.Add(new(IssueSeverity.Info, $"{title}: нет эскиза, а карта эскизов включена в комплект.", op.Id));

            // Пропуски номеров: смотрим только числовые номера; «1а» и пустые разрывов не дают.
            if (on.Enabled && on.Step > 0 && TryNumber(op.Number, out var n))
            {
                if (prevOp is { } prev && n != prev + on.Step)
                    list.Add(new(IssueSeverity.Warning,
                        $"{title}: нарушен порядок номеров операций — после {Format(prev, on)} ожидается {Format(prev + on.Step, on)}.", op.Id));
                prevOp = n;
            }
            int? prevStep = null;
            foreach (var st in steps)
            {
                if (!sn.Enabled || sn.Step <= 0 || !TryNumber(st.Number, out var m)) continue;
                if (prevStep is { } ps && m != ps + sn.Step)
                    list.Add(new(IssueSeverity.Warning,
                        $"{title}: нарушен порядок номеров переходов — после {ps} ожидается {ps + sn.Step}, а не {m}.", st.Id));
                prevStep = m;
            }
        }
        return list;
    }

    /// <summary>
    /// Нужен ли операции станок: контрольные и слесарные операции выполняют без оборудования — для них его отсутствие
    /// не замечание, а поле «Станок» в карточке не обязательное.
    /// </summary>
    public static bool NeedsEquipment(Operation op)
    {
        var name = (op.Name ?? "").TrimStart();
        return !(name.StartsWith("Контрол", StringComparison.CurrentCultureIgnoreCase)
                 || name.StartsWith("Слесарн", StringComparison.CurrentCultureIgnoreCase));
    }

    private static void CheckDesignations(TechProcess p, List<Issue> list)
    {
        if (string.IsNullOrWhiteSpace(p.Info.ProductDesignation))
            list.Add(new(IssueSeverity.Warning, "Не заполнено обозначение изделия.", p.Id));
        var td = p.Info.DocumentDesignation;
        if (string.IsNullOrWhiteSpace(td) || td == TechProcess.NewDesignation)
            list.Add(new(IssueSeverity.Warning, "Не заполнено обозначение ТД.", p.Id));

        var empty = p.Approvals.Default.Where(s => string.IsNullOrWhiteSpace(s.Name)).Select(s => s.Role).ToList();
        if (empty.Count > 0)
            list.Add(new(IssueSeverity.Info, $"Не заполнены подписи: {string.Join(", ", empty)}.", p.Id));
    }

    private static string OpTitle(Operation op)
    {
        var name = string.Join(" ", new[] { op.Number, op.Name }.Where(s => !string.IsNullOrWhiteSpace(s)));
        return name.Length == 0 ? "Операция без номера" : $"Операция {name}";
    }

    private static string Label(string number) => string.IsNullOrWhiteSpace(number) ? "без номера" : number;

    private static bool TryNumber(string s, out int n) =>
        int.TryParse(s?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out n);

    private static string Format(int n, OperationNumbering o)
    {
        var s = n.ToString(CultureInfo.InvariantCulture);
        return o.Pad && o.Digits > 0 ? s.PadLeft(o.Digits, '0') : s;
    }
}
