using ZiTech.Core.Model;

namespace ZiTech.Core.Editing;

/// <summary>
/// «Заменить всё» (история 28): все замены строковых полей — одна команда в истории отмены.
/// Структуру и номера не меняет, поэтому не <see cref="StructuralCommand"/>.
/// Создаётся <see cref="Search.ProcessSearch.ReplaceAll"/>.
/// </summary>
public sealed class ReplaceAllCommand : IEditCommand
{
    private readonly IReadOnlyList<(Action<string> Set, string Old, string New)> _changes;

    internal ReplaceAllCommand(IReadOnlyList<(Action<string> Set, string Old, string New)> changes) => _changes = changes;

    /// <summary>Сколько полей изменено.</summary>
    public int Count => _changes.Count;

    public string Title => "Заменить всё";

    public void Do(TechProcess p)
    {
        foreach (var c in _changes) c.Set(c.New);
    }

    public void Undo(TechProcess p)
    {
        foreach (var c in _changes) c.Set(c.Old);
    }
}
