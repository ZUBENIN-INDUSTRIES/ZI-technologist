using ZiTech.App.Shell;
using ZiTech.App.ViewModels;
using ZiTech.App.Views.Dialogs;
using ZiTech.Core.Editing;
using ZiTech.Core.Model;
using ZiTech.Core.Text;

namespace ZiTech.App.Views.StepText;

/// <summary>
/// Правка текста узла (переход, комментарий, ТИ) без WPF: каждое изменение — новый <see cref="RichText"/>,
/// записанный командой <see cref="ProcessOps.SetProperty(object, string, object?)"/> (отменяемо).
/// </summary>
public sealed class NodeTextSession(DocumentViewModel document, ProcessNode node, IInlineObjectDialogs dialogs)
{
    public DocumentViewModel Document { get; } = document;
    public ProcessNode Node { get; } = node;
    public IInlineObjectDialogs Dialogs { get; } = dialogs;

    /// <summary>Узлы, у которых есть текст.</summary>
    public static bool HasText(object? target) => target is Step or Comment or TechInstruction;

    /// <summary>Текст узла в модели (не менять — только через <see cref="Commit"/>).</summary>
    public RichText Text => Node switch
    {
        Step s => s.Text,
        Comment c => c.Text,
        TechInstruction t => t.Text,
        _ => new RichText(),
    };

    public bool IsReadOnly => Document.IsReadOnly;

    /// <summary>Записать новый текст (тот же по содержанию — ничего не делает). false — правка не принята.</summary>
    public bool Commit(RichText text)
    {
        var normalized = RichTextOps.Normalize(text);
        if (RichTextOps.SameContent(normalized, Text)) return true;
        return Document.Execute(ProcessOps.SetProperty(Node, "Text", normalized));
    }

    public InlineObject? Find(Guid id) => Text.Objects.FirstOrDefault(o => o.Id == id);

    /// <summary>Новый объект через диалог и вставка в конец текста.</summary>
    public bool InsertAtEnd(InlineKind kind)
    {
        if (IsReadOnly) return Document.Execute(NoOp.Instance);
        if (kind == InlineKind.Symbol)
        {
            var added = "";
            Dialogs.PickSymbols(s => added += s);
            return added.Length > 0 && Commit(Append(Text, added));
        }
        return Dialogs.Create(kind, Text) is { } o && Commit(RichTextOps.Append(Text, o));
    }

    private static RichText Append(RichText t, string plain)
    {
        var copy = RichTextOps.Clone(t);
        copy.Segments.Add(new TextRun { Text = plain });
        return copy;
    }

    /// <summary>Правка объекта в его диалоге.</summary>
    public bool Edit(Guid id)
    {
        if (Find(id) is not { } obj) return false;
        if (IsReadOnly) return Document.Execute(NoOp.Instance);
        return Dialogs.Edit(RichTextOps.CloneObject(obj), Text) is { } edited && Commit(RichTextOps.Replace(Text, id, edited));
    }

    /// <summary>Удалить объект из текста (отменяемо).</summary>
    public bool Remove(Guid id) => Find(id) is not null && Commit(RichTextOps.Remove(Text, id));

    /// <summary>Изменить свойства объекта (имя параметра, «Парам.=», комментарий).</summary>
    public bool Update(Guid id, Action<InlineObject> change)
    {
        if (Find(id) is not { } obj) return false;
        var copy = RichTextOps.CloneObject(obj);
        change(copy);
        return Commit(RichTextOps.Replace(Text, id, copy));
    }

    /// <summary>Пустая команда — чтобы документ «только для чтения» показал своё сообщение.</summary>
    private sealed class NoOp : IEditCommand
    {
        public static readonly NoOp Instance = new();
        public string Title => "";
        public void Do(TechProcess p) { }
        public void Undo(TechProcess p) { }
    }
}

/// <summary>Редактор текста, в который вставляют кнопки «Вставка» и Alt-клавиши.</summary>
public interface ITextInsertTarget
{
    NodeTextSession Session { get; }
    void Insert(InlineKind kind);

    /// <summary>Вставить готовый объект в позицию курсора одной правкой (размер из КОМПАС). false — не вставлен.</summary>
    bool InsertObject(InlineObject obj);

    /// <summary>Записать набранное в модель (перед правкой текста со стороны).</summary>
    void Flush();
}

/// <summary>
/// Куда вставлять объект: в открытый редактор текста выбранного узла (в позицию курсора), а без редактора —
/// в конец текста выбранного перехода, комментария или ТИ.
/// </summary>
public sealed class TextInsertService(IShell shell, IInlineObjectDialogs dialogs)
{
    private WeakReference<ITextInsertTarget>? _active;

    public IInlineObjectDialogs Dialogs => dialogs;

    /// <summary>Редактор получил фокус.</summary>
    public void Activate(ITextInsertTarget target)
    {
        _active = new WeakReference<ITextInsertTarget>(target);
        ShellCommand.Refresh();
    }

    /// <summary>Редактор закрыт.</summary>
    public void Deactivate(ITextInsertTarget target)
    {
        if (Active == target) _active = null;
        ShellCommand.Refresh();
    }

    public ITextInsertTarget? Active => _active is not null && _active.TryGetTarget(out var t) ? t : null;

    private ITextInsertTarget? TargetFor(DocumentViewModel doc) =>
        Active is { } a && a.Session.Document == doc && ReferenceEquals(a.Session.Node, doc.SelectedObject) ? a : null;

    public bool CanInsert() =>
        shell.ActiveDocument is { IsReadOnly: false } doc && (TargetFor(doc) is not null || NodeTextSession.HasText(doc.SelectedObject));

    /// <summary>
    /// Вставить готовый объект в текст узла <paramref name="node"/>: в открытый редактор этого узла — в позицию курсора,
    /// иначе — в конец текста. Одна правка (один шаг отмены). false — не вставлен (документ только для чтения…).
    /// </summary>
    public bool InsertObject(DocumentViewModel doc, ProcessNode node, InlineObject obj)
    {
        if (Active is { } a && a.Session.Document == doc && ReferenceEquals(a.Session.Node, node)) return a.InsertObject(obj);
        var session = new NodeTextSession(doc, node, dialogs);
        return session.Commit(RichTextOps.Append(session.Text, obj));
    }

    /// <summary>Записать набранное в открытом редакторе (перед правкой текстов документа со стороны).</summary>
    public void FlushActive() => Active?.Flush();

    public void Insert(InlineKind kind)
    {
        if (shell.ActiveDocument is not { } doc) return;
        if (TargetFor(doc) is { } target) target.Insert(kind);
        else if (doc.SelectedObject is ProcessNode n && NodeTextSession.HasText(n)) new NodeTextSession(doc, n, dialogs).InsertAtEnd(kind);
    }
}
