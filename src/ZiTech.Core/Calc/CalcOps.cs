using System.Reflection;
using ZiTech.Core.Editing;
using ZiTech.Core.Model;

namespace ZiTech.Core.Calc;

/// <summary>
/// Команды правки расчётов: каждая — одна отменяемая правка вместе с пересчётом производных значений.
/// </summary>
public static class CalcOps
{
    /// <summary>
    /// Изменить строку материала и пересчитать заготовку (масса, норма, КИМ) одной правкой.
    /// <paramref name="change"/> правит копию строки. Ничего не изменилось — null (команда не нужна).
    /// </summary>
    public static IEditCommand? EditMaterial(MaterialRow row, PartInfo part, Action<MaterialRow> change)
    {
        var edited = Copy(row);
        change(edited);
        Recalculate(row, part, edited, part);
        var parts = Diff(row, edited);
        return parts.Length == 0 ? null : ProcessOps.Composite("Материал", parts);
    }

    /// <summary>
    /// Изменить сведения о ДСЕ и пересчитать КИМ всех материалов одной правкой. Ничего не изменилось — null.
    /// </summary>
    public static IEditCommand? EditPart(TechProcess p, Action<PartInfo> change)
    {
        var part = Copy(p.Source.Part);
        change(part);
        var parts = Diff(p.Source.Part, part).ToList();
        if (parts.Count == 0) return null;
        foreach (var row in p.Source.Materials)
        {
            var edited = Copy(row);
            Recalculate(row, p.Source.Part, edited, part);
            parts.AddRange(Diff(row, edited));
        }
        return ProcessOps.Composite("Сведения о ДСЕ", parts.ToArray());
    }

    /// <summary>Заменить режим перехода (правку делают на копии <see cref="CuttingCalculator.Clone"/>).</summary>
    public static IEditCommand SetMode(Step step, CuttingMode mode) =>
        ProcessOps.SetProperty(step, nameof(Step.Mode), mode);

    /// <summary>Норма: пусто или 0 возвращает расчёт.</summary>
    public static IEditCommand SetNorm(TimeNorm norm, string property, double? value) =>
        ProcessOps.SetProperty(norm, property, value is null or 0 ? null : value);

    /// <summary>
    /// «Пересчитать всё»: режимы резания всех переходов ТП (как «Выполнить расчёт» на вкладке «Режимы»);
    /// нормы времени операций выводятся из них (<see cref="NormCalculator"/>). Одна отменяемая правка;
    /// Command = null — ничего не изменилось. Skipped — переходы механообработки, для которых не хватает данных на То;
    /// Warnings — превышение паспорта станка (nmax, Nmax) с указанием перехода.
    /// </summary>
    public static (IEditCommand? Command, IReadOnlyList<string> Skipped, IReadOnlyList<string> Warnings) RecalculateAll(TechProcess p)
    {
        var parts = new List<IEditCommand>();
        var skipped = new List<string>();
        var warnings = new List<string>();
        foreach (var step in p.AllNodes().OfType<Step>())
        {
            if (!ModeKinds.IsCutting(step.Mode.Kind)) continue;
            var mode = Computed(p, step);
            if (!SameMode(step.Mode, mode)) parts.Add(SetMode(step, mode));
            var label = StepLabel(p.Locate(step.Id)?.Parent as Operation, step);
            if (CuttingCalculator.Get(mode, ModeKeys.To) is null && step.Norm.To is null or 0)
                skipped.Add(label + ": не хватает данных для То (D, V или n, So, L)");
            var limits = new List<string>();
            CuttingCalculator.CheckLimits(mode, MachineOf(p, step), limits);
            warnings.AddRange(limits.Select(w => label + ": " + w));
        }
        return (parts.Count == 0 ? null : ProcessOps.Composite("Пересчитать всё", parts.ToArray()), skipped, warnings);
    }

