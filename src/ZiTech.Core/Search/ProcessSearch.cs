using ZiTech.Core.Editing;
using ZiTech.Core.Model;
using ZiTech.Core.Text;

namespace ZiTech.Core.Search;

/// <summary>Где искать (история 28).</summary>
[Flags]
public enum SearchScope
{
    None = 0,
    /// <summary>Текст переходов, комментариев и технологических инструкций.</summary>
    StepText = 1,
    /// <summary>Поля оборудования, профессий и оснащения (операций и переходов).</summary>
    Resources = 2,
    /// <summary>Наименование, код, цех, участок, рабочее место, номер ИОТ операции.</summary>
    OperationFields = 4,
    All = StepText | Resources | OperationFields,
}

/// <summary>Найденное место: <see cref="TargetId"/> — узел, куда перейти (для ресурса — его операция или переход).</summary>
public sealed record Match(Guid TargetId, string Where, string Field, string Context);

/// <summary>
/// Поиск и групповая замена по ТП. Текст перехода обходится по кускам <see cref="TextRun"/>: вставленные объекты
/// (размеры, шероховатость…) не затрагиваются, а искомое, разорванное объектом или сменой начертания, не находится.
/// </summary>
public static class ProcessSearch
{
    public static IReadOnlyList<Match> Find(TechProcess p, string text, SearchScope scope, bool matchCase = false)
    {
        var result = new List<Match>();
        if (string.IsNullOrEmpty(text)) return result;
        var cmp = Comparison(matchCase);
        foreach (var s in Slots(p, scope))
        {
            var value = s.Get();
            var i = value.IndexOf(text, cmp);
            if (i >= 0) result.Add(new Match(s.TargetId, s.Where, s.Field, Context(value, i, text.Length)));
        }
        return result;
    }

    /// <summary>
    /// Заменить везде одной командой (одна строка в истории отмены). null — ничего не найдено.
    /// </summary>
    public static ReplaceAllCommand? ReplaceAll(TechProcess p, string find, string replace, SearchScope scope, bool matchCase = false)
    {
        if (string.IsNullOrEmpty(find)) return null;
        var cmp = Comparison(matchCase);
        var changes = new List<(Slot Slot, string Old, string New)>();
        foreach (var s in Slots(p, scope))
        {
            var old = s.Get();
            if (old.IndexOf(find, cmp) < 0) continue;
            changes.Add((s, old, old.Replace(find, replace ?? "", cmp)));
        }
        return changes.Count == 0 ? null : new ReplaceAllCommand(changes.Select(c => (c.Slot.Set, c.Old, c.New)).ToList());
    }

    private static StringComparison Comparison(bool matchCase) =>
        matchCase ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;

    private static string Context(string value, int index, int length)
    {
        const int pad = 30;
        var from = Math.Max(0, index - pad);
        var to = Math.Min(value.Length, index + length + pad);
        return (from > 0 ? "…" : "") + value[from..to].Replace('\n', ' ') + (to < value.Length ? "…" : "");
    }

    /// <summary>Одно строковое поле модели с владельцем-целью перехода.</summary>
    internal sealed record Slot(Guid TargetId, string Where, string Field, Func<string> Get, Action<string> Set);

    internal static IEnumerable<Slot> Slots(TechProcess p, SearchScope scope)
    {
        foreach (var n in p.AllNodes())
        {
            switch (n)
            {
                case Operation op:
                    var opTitle = $"Операция {op.Number}".Trim();
                    if (scope.HasFlag(SearchScope.OperationFields))
                    {
                        yield return Field(op.Id, opTitle, "Наименование", () => op.Name, v => op.Name = v);
                        yield return Field(op.Id, opTitle, "Код", () => op.Code, v => op.Code = v);
                        yield return Field(op.Id, opTitle, "Цех", () => op.Workshop, v => op.Workshop = v);
                        yield return Field(op.Id, opTitle, "Участок", () => op.Section, v => op.Section = v);
                        yield return Field(op.Id, opTitle, "Рабочее место", () => op.Workplace, v => op.Workplace = v);
                        yield return Field(op.Id, opTitle, "Номер ИОТ", () => op.IotNumber, v => op.IotNumber = v);
                    }
                    if (scope.HasFlag(SearchScope.Resources))
                    {
                        foreach (var s in ResourceSlots(op.Id, opTitle, op.Equipment, op.Workers, op.Tooling)) yield return s;
                    }
                    break;
                case Step st:
                    var stTitle = $"Переход {st.Number}".Trim();
                    if (scope.HasFlag(SearchScope.StepText))
                        foreach (var s in TextSlots(st.Id, stTitle, st.Text)) yield return s;
                    if (scope.HasFlag(SearchScope.Resources))
                        foreach (var s in ResourceSlots(st.Id, stTitle, [], [], st.Tooling)) yield return s;
                    break;
                case Comment c when scope.HasFlag(SearchScope.StepText):
                    foreach (var s in TextSlots(c.Id, "Комментарий", c.Text)) yield return s;
                    break;
                case TechInstruction ti when scope.HasFlag(SearchScope.StepText):
                    foreach (var s in TextSlots(ti.Id, "Технологическая инструкция", ti.Text)) yield return s;
                    break;
            }
        }
    }

    private static Slot Field(Guid id, string where, string field, Func<string> get, Action<string> set) =>
        new(id, where, field, () => get() ?? "", set);

    private static IEnumerable<Slot> TextSlots(Guid id, string where, RichText text)
    {
        foreach (var run in text.Segments.OfType<TextRun>())
            yield return new Slot(id, where, "Текст", () => run.Text ?? "", v => run.Text = v);
    }

    private static IEnumerable<Slot> ResourceSlots(Guid id, string where,
        IEnumerable<Equipment> equipment, IEnumerable<Worker> workers, IEnumerable<Tooling> tooling)
    {
        foreach (var e in equipment)
        {
            yield return Field(id, where, "Оборудование: код", () => e.Code, v => e.Code = v);
            yield return Field(id, where, "Оборудование: наименование", () => e.Name, v => e.Name = v);
            yield return Field(id, where, "Оборудование: модель", () => e.Model, v => e.Model = v);
            yield return Field(id, where, "Оборудование: УЧПУ", () => e.CncDevice, v => e.CncDevice = v);
            yield return Field(id, where, "Оборудование: инв. номер", () => e.InventoryNo, v => e.InventoryNo = v);
        }
        foreach (var w in workers)
        {
            yield return Field(id, where, "Профессия: код", () => w.ProfessionCode, v => w.ProfessionCode = v);
            yield return Field(id, where, "Профессия", () => w.Profession, v => w.Profession = v);
            yield return Field(id, where, "Профессия: разряд", () => w.Grade, v => w.Grade = v);
            yield return Field(id, where, "Профессия: СМ", () => w.Sm, v => w.Sm = v);
            yield return Field(id, where, "Профессия: УТ", () => w.Ut, v => w.Ut = v);
        }
        foreach (var t in tooling)
        {
            yield return Field(id, where, "Оснащение: наименование", () => t.Name, v => t.Name = v);
            yield return Field(id, where, "Оснащение: обозначение", () => t.Designation, v => t.Designation = v);
            yield return Field(id, where, "Оснащение: стандарт", () => t.Standard, v => t.Standard = v);
            yield return Field(id, where, "Оснащение: единица", () => t.ConsumptionUnit, v => t.ConsumptionUnit = v);
        }
    }
}
