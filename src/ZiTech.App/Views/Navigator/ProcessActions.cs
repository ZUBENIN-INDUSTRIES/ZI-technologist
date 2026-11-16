using ZiTech.App.Shell;
using ZiTech.App.Views.Check;
using ZiTech.Catalogs;
using ZiTech.App.ViewModels;
using ZiTech.Core.Editing;
using ZiTech.Core.Model;
using ZiTech.Core.Ops;
using ZiTech.Storage;

namespace ZiTech.App.Views.Navigator;

/// <summary>
/// Действия над деревом ТП для выбранного узла документа: добавить, вставить выше, вверх/вниз, удалить,
/// копировать/вырезать/вставить, перетаскивание, перенумеровать. Общие для навигатора (кнопки, меню, клавиши)
/// и ленты «Техпроцесс». Все правки — через <see cref="DocumentViewModel.Execute"/> (отменяемы); новый или
/// вставленный узел становится выбранным. Объект лёгкий — создаётся на каждое действие.
/// </summary>
public sealed class ProcessActions(DocumentViewModel doc, IDialogService dialogs, NodeClipboard clipboard,
    INextOperationAdvisor? advisor = null, IStandardCatalog? standard = null)
{
    public DocumentViewModel Document => doc;

    /// <summary>Выбранный узел; null — выбран корень (или группа вида «По …»).</summary>
    public ProcessNode? Selected => doc.SelectedObject as ProcessNode is { } n && doc.Process.Find(n.Id) is not null ? n : null;

    private bool Editable => !doc.IsReadOnly;

    // ── Добавление ──

    public bool CanAdd(NodeKind kind) => Editable && NodePlacement.ForAdd(doc.Process, Selected?.Id, kind) is not null;

    /// <summary>«Добавить ▾»: узел вида <paramref name="kind"/> по правилам <see cref="NodePlacement.ForAdd"/>.</summary>
    public void Add(NodeKind kind)
    {
        if (!Editable || NodePlacement.ForAdd(doc.Process, Selected?.Id, kind) is not { } at) return;
        var node = NodePlacement.Create(kind);
        IInsertCommand cmd = kind switch
        {
            NodeKind.Operation => ProcessOps.AddOperation((Operation)node, at.Index),
            NodeKind.Step => ProcessOps.AddStep(at.ParentId!.Value, (Step)node, at.Index),
            NodeKind.Comment => ProcessOps.AddComment(at.ParentId, (Comment)node, at.Index),
            _ => ProcessOps.AddInstruction((TechInstruction)node, at.Index),
        };
        ExecuteAndSelect(cmd);
    }

    /// <summary>
    /// Что обычно идёт после текущей операции (выбранной или той, в которую входит выбранный переход) —
    /// для начала меню «Добавить операцию». Без советника или правил — пусто.
    /// </summary>
    public IReadOnlyList<NextOperationHint> SuggestedAfter()
    {
        if (advisor is null || !Editable) return [];
        var op = Selected switch
        {
            Operation o => o,
            { } n when doc.Process.Locate(n.Id) is { Parent: Operation parent } => parent,
            { } n when doc.Process.Locate(n.Id) is { Parent: Step } && ObjectPath.OwnerOf(doc.Process, n) is Operation owner => owner,
            _ => null,
        };
        return op is null ? [] : advisor.After(op);
    }

    /// <summary>Вставить операцию по совету (название, код, типовая профессия) следом за текущей одной командой.</summary>
    public void AddSuggested(NextOperationHint hint)
    {
        if (!CanAdd(NodeKind.Operation) || NodePlacement.ForAdd(doc.Process, Selected?.Id, NodeKind.Operation) is not { } at) return;
        ExecuteAndSelect(ProcessOps.AddOperation(AdviceOps.NewOperation(hint, standard), at.Index));
    }

    /// <summary>Ins: на переходе или комментарии внутри операции — переход, иначе операция.</summary>
    public void AddByContext() => Add(ContextKind());

    public bool CanAddByContext => CanAdd(ContextKind());

    private NodeKind ContextKind() =>
        Selected is Step || (Selected is Comment c && doc.Process.Locate(c.Id) is { Parent: Operation or Step }) ? NodeKind.Step : NodeKind.Operation;

    /// <summary>«Вставить операцию/переход выше» — только для операции и перехода.</summary>
    public bool CanInsertAbove => Editable && Selected is Operation or Step;

    public void InsertAbove()
    {
        if (!CanInsertAbove) return;
        ProcessNode node = Selected is Operation ? new Operation() : new Step();
        ExecuteAndSelect(ProcessOps.InsertBefore(Selected!.Id, node));
    }

    // ── Порядок и удаление ──

    public bool CanMove(int delta)
    {
        if (!Editable || Selected is not { } n || doc.Process.Locate(n.Id) is not { } loc) return false;
        var to = loc.Index + delta;
        return to >= 0 && to < loc.List.Count;
    }

    /// <summary>Вверх (−1) / вниз (+1) в своём списке.</summary>
    public void Move(int delta)
    {
        if (CanMove(delta)) doc.Execute(ProcessOps.Move(Selected!.Id, delta));
    }

    public bool CanDelete => Editable && Selected is not null;

    /// <summary>Удалить с подтверждением «Удалить объект технологии?»; затем выбирается предыдущий узел.</summary>
    public void Delete()
    {
        if (!CanDelete) return;
        if (!dialogs.Confirm("Удалить объект технологии?", "Подтверждение")) return;
        RemoveSelected("Удалить");
    }

    private void RemoveSelected(string? title)
    {
        var node = Selected!;
        var loc = doc.Process.Locate(node.Id)!.Value;
        object next = loc.Index > 0 ? loc.List[loc.Index - 1] : loc.Parent;
        IEditCommand cmd = ProcessOps.Remove(node.Id);
        if (title is not null && title != "Удалить") cmd = ProcessOps.Composite(title, cmd);
        if (doc.Execute(cmd)) doc.SelectedObject = next;
    }

    // ── Ресурсы и материалы (узлы дерева под операцией, переходом, «Исходными данными») ──

    /// <summary>Выбранный ресурс (<see cref="Equipment"/>, <see cref="Worker"/>, <see cref="Tooling"/>) или материал; null — выбран не он.</summary>
    public object? SelectedResource => doc.SelectedObject is Equipment or Worker or Tooling or MaterialRow ? doc.SelectedObject : null;

    /// <summary>Список, в котором лежит выбранный ресурс, и его владелец (операция, переход или ТП для материала).</summary>
    private (System.Collections.IList List, object Owner)? ResourceSlot()
    {
        var r = SelectedResource;
        if (r is MaterialRow m) return doc.Process.Source.Materials.Contains(m) ? (doc.Process.Source.Materials, doc.Process) : null;
        if (r is null || ObjectPath.OwnerOf(doc.Process, r) is not { } owner) return null;
        System.Collections.IList list = (r, owner) switch
        {
            (Equipment, Operation op) => op.Equipment,
            (Worker, Operation op) => op.Workers,
            (Tooling, Operation op) => op.Tooling,
            (Tooling, Step st) => st.Tooling,
            _ => throw new InvalidOperationException(),
        };
        return (list, owner);
    }

    public bool CanDeleteResource => Editable && ResourceSlot() is not null;

    /// <summary>Удалить выбранный ресурс (материал) с подтверждением; выбирается его владелец.</summary>
    public void DeleteResource()
    {
        if (!CanDeleteResource || ResourceSlot() is not { } slot) return;
        if (!dialogs.Confirm("Удалить объект технологии?", "Подтверждение")) return;
        var cmd = SelectedResource switch
        {
            Equipment e => ResourceOps.Remove((List<Equipment>)slot.List, e),
            Worker w => ResourceOps.Remove((List<Worker>)slot.List, w),
            Tooling t => ResourceOps.Remove((List<Tooling>)slot.List, t),
            MaterialRow m => ResourceOps.Remove((List<MaterialRow>)slot.List, m),
            _ => null,
        };
        if (cmd is not null && doc.Execute(cmd)) doc.SelectedObject = slot.Owner;
    }

    public bool CanMoveResource(int delta) =>
        Editable && ResourceSlot() is { } slot && slot.List.IndexOf(SelectedResource) is var i and >= 0 && i + delta >= 0 && i + delta < slot.List.Count;

    /// <summary>Переместить ресурс выше/ниже в своём списке.</summary>
    public void MoveResource(int delta)
    {
        if (!CanMoveResource(delta) || ResourceSlot() is not { } slot) return;
        var cmd = SelectedResource switch
        {
            Equipment e => ResourceOps.Move((List<Equipment>)slot.List, e, delta),
            Worker w => ResourceOps.Move((List<Worker>)slot.List, w, delta),
            Tooling t => ResourceOps.Move((List<Tooling>)slot.List, t, delta),
            MaterialRow m => ResourceOps.Move((List<MaterialRow>)slot.List, m, delta),
            _ => null,
        };
        if (cmd is not null) doc.Execute(cmd);
    }

    /// <summary>Выбрать владельца ресурса (операцию или переход; у материала — ТП).</summary>
    public void SelectOwner()
    {
        if (ResourceSlot() is { } slot) doc.SelectedObject = slot.Owner;
    }

    // ── Буфер обмена ──

    public bool CanCopy => Selected is not null;

    /// <summary>Ctrl+C: копия выбранного узла (с детьми) в буфер программы.</summary>
    public void Copy()
    {
        if (Selected is { } n) clipboard.Copy(doc, [n]);
    }

    public bool CanCut => CanDelete;

    /// <summary>Ctrl+X: копировать и удалить (без вопроса — узел остаётся в буфере).</summary>
    public void Cut()
    {
        if (!CanCut) return;
        Copy();
        RemoveSelected("Вырезать");
    }

    public bool CanPaste => Editable && clipboard.HasContent;

    /// <summary>
    /// Ctrl+V: вставить копию буфера (новые Id) в выбранный узел или следом за ним (<see cref="NodePlacement.ForPaste"/>);
    /// эскизы получают свои копии картинок в этом документе.
    /// </summary>
    public void Paste()
    {
        if (!Editable) return;
        var nodes = clipboard.Read(out var assets);
        if (nodes.Count == 0) return;
        if (NodePlacement.ForPaste(doc.Process, Selected?.Id, nodes) is not { } at)
        {
            dialogs.Info($"Сюда нельзя вставить «{ProcessOps.NodeName(nodes[0])}».");
            return;
        }
        PasteAt(nodes, assets, at, "Вставить");
    }

    // ── Перетаскивание ──

    /// <summary>Можно ли бросить узел <paramref name="nodeId"/> на <paramref name="targetId"/> (null — корень).</summary>
    public bool CanDrop(Guid nodeId, Guid? targetId) =>
        Editable && doc.Process.Find(nodeId) is { } n && NodePlacement.ForDrop(doc.Process, targetId, [n]) is not null;

    /// <summary>Бросить узел на цель: перенос, с Ctrl (<paramref name="copy"/>) — копия. false — сюда нельзя.</summary>
    public bool Drop(Guid nodeId, Guid? targetId, bool copy)
    {
        if (!Editable || doc.Process.Find(nodeId) is not { } node) return false;
        if (NodePlacement.ForDrop(doc.Process, targetId, [node]) is not { } at) return false;
        if (copy)
        {
            var assets = node is Operation op
                ? op.Sketches.SelectMany(s => new[] { s.FileName, s.VectorFileName }).Where(n => n.Length > 0 && doc.Assets.Contains(n)).Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(n => n, n => doc.Assets.Get(n), StringComparer.OrdinalIgnoreCase)
                : new Dictionary<string, byte[]>();
            return PasteAt([NodeCloner.Clone(node)], assets, at, "Копировать");
        }
        if (!doc.Execute(ProcessOps.MoveTo(nodeId, at.ParentId, at.Index))) return false;
        doc.SelectedObject = node;
        return true;
    }

    // ── Нумерация ──

    public bool CanRenumber => Editable;

    /// <summary>«Перенумеровать»: снять ручные номера и пронумеровать по настройкам.</summary>
    public void Renumber()
    {
        if (CanRenumber) doc.Execute(NumberingOps.Renumber());
    }

    // ── Общее ──

    private bool PasteAt(IReadOnlyList<ProcessNode> nodes, IReadOnlyDictionary<string, byte[]> assets, Placement at, string title)
    {
        // Каждый эскиз получает собственную картинку в этом документе — копии не делят файлы.
        var added = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        foreach (var sketch in nodes.OfType<Operation>().SelectMany(o => o.Sketches))
        {
            if (!assets.TryGetValue(sketch.FileName, out var bytes)) continue;
            var ext = System.IO.Path.GetExtension(sketch.FileName);
            var folder = sketch.FileName.Contains('/') ? sketch.FileName[..sketch.FileName.IndexOf('/')] : ZitAssets.SketchesFolder;
            var name = $"{folder}/{Guid.NewGuid():N}{ext}";
            added[name] = bytes;
            sketch.FileName = name;
            // Векторный снимок листа едет вместе с картинкой; нет его в источнике — эскиз остаётся картинкой.
            if (sketch.VectorFileName.Length > 0 && assets.TryGetValue(sketch.VectorFileName, out var vector))
            {
                sketch.VectorFileName = System.IO.Path.ChangeExtension(name, SketchOps.VectorExt);
                added[sketch.VectorFileName] = vector;
            }
            else sketch.VectorFileName = "";
        }
        // Картинки не нашлось (другая копия программы) — и снимка нет
        foreach (var sketch in nodes.OfType<Operation>().SelectMany(o => o.Sketches))
            if (sketch.VectorFileName.Length > 0 && !added.ContainsKey(sketch.VectorFileName)) sketch.VectorFileName = "";
        var paste = ProcessOps.Paste(at.ParentId, at.Index, nodes);
        IEditCommand cmd = added.Count == 0 ? paste : ProcessOps.Composite(title, new AssetsCommand(doc.Assets, added), paste);
        if (!doc.Execute(cmd)) return false;
        doc.SelectedObject = paste.Inserted[0];
        return true;
    }

    private void ExecuteAndSelect(IInsertCommand cmd)
    {
        if (doc.Execute(cmd)) doc.SelectedObject = cmd.Inserted[0];
    }

    /// <summary>Добавить картинки в ресурсы документа (отмена — убрать). Модель ТП не трогает.</summary>
    private sealed class AssetsCommand(ZitAssets assets, IReadOnlyDictionary<string, byte[]> items) : IEditCommand
    {
        public string Title => "Добавить эскизы";

        public void Do(TechProcess p)
        {
            foreach (var (name, data) in items) assets.Set(name, data);
        }

        public void Undo(TechProcess p)
        {
            foreach (var name in items.Keys) assets.Remove(name);
        }
    }
}
