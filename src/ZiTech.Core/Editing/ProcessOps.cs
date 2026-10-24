using System.Reflection;
using ZiTech.Core.Model;
using ZiTech.Core.Ops;

namespace ZiTech.Core.Editing;

/// <summary>Команда, вставляющая узлы: после выполнения <see cref="Inserted"/> — то, что легло в дерево (для выделения).</summary>
public interface IInsertCommand : IEditCommand
{
    /// <summary>Вставленные узлы (для <see cref="ProcessOps.Paste"/> — копии с новыми Id).</summary>
    IReadOnlyList<ProcessNode> Inserted { get; }
}

/// <summary>
/// Фабрики команд правки дерева ТП и свойств. Команда ищет узлы по Id в момент выполнения,
/// поэтому переживает цепочки отмены/повтора. Структурные команды после Do вызывают
/// <see cref="Numbering.Apply"/>, а Undo возвращает <b>прежние номера всех узлов</b> из снимка,
/// сделанного перед Do (а не пересчитывает их заново). Недопустимая вставка (переход в корень и т. п.) —
/// <see cref="InvalidOperationException"/>. <c>parentId == null</c> означает корень ТП.
/// </summary>
public static class ProcessOps
{
    /// <summary>Добавить операцию в конец ТП (или в позицию <paramref name="index"/> списка корня).</summary>
    public static IInsertCommand AddOperation(Operation? op = null, int? index = null) =>
        new InsertCommand("Добавить операцию", null, index, [op ?? new Operation()]);

    /// <summary>Добавить переход в операцию.</summary>
    public static IInsertCommand AddStep(Guid operationId, Step? step = null, int? index = null) =>
        new InsertCommand("Добавить переход", operationId, index, [step ?? new Step()]);

    /// <summary>Добавить комментарий в корень, операцию или переход.</summary>
    public static IInsertCommand AddComment(Guid? parentId, Comment? comment = null, int? index = null) =>
        new InsertCommand("Добавить комментарий", parentId, index, [comment ?? new Comment()]);

    /// <summary>Добавить технологическую инструкцию в корень.</summary>
    public static IInsertCommand AddInstruction(TechInstruction? ti = null, int? index = null) =>
        new InsertCommand("Добавить ТИ", null, index, [ti ?? new TechInstruction()]);

    /// <summary>«Вставить выше»: узел встаёт перед <paramref name="targetId"/> в том же списке.</summary>
    public static IInsertCommand InsertBefore(Guid targetId, ProcessNode node) => new InsertBeforeCommand(targetId, node);

    /// <summary>Удалить узел (вместе с детьми).</summary>
    public static IEditCommand Remove(Guid nodeId) => new RemoveCommand(nodeId);

    /// <summary>Сдвинуть узел в своём списке: −1 — вверх, +1 — вниз (за край — без изменений).</summary>
    public static IEditCommand Move(Guid nodeId, int delta) => new MoveCommand(nodeId, delta);

    /// <summary>
    /// Перенести узел к другому (или тому же) родителю в позицию <paramref name="index"/> — индекс считается по списку
    /// до переноса, то есть узел встаёт перед тем, кто там стоял (перетаскивание).
    /// </summary>
    public static IEditCommand MoveTo(Guid nodeId, Guid? newParentId, int index) => new MoveToCommand(nodeId, newParentId, index);

    /// <summary>
    /// Вставить узлы (из буфера, Ctrl+перетаскивание) в родителя начиная с позиции <paramref name="index"/>.
    /// Вставляются <b>глубокие копии</b>: новые Id получают сами узлы, их дети, карточки ресурсов, эскизы и
    /// объекты текста (<see cref="NodeCloner"/>). Переданные узлы не меняются и не попадают в дерево —
    /// один и тот же буфер можно вставлять сколько угодно раз. Копии — в <see cref="IInsertCommand.Inserted"/>.
    /// </summary>
    public static IInsertCommand Paste(Guid? parentId, int index, IReadOnlyList<ProcessNode> nodes) =>
        new InsertCommand("Вставить", parentId, index, NodeCloner.CloneAll(nodes).ToList());

    /// <summary>
    /// Изменить свойство объекта модели (по имени публичного свойства). Прежнее значение команда читает сама
    /// в момент Do и возвращает его в Undo.
    /// </summary>
    public static IEditCommand SetProperty(object target, string property, object? newValue) =>
        new SetPropertyCommand(target, property, newValue);

    /// <summary>
    /// То же, что <see cref="SetProperty(object, string, object?)"/>; <paramref name="oldValue"/> не используется —
    /// прежнее значение читается в момент Do (оставлено для совместимости вызовов).
    /// </summary>
    public static IEditCommand SetProperty(object target, string property, object? oldValue, object? newValue) =>
        new SetPropertyCommand(target, property, newValue);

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

    internal static List<ProcessNode> ResolveList(TechProcess p, Guid? parentId, IEnumerable<ProcessNode> nodes)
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

    private sealed class InsertCommand(string title, Guid? parentId, int? index, List<ProcessNode> nodes) : StructuralCommand, IInsertCommand
    {
        public override string Title => title;
        public IReadOnlyList<ProcessNode> Inserted => nodes;

        protected override void DoCore(TechProcess p)
        {
            var list = ResolveList(p, parentId, nodes);
            var at = Math.Clamp(index ?? list.Count, 0, list.Count);
            list.InsertRange(at, nodes);
        }

        protected override void UndoCore(TechProcess p)
        {
            var list = ResolveList(p, parentId, nodes);
            foreach (var n in nodes) list.Remove(n);
        }
    }

