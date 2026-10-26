using ZiTech.Core.Model;
using ZiTech.Core.Ops;
using ZiTech.Core.Text;

namespace ZiTech.App.Views.Navigator;

/// <summary>Вид навигатора (переключатель над деревом).</summary>
public enum NavigatorMode
{
    Structure, ByEquipment, ByTooling,
    /// <summary>«Вид: порядок операций» — то же, что <see cref="Structure"/>.</summary>
    ByOrder = Structure,
    /// <summary>«Вид: по ресурсам» — операции, сгруппированные по оборудованию.</summary>
    ByResources = ByEquipment,
}

/// <summary>Готовность узла по проверке ТП (значок справа в строке дерева).</summary>
public enum NodeStatus { None, Ok, Incomplete, Error }

/// <summary>Отметки для дерева: статусы узлов и «добавлено в этом сеансе».</summary>
public sealed record NavigatorMarks(IReadOnlyDictionary<Guid, NodeStatus> Status, Func<Guid, bool> IsNew);

/// <summary>Статусы узлов из замечаний проверки ТП (<see cref="ZiTech.Core.Validation.Issue.TargetId"/>).</summary>
public static class NodeStatuses
{
    /// <summary>
    /// Операции и переходы: ошибка → <see cref="NodeStatus.Error"/>, предупреждение → <see cref="NodeStatus.Incomplete"/>,
    /// иначе <see cref="NodeStatus.Ok"/> («информация» готовность не портит). Операция берёт худший статус из своего и переходов.
    /// </summary>
    public static Dictionary<Guid, NodeStatus> From(TechProcess p, IEnumerable<ZiTech.Core.Validation.Issue> issues)
    {
        var own = new Dictionary<Guid, NodeStatus>();
        foreach (var i in issues)
        {
            if (i.TargetId is not { } id) continue;
            var s = i.Severity switch
            {
                ZiTech.Core.Validation.IssueSeverity.Error => NodeStatus.Error,
                ZiTech.Core.Validation.IssueSeverity.Warning => NodeStatus.Incomplete,
                _ => NodeStatus.Ok,
            };
            own[id] = Worst(own.GetValueOrDefault(id, NodeStatus.Ok), s);
        }
        var result = new Dictionary<Guid, NodeStatus>();
        foreach (var op in p.Operations())
        {
            var opStatus = own.GetValueOrDefault(op.Id, NodeStatus.Ok);
            foreach (var st in op.Children.OfType<Step>())
            {
                var ss = own.GetValueOrDefault(st.Id, NodeStatus.Ok);
                result[st.Id] = ss;
                opStatus = Worst(opStatus, ss);
            }
            result[op.Id] = opStatus;
        }
        return result;
    }

    private static NodeStatus Worst(NodeStatus a, NodeStatus b) => (NodeStatus)Math.Max((int)a, (int)b);
}

/// <summary>
/// «Добавлено в этом сеансе»: снимок Id узлов, ресурсов и материалов документа на момент первого обращения
/// (открытие окна документа). Всё, чего в снимке нет, — новое. Один снимок на документ.
/// </summary>
public sealed class SessionMarks
{
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ZiTech.App.ViewModels.DocumentViewModel, SessionMarks> All = new();
    private readonly HashSet<Guid> _baseline;

    private SessionMarks(TechProcess p) => _baseline = [.. Ids(p)];

    public static SessionMarks For(ZiTech.App.ViewModels.DocumentViewModel doc) => All.GetValue(doc, d => new SessionMarks(d.Process));

    public bool IsNew(Guid id) => !_baseline.Contains(id);

    /// <summary>Сколько объектов ТП добавлено в этом сеансе.</summary>
    public int AddedCount(TechProcess p) => Ids(p).Count(IsNew);

    private static IEnumerable<Guid> Ids(TechProcess p)
    {
        foreach (var n in p.AllNodes()) yield return n.Id;
        foreach (var r in ProcessObjects.AllResources(p))
            yield return r switch { Equipment e => e.Id, Worker w => w.Id, Tooling t => t.Id, _ => Guid.Empty };
        foreach (var m in p.Source.Materials) yield return m.Id;
    }
}

/// <summary>Что за элемент дерева (определяет иконку).</summary>
public enum NavItemKind { Root, Instruction, Operation, Step, Comment, Resources, Equipment, Worker, Tooling, Group, SourceData, Material }

/// <summary>
/// Элемент дерева навигатора без WPF: ключ (для сохранения раскрытия и выделения), подпись и объект,
/// который выбирается в редакторе (<see cref="TechProcess"/> или <see cref="ProcessNode"/>; у групп — null).
/// </summary>
public sealed record NavItem(string Key, NavItemKind Kind, string Label, object? Target, IReadOnlyList<NavItem> Children)
{
    /// <summary>Раскрыт при первом показе (ресурсы операции — свёрнуты).</summary>
    public bool ExpandedByDefault { get; init; } = true;

    /// <summary>Значок готовности (операции и переходы).</summary>
    public NodeStatus Status { get; init; }

    /// <summary>Создан в этом сеансе — полоска «добавлено».</summary>
    public bool IsNew { get; init; }
}

/// <summary>Построение дерева навигатора по модели ТП для каждого вида.</summary>
public static class NavigatorTree
{
    private const int ShortLength = 60;

    public static NavItem Build(TechProcess p, string rootTitle, NavigatorMode mode, NavigatorMarks? marks = null) => mode switch
    {
        NavigatorMode.ByEquipment => new NavItem("root", NavItemKind.Root, rootTitle, p,
            ProcessGrouping.ByEquipment(p).Select(g => Group(g, n => Label(n), marks)).ToList()),
        NavigatorMode.ByTooling => new NavItem("root", NavItemKind.Root, rootTitle, p,
            ProcessGrouping.ByTooling(p).Select(g => Group(g, n => QualifiedLabel(p, n), marks)).ToList()),
        _ => StructureRoot(p, rootTitle, marks),
    };

