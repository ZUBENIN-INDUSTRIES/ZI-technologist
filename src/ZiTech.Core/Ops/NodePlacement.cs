using ZiTech.Core.Model;

namespace ZiTech.Core.Ops;

/// <summary>Вид добавляемого узла (меню «Добавить ▾»).</summary>
public enum NodeKind { Operation, Step, Comment, Instruction }

/// <summary>Куда вставлять: родитель (<c>null</c> — корень ТП) и позиция в его списке.</summary>
public readonly record struct Placement(Guid? ParentId, int Index);

/// <summary>
/// Правила «куда встанет узел» для навигатора: добавление по выбранному узлу, вставка из буфера, перетаскивание.
/// null — сюда нельзя (кнопка недоступна, перетаскивание запрещено).
/// </summary>
public static class NodePlacement
{
    /// <summary>Новый узел вида <paramref name="kind"/>.</summary>
    public static ProcessNode Create(NodeKind kind) => kind switch
    {
        NodeKind.Operation => new Operation(),
        NodeKind.Step => new Step(),
        NodeKind.Comment => new Comment(),
        _ => new TechInstruction(),
    };

    /// <summary>
    /// «Добавить ▾» при выбранном узле (<paramref name="selectedId"/> null — корень):
    /// операция — после операции выбранного узла (у корня — в конец); переход — в конец выбранной операции
    /// или после выбранного перехода/комментария; комментарий — в выбранный корень/операцию/переход,
    /// у комментария и ТИ — следом за ними; ТИ — в начало ТП после уже имеющихся ТИ.
    /// </summary>
    public static Placement? ForAdd(TechProcess p, Guid? selectedId, NodeKind kind)
    {
        var node = selectedId is { } id ? p.Find(id) : null;
        switch (kind)
        {
            case NodeKind.Instruction:
                var k = 0;
                while (k < p.Children.Count && p.Children[k] is TechInstruction) k++;
                return new Placement(null, k);

            case NodeKind.Operation:
                if (node is null) return new Placement(null, p.Children.Count);
                return new Placement(null, p.Children.IndexOf(TopLevelOf(p, node)) + 1);

            case NodeKind.Step:
                switch (node)
                {
                    case Operation op: return new Placement(op.Id, op.Children.Count);
                    case null or TechInstruction: return null;
                }
                // Переход или комментарий: следом за ним (комментарий перехода — следом за переходом).
                var loc = p.Locate(node.Id)!.Value;
                if (loc.Parent is Operation parentOp) return new Placement(parentOp.Id, loc.Index + 1);
                if (loc.Parent is Step parentStep)
                {
                    var stepLoc = p.Locate(parentStep.Id)!.Value;
                    return new Placement(((ProcessNode)stepLoc.Parent).Id, stepLoc.Index + 1);
                }
                return null;

            default: // Comment
                switch (node)
                {
                    case null: return new Placement(null, p.Children.Count);
                    case Operation or Step: return new Placement(node.Id, node.GetChildren().Count);
                }
                var l = p.Locate(node.Id)!.Value;
                return new Placement(l.Parent is ProcessNode pn ? pn.Id : null, l.Index + 1);
        }
    }

    /// <summary>
    /// Вставка из буфера: в выбранный узел, если он может содержать все вставляемые узлы (в конец);
    /// иначе — следом за выбранным или за ближайшим предком, в чей список узлы помещаются.
    /// </summary>
    public static Placement? ForPaste(TechProcess p, Guid? selectedId, IReadOnlyList<ProcessNode> nodes)
    {
        if (nodes.Count == 0) return null;
        var node = selectedId is { } id ? p.Find(id) : null;
        if (node is null) return AcceptsAll(null, nodes) ? new Placement(null, p.Children.Count) : null;
        if (AcceptsAll(node, nodes)) return new Placement(node.Id, node.GetChildren().Count);

        var current = node;
        while (true)
        {
            var loc = p.Locate(current.Id)!.Value;
            var parent = loc.Parent as ProcessNode;
            if (AcceptsAll(parent, nodes)) return new Placement(parent?.Id, loc.Index + 1);
            if (parent is null) return null;
            current = parent;
        }
    }

    /// <summary>
    /// Перетаскивание на узел <paramref name="targetId"/> (null — на корень): внутрь, если цель может содержать
    /// перетаскиваемые узлы (в конец); иначе перед целью в её списке. Нельзя бросить узел на себя или внутрь себя.
    /// </summary>
    public static Placement? ForDrop(TechProcess p, Guid? targetId, IReadOnlyList<ProcessNode> nodes)
    {
        if (nodes.Count == 0) return null;
        var target = targetId is { } id ? p.Find(id) : null;
        if (target is null) return AcceptsAll(null, nodes) ? new Placement(null, p.Children.Count) : null;
        if (nodes.Any(n => n.Id == target.Id || Contains(n, target.Id))) return null;
        if (AcceptsAll(target, nodes)) return new Placement(target.Id, target.GetChildren().Count);
        var loc = p.Locate(target.Id)!.Value;
        var parent = loc.Parent as ProcessNode;
        return AcceptsAll(parent, nodes) ? new Placement(parent?.Id, loc.Index) : null;
    }

    /// <summary>Может ли родитель (null — корень ТП) принять все узлы.</summary>
    public static bool AcceptsAll(ProcessNode? parent, IEnumerable<ProcessNode> nodes) =>
        nodes.All(n => parent is null ? n is Operation or Comment or TechInstruction : parent.CanContain(n));

    /// <summary>Узел верхнего уровня, в поддереве которого лежит <paramref name="node"/>.</summary>
    public static ProcessNode TopLevelOf(TechProcess p, ProcessNode node) =>
        p.Children.First(t => t.Id == node.Id || Contains(t, node.Id));

    private static bool Contains(ProcessNode node, Guid id) => node.GetChildren().Any(c => c.Id == id || Contains(c, id));
}