    /// <summary>
    /// «Рассчитать режим» одного перехода (как на вкладке «Режимы»): n/V, Sм, То и строка режима по введённым параметрам
    /// и паспорту станка операции. null — переход не механообработки или ничего не изменилось.
    /// </summary>
    public static IEditCommand? RecalculateStep(TechProcess p, Step step)
    {
        if (!ModeKinds.IsCutting(step.Mode.Kind)) return null;
        var mode = Computed(p, step);
        return SameMode(step.Mode, mode) ? null : SetMode(step, mode);
    }

    /// <summary>Пересчитанная копия режима перехода.</summary>
    private static CuttingMode Computed(TechProcess p, Step step)
    {
        var mode = CuttingCalculator.Clone(step.Mode);
        CuttingCalculator.Compute(mode, MachineOf(p, step), []);
        return mode;
    }

    /// <summary>Станок операции перехода: первый с паспортными данными, иначе первый (как вкладка «Режимы»).</summary>
    private static Equipment? MachineOf(TechProcess p, Step step)
    {
        if (p.Locate(step.Id)?.Parent is not Operation op) return null;
        return op.Equipment.FirstOrDefault(e => e.MaxSpindleRpm is not null || e.MaxPowerKw is not null) ?? op.Equipment.FirstOrDefault();
    }

    private static bool SameMode(CuttingMode a, CuttingMode b) =>
        a.Kind == b.Kind && a.ModeLine == b.ModeLine && a.ModeLineManual == b.ModeLineManual
        && a.Values.Count == b.Values.Count
        && a.Values.All(kv => b.Values.TryGetValue(kv.Key, out var v) && Nullable.Equals(v.Value, kv.Value.Value) && v.Unit == kv.Value.Unit);

    private static string StepLabel(Operation? op, Step step)
    {
        var number = string.IsNullOrWhiteSpace(step.Number)
            ? (op is null ? "" : (op.Children.OfType<Step>().ToList().IndexOf(step) + 1).ToString())
            : step.Number;
        var owner = op is null ? "" : $"Операция {op.Number} {op.Name}".TrimEnd() + ", ";
        return $"{owner}переход {number}".TrimEnd();
    }

    /// <summary>
    /// Пересчёт правленой копии: длина заготовки (если не ручная) по размерам детали, затем масса, норма и КИМ.
    /// Длина, введённая раньше флага (не равная расчётной), считается ручной и не перетирается.
    /// </summary>
    private static void Recalculate(MaterialRow original, PartInfo originalPart, MaterialRow edited, PartInfo part)
    {
        if (edited.BlankLengthManual == original.BlankLengthManual)
        {
            if (edited.BlankLength != original.BlankLength) edited.BlankLengthManual = edited.BlankLength is not null;
            else if (!original.BlankLengthManual && original.BlankLength is not null && BlankAdvisor.IsRolled(original.Shape)
                     && original.BlankLength != AutoLength(original, originalPart))
                edited.BlankLengthManual = true;
        }
        if (!edited.BlankLengthManual && BlankAdvisor.IsRolled(edited.Shape)) edited.BlankLength = AutoLength(edited, part);
        BlankCalculator.Compute(edited, part);
    }

    private static double? AutoLength(MaterialRow row, PartInfo part) =>
        BlankAdvisor.IsRolled(row.Shape) ? BlankAdvisor.SuggestLength(part, BlankAdvisor.AllowanceFor(row.Shape, part)) : null;

    private static IEditCommand[] Diff<T>(T target, T edited) where T : class =>
        typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p is { CanRead: true, CanWrite: true } && p.Name != "Id" && !Equals(p.GetValue(target), p.GetValue(edited)))
            .Select(p => ProcessOps.SetProperty(target, p.Name, p.GetValue(edited)))
            .ToArray();

    private static T Copy<T>(T source) where T : class, new()
    {
        var copy = new T();
        foreach (var p in typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => p is { CanRead: true, CanWrite: true }))
            p.SetValue(copy, p.GetValue(source));
        return copy;
    }
}
