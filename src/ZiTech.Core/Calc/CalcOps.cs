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
