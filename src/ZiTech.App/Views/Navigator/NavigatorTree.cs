using ZiTech.Core.Model;
using ZiTech.Core.Ops;
using ZiTech.Core.Text;

namespace ZiTech.App.Views.Navigator;

/// <summary>Вид навигатора (переключатель над деревом).</summary>
public enum NavigatorMode { Structure, ByEquipment, ByTooling }

/// <summary>Что за элемент дерева (определяет иконку).</summary>
public enum NavItemKind { Root, Instruction, Operation, Step, Comment, Resources, Equipment, Worker, Tooling, Group }

/// <summary>
/// Элемент дерева навигатора без WPF: ключ (для сохранения раскрытия и выделения), подпись и объект,
/// который выбирается в редакторе (<see cref="TechProcess"/> или <see cref="ProcessNode"/>; у групп — null).
/// </summary>
public sealed record NavItem(string Key, NavItemKind Kind, string Label, object? Target, IReadOnlyList<NavItem> Children)
{
    /// <summary>Раскрыт при первом показе (ресурсы операции — свёрнуты).</summary>
    public bool ExpandedByDefault { get; init; } = true;
}

/// <summary>Построение дерева навигатора по модели ТП для каждого вида.</summary>
public static class NavigatorTree
{
    private const int ShortLength = 60;

    public static NavItem Build(TechProcess p, string rootTitle, NavigatorMode mode) => mode switch
    {
        NavigatorMode.ByEquipment => new NavItem("root", NavItemKind.Root, rootTitle, p,
            ProcessGrouping.ByEquipment(p).Select(g => Group(g, n => Label(n))).ToList()),
        NavigatorMode.ByTooling => new NavItem("root", NavItemKind.Root, rootTitle, p,
            ProcessGrouping.ByTooling(p).Select(g => Group(g, n => QualifiedLabel(p, n))).ToList()),
        _ => new NavItem("root", NavItemKind.Root, rootTitle, p, p.Children.Select(StructureItem).ToList()),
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

    private static NavItem StructureItem(ProcessNode n)
    {
        var children = new List<NavItem>();
        if (n is Operation op)
        {
            var resources = op.Equipment.Select(e => Resource(e, NavItemKind.Equipment, op))
                .Concat(op.Workers.Select(w => Resource(w, NavItemKind.Worker, op)))
                .Concat(op.Tooling.Select(t => Resource(t, NavItemKind.Tooling, op)))
                .OfType<NavItem>().ToList();
            if (resources.Count > 0)
                children.Add(new NavItem("res:" + op.Id, NavItemKind.Resources, $"Оборудование и оснащение ({resources.Count})", op, resources)
                {
                    ExpandedByDefault = false,
                });
        }
        children.AddRange(n.GetChildren().Select(StructureItem));
        var kind = n switch
        {
            Operation => NavItemKind.Operation,
            Step => NavItemKind.Step,
            TechInstruction => NavItemKind.Instruction,
            _ => NavItemKind.Comment,
        };
        return new NavItem(n.Id.ToString(), kind, Label(n), n, children);
    }

    private static NavItem? Resource(object item, NavItemKind kind, Operation owner)
    {
        if (ProcessObjects.Label(item) is not { } label) return null;
        var id = item switch { Equipment e => e.Id, Worker w => w.Id, Tooling t => t.Id, _ => Guid.Empty };
        return new NavItem("item:" + id, kind, label, owner, []);
    }

    private static NavItem Group(NodeGroup g, Func<ProcessNode, string> label) =>
        new("group:" + g.Title, NavItemKind.Group, $"{g.Title} ({g.Nodes.Count})", null,
            g.Nodes.Select(n => new NavItem($"{g.Title}|{n.Id}", n is Step ? NavItemKind.Step : NavItemKind.Operation, label(n), n, [])).ToList());

    private static string Join(string a, string b) => a.Trim().Length > 0 ? $"{a.Trim()} {b}" : b;

    private static string Short(RichText t)
    {
        var s = t.ToPlain().ReplaceLineEndings(" ").Trim();
        return s.Length > ShortLength ? s[..ShortLength] + "…" : s;
    }
}
