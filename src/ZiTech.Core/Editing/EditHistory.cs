using ZiTech.Core.Model;

namespace ZiTech.Core.Editing;

/// <summary>
/// Команда правки ТП. Всё, что меняет модель из UI, оформляется командой и выполняется через
/// <see cref="EditHistory.Execute"/> — тогда работают Отменить/Повторить и флаг «изменён».
/// Готовые команды — в <see cref="ProcessOps"/>.
/// </summary>
public interface IEditCommand
{
    /// <summary>Название для подсказки «Отменить: …».</summary>
    string Title { get; }
    /// <summary>Выполнить (и повторить после отмены).</summary>
    void Do(TechProcess p);
    /// <summary>Вернуть модель в состояние до <see cref="Do"/>.</summary>
    void Undo(TechProcess p);
}

/// <summary>
/// История правок одного документа: стек отмены/повтора и флаг несохранённых изменений.
/// ViewModel-и редакторов перечитывают модель по событию <see cref="Changed"/>.
/// </summary>
public sealed class EditHistory
{
    private readonly List<IEditCommand> _undo = [];
    private readonly List<IEditCommand> _redo = [];
    /// <summary>Вершина стека отмены в момент сохранения; <see cref="DirtyMark"/> — «изменён, сохранения не было».</summary>
    private object? _savedTop;
    private static readonly object DirtyMark = new();

    public EditHistory(TechProcess process) => Process = process;

    public TechProcess Process { get; }

    /// <summary>После каждой Execute/Undo/Redo/MarkSaved/MarkDirty.</summary>
    public event EventHandler? Changed;

    public bool CanUndo => _undo.Count > 0;
    public bool CanRedo => _redo.Count > 0;
    public string? UndoTitle => _undo.Count > 0 ? _undo[^1].Title : null;
    public string? RedoTitle => _redo.Count > 0 ? _redo[^1].Title : null;

    /// <summary>Модель отличается от последнего сохранённого (или открытого) состояния.</summary>
    public bool IsDirty => !ReferenceEquals(_savedTop, Top);

    private object? Top => _undo.Count > 0 ? _undo[^1] : null;

    /// <summary>
    /// Выполнить команду и положить её в стек отмены; стек повтора очищается.
    /// Если команда бросила исключение, история не меняется.
    /// </summary>
    public void Execute(IEditCommand c)
    {
        c.Do(Process);
        _undo.Add(c);
        _redo.Clear();
        OnChanged();
    }

    public void Undo()
    {
        if (!CanUndo) return;
        var c = _undo[^1];
        c.Undo(Process);
        _undo.RemoveAt(_undo.Count - 1);
        _redo.Add(c);
        OnChanged();
    }

    public void Redo()
    {
        if (!CanRedo) return;
        var c = _redo[^1];
        c.Do(Process);
        _redo.RemoveAt(_redo.Count - 1);
        _undo.Add(c);
        OnChanged();
    }

    /// <summary>Текущее состояние сохранено в файл.</summary>
    public void MarkSaved()
    {
        _savedTop = Top;
        OnChanged();
    }

    /// <summary>Считать документ изменённым до сохранения (импорт, восстановление после сбоя).</summary>
    public void MarkDirty()
    {
        _savedTop = DirtyMark;
        OnChanged();
    }

    private void OnChanged() => Changed?.Invoke(this, EventArgs.Empty);
}
