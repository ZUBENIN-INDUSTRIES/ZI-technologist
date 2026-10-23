using System.Reflection;
using ZiTech.Core.Model;

namespace ZiTech.Core.Editing;

/// <summary>
/// Фабрики команд правки дерева ТП и свойств. Команда ищет узлы по Id в момент выполнения,
/// поэтому переживает цепочки отмены/повтора. Структурные команды после Do/Undo вызывают
/// <see cref="Numbering.Apply"/>. Недопустимая вставка (переход в корень и т. п.) — <see cref="InvalidOperationException"/>.
/// <c>parentId == null</c> означает корень ТП.
/// </summary>
public static class ProcessOps
{
    /// <summary>Добавить операцию в конец ТП (или в позицию <paramref name="index"/> списка корня).</summary>
    public static IEditCommand AddOperation(Operation? op = null, int? index = null) =>
        new InsertCommand("Добавить операцию", null, index, [op ?? new Operation()]);

    /// <summary>Добавить переход в операцию.</summary>
    public static IEditCommand AddStep(Guid operationId, Step? step = null, int? index = null) =>
        new InsertCommand("Добавить переход", operationId, index, [step ?? new Step()]);

    /// <summary>Добавить комментарий в корень, операцию или переход.</summary>
    public static IEditCommand AddComment(Guid? parentId, Comment? comment = null, int? index = null) =>
        new InsertCommand("Добавить комментарий", parentId, index, [comment ?? new Comment()]);

    /// <summary>Добавить технологическую инструкцию в корень.</summary>
    public static IEditCommand AddInstruction(TechInstruction? ti = null, int? index = null) =>
        new InsertCommand("Добавить ТИ", null, index, [ti ?? new TechInstruction()]);

    /// <summary>«Вставить выше»: узел встаёт перед <paramref name="targetId"/> в том же списке.</summary>
    public static IEditCommand InsertBefore(Guid targetId, ProcessNode node) => new InsertBeforeCommand(targetId, node);

    /// <summary>Удалить узел (вместе с детьми).</summary>
    public static IEditCommand Remove(Guid nodeId) => new RemoveCommand(nodeId);

    /// <summary>Сдвинуть узел в своём списке: −1 — вверх, +1 — вниз (за край — без изменений).</summary>
    public static IEditCommand Move(Guid nodeId, int delta) => new MoveCommand(nodeId, delta);

    /// <summary>Перенести узел к другому родителю в позицию <paramref name="index"/> (перетаскивание).</summary>
    public static IEditCommand MoveTo(Guid nodeId, Guid? newParentId, int index) => new MoveToCommand(nodeId, newParentId, index);

    /// <summary>Вставить узлы (из буфера) в родителя начиная с позиции <paramref name="index"/>.</summary>
    public static IEditCommand Paste(Guid? parentId, int index, IReadOnlyList<ProcessNode> nodes) =>
        new InsertCommand("Вставить", parentId, index, nodes.ToList());

    /// <summary>Изменить свойство объекта модели (по имени публичного свойства).</summary>
    public static IEditCommand SetProperty(object target, string property, object? oldValue, object? newValue) =>
        new SetPropertyCommand(target, property, oldValue, newValue);

    /// <summary>Несколько команд как одна (одна строка в истории отмены).</summary>
    public static IEditCommand Composite(string title, params IEditCommand[] parts) => new CompositeCommand(title, parts);

    /// <summary>Название типа узла для сообщений.</summary>
    public static string NodeName(ProcessNode n) => n switch
    {
        Operation => "Операция",
        Step => "Переход",
        Comment => "Комментарий",
        TechInstruction => "Технологическая инструкция",
        _ => n.GetType().Name,
    };

    // ── Общие помощники ──

    private static List<ProcessNode> ResolveList(TechProcess p, Guid? parentId, IEnumerable<ProcessNode> nodes)
    {
        if (parentId is null)
        {
            foreach (var n in nodes)
                if (n is not (Operation or Comment or TechInstruction))
                    throw new InvalidOperationException($"«{NodeName(n)}» нельзя добавить на верхний уровень ТП.");
            return p.Children;
        }
        var parent = p.Find(parentId.Value) ?? throw new InvalidOperationException("Родительский узел не найден.");
        foreach (var n in nodes)
            if (!parent.CanContain(n))
                throw new InvalidOperationException($"«{NodeName(n)}» нельзя добавить в «{NodeName(parent)}».");
        return parent.GetChildren();
    }

    private static (Guid? ParentId, List<ProcessNode> List, int Index) LocateOrThrow(TechProcess p, Guid nodeId)
    {
        var loc = p.Locate(nodeId) ?? throw new InvalidOperationException("Узел не найден.");
        return (loc.Parent is ProcessNode pn ? pn.Id : null, loc.List, loc.Index);
    }

    private sealed class InsertCommand(string title, Guid? parentId, int? index, List<ProcessNode> nodes) : IEditCommand
    {
        public string Title => title;