    /// <summary>Подпись узла: «005 Токарная», «1. Точить поверхность…», текст комментария или ТИ.</summary>
    public static string Label(ProcessNode n) => n switch
    {
        Operation op => Join(op.Number, op.Name.Trim().Length > 0 ? op.Name.Trim() : "Операция"),
        Step st => Short(st.Text) is { Length: > 0 } t
            ? (st.Number.Trim().Length > 0 ? $"{st.Number.Trim()}. {t}" : t)
            : (st.Number.Trim().Length > 0 ? $"{st.Number.Trim()}. Переход" : "Переход"),
        Comment c => Short(c.Text) is { Length: > 0 } t ? t : "Комментарий",
        TechInstruction ti => Short(ti.Text) is { Length: > 0 } t ? t : "Технологическая инструкция",
        _ => n.GetType().Name,
    };

    /// <summary>Подпись перехода с номером операции («005 / 1. Точить…») — для вида «По инструменту».</summary>
    public static string QualifiedLabel(TechProcess p, ProcessNode n)
    {
        if (n is Step && p.Locate(n.Id) is { Parent: Operation op } && op.Number.Trim().Length > 0)
            return $"{op.Number.Trim()} / {Label(n)}";
        return Label(n);
    }

    private static NavItem StructureRoot(TechProcess p, string rootTitle, NavigatorMarks? marks)
    {
        var children = new List<NavItem>();
        if (p.Source.Materials.Count > 0)
            children.Add(new NavItem("source", NavItemKind.SourceData, "Исходные данные", p,
                p.Source.Materials.Select(m => new NavItem("mat:" + m.Id, NavItemKind.Material, MaterialLabel(m), m, [])
                {
                    IsNew = marks?.IsNew(m.Id) ?? false,
                }).ToList()));
        children.AddRange(p.Children.Select(n => StructureItem(n, marks)));
        return new NavItem("root", NavItemKind.Root, rootTitle, p, children);
    }

    private static NavItem StructureItem(ProcessNode n, NavigatorMarks? marks)
    {
        var children = new List<NavItem>();
        if (n is Operation op)
        {
            children.AddRange(op.Equipment.Select(e => Resource(e, e.Id, NavItemKind.Equipment, marks)));
            children.AddRange(op.Workers.Select(w => Resource(w, w.Id, NavItemKind.Worker, marks)));
            children.AddRange(op.Tooling.Select(t => Resource(t, t.Id, NavItemKind.Tooling, marks)));
        }
        if (n is Step st)
            children.AddRange(st.Tooling.Select(t => Resource(t, t.Id, NavItemKind.Tooling, marks)));
        children.AddRange(n.GetChildren().Select(c => StructureItem(c, marks)));
        var kind = n switch
        {
            Operation => NavItemKind.Operation,
            Step => NavItemKind.Step,
            TechInstruction => NavItemKind.Instruction,
            _ => NavItemKind.Comment,
        };
        return new NavItem(n.Id.ToString(), kind, Label(n), n, children)
        {
            Status = n is Operation or Step && marks is not null ? marks.Status.GetValueOrDefault(n.Id, NodeStatus.None) : NodeStatus.None,
            IsNew = marks?.IsNew(n.Id) ?? false,
        };
    }

    /// <summary>Подпись ресурса в дереве: «Станок 16К20», «Токарь, 4 р.», «Резец 2103-0711»; пустой — название вида.</summary>
    public static string ResourceLabel(object item) => item switch
    {
        Equipment e => JoinParts(e.Name, e.Model) ?? JoinParts(e.Code) ?? "Оборудование",
        Worker w => (JoinParts(w.Profession) ?? JoinParts(w.ProfessionCode) ?? "Исполнитель") + ((w.Grade ?? "").Trim().Length > 0 ? $", {w.Grade!.Trim()} р." : ""),
        Tooling t => JoinParts(t.Name, t.Designation) ?? ToolingKinds.Title(t.Kind),
        MaterialRow m => MaterialLabel(m),
        _ => item.ToString() ?? "",
    };

    private static string MaterialLabel(MaterialRow m) => JoinParts(m.Name, m.Grade, m.Standard) ?? "Материал";

    private static string? JoinParts(params string?[] parts)
    {
        var s = string.Join(" ", parts.Select(x => (x ?? "").Trim()).Where(x => x.Length > 0));
        return s.Length == 0 ? null : s;
    }

    private static NavItem Resource(object item, Guid id, NavItemKind kind, NavigatorMarks? marks) =>
        new("item:" + id, kind, ResourceLabel(item), item, []) { IsNew = marks?.IsNew(id) ?? false };

    private static NavItem Group(NodeGroup g, Func<ProcessNode, string> label, NavigatorMarks? marks) =>
        new("group:" + g.Title, NavItemKind.Group, $"{g.Title} ({g.Nodes.Count})", null,
            g.Nodes.Select(n => new NavItem($"{g.Title}|{n.Id}", n is Step ? NavItemKind.Step : NavItemKind.Operation, label(n), n, [])
            {
                Status = marks?.Status.GetValueOrDefault(n.Id, NodeStatus.None) ?? NodeStatus.None,
                IsNew = marks?.IsNew(n.Id) ?? false,
            }).ToList());

    private static string Join(string a, string b) => a.Trim().Length > 0 ? $"{a.Trim()} {b}" : b;

    private static string Short(RichText t)
    {
        var s = t.ToPlain().ReplaceLineEndings(" ").Trim();
        return s.Length > ShortLength ? s[..ShortLength] + "…" : s;
    }
}
