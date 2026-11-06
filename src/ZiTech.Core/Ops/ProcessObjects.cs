using System.Globalization;
using ZiTech.Core.Model;

namespace ZiTech.Core.Ops;

/// <summary>Ресурс, уже введённый в ТП: подпись для меню «Объекты из ТП ▸» и сама карточка (<see cref="Equipment"/>, <see cref="Worker"/>, <see cref="Tooling"/>).</summary>
public sealed record ProcessObject(string Label, object Item);

/// <summary>Группа навигатора в видах «По оборудованию» / «По инструменту».</summary>
public sealed record NodeGroup(string Title, IReadOnlyList<ProcessNode> Nodes);

/// <summary>Сокращения видов оснащения, как в картах.</summary>
public static class ToolingKinds
{
    /// <summary>Код вида: ПР, РИ, ВИ, СИ, СП, СЛ; материал — ВМ, СОЖ — СОЖ.</summary>
    public static string Code(ToolingKind k) => k switch
    {
        ToolingKind.Fixture => "ПР",
        ToolingKind.CuttingTool => "РИ",
        ToolingKind.AuxTool => "ВИ",
        ToolingKind.MeasuringTool => "СИ",
        ToolingKind.Special => "СП",
        ToolingKind.Locksmith => "СЛ",
        ToolingKind.Material => "ВМ",
        _ => "СОЖ",
    };

    /// <summary>Название вида по-русски.</summary>
    public static string Title(ToolingKind k) => k switch
    {
        ToolingKind.Fixture => "Приспособление",
        ToolingKind.CuttingTool => "Режущий инструмент",
        ToolingKind.AuxTool => "Вспомогательный инструмент",
        ToolingKind.MeasuringTool => "Средство измерения",
        ToolingKind.Special => "Специальный инструмент",
        ToolingKind.Locksmith => "Слесарный инструмент",
        ToolingKind.Material => "Материал",
        _ => "Смазочно-охлаждающая жидкость",
    };

    private static readonly IReadOnlyList<ToolingKind> ToolKinds =
        [ToolingKind.Fixture, ToolingKind.CuttingTool, ToolingKind.AuxTool, ToolingKind.MeasuringTool, ToolingKind.Special, ToolingKind.Locksmith];

    private static readonly IReadOnlyList<ToolingKind> MaterialKinds = [ToolingKind.Material, ToolingKind.Coolant];

    /// <summary>Виды, на которые можно сменить вид этой оснастки: у материала — ВМ и СОЖ, у инструмента — шесть остальных.</summary>
    public static IReadOnlyList<ToolingKind> Allowed(Tooling t) => IsMaterial(t.Kind) ? MaterialKinds : ToolKinds;

    /// <summary>Материал или СОЖ (карточка материала), а не приспособление/инструмент.</summary>
    public static bool IsMaterial(ToolingKind k) => k is ToolingKind.Material or ToolingKind.Coolant;
}

/// <summary>«Объекты из ТП»: ресурсы, уже введённые в этом ТП, — для повторного ввода и автодополнения.</summary>
public static class ProcessObjects
{
    private static readonly StringComparer RuOrder = StringComparer.Create(CultureInfo.GetCultureInfo("ru-RU"), ignoreCase: true);

    /// <summary>Подпись ресурса: «ОБОР: Наименование Модель», «ПРОФ: Профессия Код», «РИ: Наименование Обозначение»; пустой ресурс — null.</summary>
    public static string? Label(object item) => item switch
    {
        Equipment e => Prefixed("ОБОР", Join(e.Name, e.Model) ?? Join(e.Code)),
        Worker w => Prefixed("ПРОФ", Join(w.Profession, w.ProfessionCode)),
        Tooling t => Prefixed(ToolingKinds.Code(t.Kind), Join(t.Name, t.Designation)),
        _ => null,
    };