        public void Do(TechProcess p)
        {
            var list = ResolveList(p, parentId, nodes);
            var at = Math.Clamp(index ?? list.Count, 0, list.Count);
            list.InsertRange(at, nodes);
            Numbering.Apply(p);
        }

        public void Undo(TechProcess p)
        {
            var list = ResolveList(p, parentId, nodes);
            foreach (var n in nodes) list.Remove(n);
            Numbering.Apply(p);
        }
    }

    private sealed class InsertBeforeCommand(Guid targetId, ProcessNode node) : IEditCommand
    {
        private Guid? _parentId;
        public string Title => "Вставить выше";

        public void Do(TechProcess p)
        {
            var (parentId, list, index) = LocateOrThrow(p, targetId);
            ResolveList(p, parentId, [node]);
            _parentId = parentId;
            list.Insert(index, node);
            Numbering.Apply(p);
        }

        public void Undo(TechProcess p)
        {
            ResolveList(p, _parentId, [node]).Remove(node);
            Numbering.Apply(p);
        }
    }

    private sealed class RemoveCommand(Guid nodeId) : IEditCommand
    {
        private Guid? _parentId;
        private int _index;
        private ProcessNode? _node;
        public string Title => "Удалить";

        public void Do(TechProcess p)
        {
            var (parentId, list, index) = LocateOrThrow(p, nodeId);
            (_parentId, _index, _node) = (parentId, index, list[index]);
            list.RemoveAt(index);
            Numbering.Apply(p);
        }

        public void Undo(TechProcess p)
        {
            var list = ResolveList(p, _parentId, [_node!]);
            list.Insert(Math.Min(_index, list.Count), _node!);
            Numbering.Apply(p);
        }
    }

    private sealed class MoveCommand(Guid nodeId, int delta) : IEditCommand
    {
        private int _from, _to;
        public string Title => delta < 0 ? "Вверх" : "Вниз";

        public void Do(TechProcess p)
        {
            var (_, list, index) = LocateOrThrow(p, nodeId);
            _from = index;
            _to = Math.Clamp(index + delta, 0, list.Count - 1);
            Shift(list, _from, _to);
            Numbering.Apply(p);
        }

        public void Undo(TechProcess p)
        {
            var (_, list, _) = LocateOrThrow(p, nodeId);
            Shift(list, _to, _from);
            Numbering.Apply(p);
        }

        private static void Shift(List<ProcessNode> list, int from, int to)
        {
            if (from == to) return;
            var n = list[from];
            list.RemoveAt(from);
            list.Insert(to, n);
        }
    }

    private sealed class MoveToCommand(Guid nodeId, Guid? newParentId, int index) : IEditCommand
    {
        private Guid? _oldParentId;
        private int _oldIndex;
        private ProcessNode? _node;
        public string Title => "Переместить";

        public void Do(TechProcess p)
        {
            var (parentId, list, i) = LocateOrThrow(p, nodeId);
            var node = list[i];
            if (newParentId is { } np && (np == node.Id || IsDescendant(node, np)))
                throw new InvalidOperationException("Нельзя переместить узел внутрь самого себя.");
            var target = ResolveList(p, newParentId, [node]);
            (_oldParentId, _oldIndex, _node) = (parentId, i, node);
            list.RemoveAt(i);
            target.Insert(Math.Clamp(index, 0, target.Count), node);
            Numbering.Apply(p);
        }

        public void Undo(TechProcess p)
        {
            ResolveList(p, newParentId, [_node!]).Remove(_node!);
            var list = ResolveList(p, _oldParentId, [_node!]);
            list.Insert(Math.Min(_oldIndex, list.Count), _node!);
            Numbering.Apply(p);
        }

        private static bool IsDescendant(ProcessNode node, Guid id) =>
            node.GetChildren().Any(c => c.Id == id || IsDescendant(c, id));
    }

    private sealed class SetPropertyCommand : IEditCommand
    {
        private readonly object _target;
        private readonly PropertyInfo _prop;
        private readonly object? _old, _new;

        public SetPropertyCommand(object target, string property, object? oldValue, object? newValue)
        {
            _target = target;
            _prop = target.GetType().GetProperty(property, BindingFlags.Public | BindingFlags.Instance)
                    ?? throw new ArgumentException($"У {target.GetType().Name} нет свойства {property}.", nameof(property));
            (_old, _new) = (oldValue, newValue);
        }

        public string Title => "Изменить значение";
        public void Do(TechProcess p) => _prop.SetValue(_target, _new);
        public void Undo(TechProcess p) => _prop.SetValue(_target, _old);
    }

    private sealed class CompositeCommand(string title, IEditCommand[] parts) : IEditCommand
    {
        public string Title => title;

        public void Do(TechProcess p)
        {
            var done = 0;
            try
            {
                for (; done < parts.Length; done++) parts[done].Do(p);
            }
            catch
            {
                for (var i = done - 1; i >= 0; i--) parts[i].Undo(p);
                throw;
            }
        }

        public void Undo(TechProcess p)
        {
            for (var i = parts.Length - 1; i >= 0; i--) parts[i].Undo(p);
        }
    }
}