    private sealed class InsertBeforeCommand(Guid targetId, ProcessNode node) : StructuralCommand, IInsertCommand
    {
        private Guid? _parentId;
        public override string Title => "Вставить выше";
        public IReadOnlyList<ProcessNode> Inserted => [node];

        protected override void DoCore(TechProcess p)
        {
            var (parentId, list, index) = LocateOrThrow(p, targetId);
            ResolveList(p, parentId, [node]);
            _parentId = parentId;
            list.Insert(index, node);
        }

        protected override void UndoCore(TechProcess p) => ResolveList(p, _parentId, [node]).Remove(node);
    }

    private sealed class RemoveCommand(Guid nodeId) : StructuralCommand
    {
        private Guid? _parentId;
        private int _index;
        private ProcessNode? _node;
        public override string Title => "Удалить";

        protected override void DoCore(TechProcess p)
        {
            var (parentId, list, index) = LocateOrThrow(p, nodeId);
            (_parentId, _index, _node) = (parentId, index, list[index]);
            list.RemoveAt(index);
        }

        protected override void UndoCore(TechProcess p)
        {
            var list = ResolveList(p, _parentId, [_node!]);
            list.Insert(Math.Min(_index, list.Count), _node!);
        }
    }

    private sealed class MoveCommand(Guid nodeId, int delta) : StructuralCommand
    {
        private int _from, _to;
        public override string Title => delta < 0 ? "Вверх" : "Вниз";

        protected override void DoCore(TechProcess p)
        {
            var (_, list, index) = LocateOrThrow(p, nodeId);
            _from = index;
            _to = Math.Clamp(index + delta, 0, list.Count - 1);
            Shift(list, _from, _to);
        }

        protected override void UndoCore(TechProcess p)
        {
            var (_, list, _) = LocateOrThrow(p, nodeId);
            Shift(list, _to, _from);
        }

        private static void Shift(List<ProcessNode> list, int from, int to)
        {
            if (from == to) return;
            var n = list[from];
            list.RemoveAt(from);
            list.Insert(to, n);
        }
    }

    private sealed class MoveToCommand(Guid nodeId, Guid? newParentId, int index) : StructuralCommand
    {
        private Guid? _oldParentId;
        private int _oldIndex;
        private ProcessNode? _node;
        public override string Title => "Переместить";

        protected override void DoCore(TechProcess p)
        {
            var (parentId, list, i) = LocateOrThrow(p, nodeId);
            var node = list[i];
            if (newParentId is { } np && (np == node.Id || IsDescendant(node, np)))
                throw new InvalidOperationException("Нельзя переместить узел внутрь самого себя.");
            var target = ResolveList(p, newParentId, [node]);
            (_oldParentId, _oldIndex, _node) = (parentId, i, node);
            list.RemoveAt(i);
            // Перенос ниже в том же списке: после удаления индексы сдвинулись на один.
            var at = ReferenceEquals(target, list) && index > i ? index - 1 : index;
            target.Insert(Math.Clamp(at, 0, target.Count), node);
        }

        protected override void UndoCore(TechProcess p)
        {
            ResolveList(p, newParentId, [_node!]).Remove(_node!);
            var list = ResolveList(p, _oldParentId, [_node!]);
            list.Insert(Math.Min(_oldIndex, list.Count), _node!);
        }

        private static bool IsDescendant(ProcessNode node, Guid id) =>
            node.GetChildren().Any(c => c.Id == id || IsDescendant(c, id));
    }

    private sealed class SetPropertyCommand : IEditCommand
    {
        private readonly object _target;
        private readonly PropertyInfo _prop;
        private readonly object? _new;
        private object? _old;

        public SetPropertyCommand(object target, string property, object? newValue)
        {
            _target = target;
            _prop = target.GetType().GetProperty(property, BindingFlags.Public | BindingFlags.Instance)
                    ?? throw new ArgumentException($"У {target.GetType().Name} нет свойства {property}.", nameof(property));
            _new = newValue;
        }

        public string Title => "Изменить значение";

        public void Do(TechProcess p)
        {
            _old = _prop.GetValue(_target);
            _prop.SetValue(_target, _new);
        }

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

/// <summary>
/// Основа команд, меняющих структуру или нумерацию: перед Do снимает номера (и флаги ручного номера)
/// всех операций и переходов, после Do применяет <see cref="Numbering.Apply"/>, в Undo возвращает снимок.
/// </summary>
internal abstract class StructuralCommand : IEditCommand
{
    private NumberSnapshot? _before;

    public abstract string Title { get; }

    public void Do(TechProcess p)
    {
        var snapshot = NumberSnapshot.Take(p);
        DoCore(p);
        _before = snapshot;
        Numbering.Apply(p);
    }

    public void Undo(TechProcess p)
    {
        UndoCore(p);
        _before?.Restore();
    }

    protected abstract void DoCore(TechProcess p);
    protected abstract void UndoCore(TechProcess p);
}

/// <summary>Номера и флаги ручного номера всех операций и переходов на момент снимка.</summary>
internal sealed class NumberSnapshot
{
    private readonly List<(Operation Op, string Number, bool Manual)> _ops = [];
    private readonly List<(Step Step, string Number, bool Manual)> _steps = [];

    public static NumberSnapshot Take(TechProcess p)
    {
        var s = new NumberSnapshot();
        foreach (var op in p.Operations())
        {
            s._ops.Add((op, op.Number, op.ManualNumber));
            foreach (var st in op.Children.OfType<Step>())
                s._steps.Add((st, st.Number, st.ManualNumber));
        }
        return s;
    }

    public void Restore()
    {
        foreach (var (op, number, manual) in _ops) (op.Number, op.ManualNumber) = (number, manual);
        foreach (var (st, number, manual) in _steps) (st.Number, st.ManualNumber) = (number, manual);
    }
}