    /// <summary>Все различные ресурсы ТП в порядке первого появления (оборудование, профессии, оснащение операций и переходов).</summary>
    public static IReadOnlyList<ProcessObject> Collect(TechProcess p)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var result = new List<ProcessObject>();
        foreach (var item in AllResources(p))
            if (Label(item) is { } label && seen.Add(label))
                result.Add(new ProcessObject(label, item));
        return result;
    }

    /// <summary>Различные непустые значения поля по всем ресурсам вида <typeparamref name="T"/> в ТП, по алфавиту (для автодополнения).</summary>
    public static IReadOnlyList<string> Values<T>(TechProcess p, Func<T, string> field) =>
        AllResources(p).OfType<T>().Select(field).Select(v => (v ?? "").Trim()).Where(v => v.Length > 0)
            .Distinct(StringComparer.Ordinal).Order(RuOrder).ToList();

    /// <summary>Все карточки ресурсов ТП в порядке обхода.</summary>
    public static IEnumerable<object> AllResources(TechProcess p)
    {
        foreach (var op in p.Operations())
        {
            foreach (var e in op.Equipment) yield return e;
            foreach (var w in op.Workers) yield return w;
            foreach (var t in op.Tooling) yield return t;
            foreach (var st in op.Children.OfType<Step>())
                foreach (var t in st.Tooling) yield return t;
        }
    }

    private static string? Prefixed(string prefix, string? body) => body is null ? null : $"{prefix}: {body}";

    internal static string? Join(params string[] parts)
    {
        var s = string.Join(" ", parts.Select(x => (x ?? "").Trim()).Where(x => x.Length > 0));
        return s.Length == 0 ? null : s;
    }
}

/// <summary>Группировки навигатора: «По оборудованию» и «По инструменту».</summary>
public static class ProcessGrouping
{
    public const string NoEquipment = "Без оборудования";

    /// <summary>Операции по оборудованию («Наименование Модель»); операция с несколькими станками — в каждой группе; без оборудования — в конце.</summary>
    public static IReadOnlyList<NodeGroup> ByEquipment(TechProcess p)
    {
        var groups = new Dictionary<string, List<ProcessNode>>(StringComparer.Ordinal);
        var order = new List<string>();
        var none = new List<ProcessNode>();
        foreach (var op in p.Operations())
        {
            var titles = op.Equipment.Select(e => ProcessObjects.Join(e.Name, e.Model) ?? ProcessObjects.Join(e.Code))
                .OfType<string>().Distinct().ToList();
            if (titles.Count == 0) none.Add(op);
            foreach (var t in titles) Add(groups, order, t, op);
        }
        var result = order.Select(t => new NodeGroup(t, groups[t])).ToList();
        if (none.Count > 0) result.Add(new NodeGroup(NoEquipment, none));
        return result;
    }

    /// <summary>Оснащение («РИ: Резец …») → операции (оснащение операции) и переходы (оснащение перехода), где оно применяется.</summary>
    public static IReadOnlyList<NodeGroup> ByTooling(TechProcess p)
    {
        var groups = new Dictionary<string, List<ProcessNode>>(StringComparer.Ordinal);
        var order = new List<string>();
        foreach (var op in p.Operations())
        {
            foreach (var t in op.Tooling)
                if (ProcessObjects.Label(t) is { } l) Add(groups, order, l, op);
            foreach (var st in op.Children.OfType<Step>())
                foreach (var t in st.Tooling)
                    if (ProcessObjects.Label(t) is { } l) Add(groups, order, l, st);
        }
        return order.Select(t => new NodeGroup(t, groups[t])).ToList();
    }

    private static void Add(Dictionary<string, List<ProcessNode>> groups, List<string> order, string title, ProcessNode node)
    {
        if (!groups.TryGetValue(title, out var list))
        {
            groups[title] = list = [];
            order.Add(title);
        }
        if (!list.Contains(node)) list.Add(node);
    }
}
