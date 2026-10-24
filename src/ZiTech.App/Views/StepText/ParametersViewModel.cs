using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ZiTech.Core.Text;

namespace ZiTech.App.Views.StepText;

/// <summary>
/// Вкладка «Параметры»: таблица объектов текста (Парам.=, имя, значение, комментарий). Правка ячеек, «…» и удаление —
/// отменяемые команды через <see cref="NodeTextSession"/>. Выбор строки подсвечивает объект в тексте (если редактор рядом).
/// </summary>
public sealed partial class ParametersViewModel : ObservableObject, IDisposable
{
    private readonly NodeTextSession _session;
    private readonly Action<Guid>? _highlight;

    public ParametersViewModel(NodeTextSession session, Action<Guid>? highlight = null)
    {
        _session = session;
        _highlight = highlight;
        session.Document.Changed += OnChanged;
        Refresh();
    }

    public ObservableCollection<ParamRow> Rows { get; } = [];

    [ObservableProperty] private ParamRow? _selected;

    public bool IsEmpty => Rows.Count == 0;
    public bool IsReadOnly => _session.IsReadOnly;

    /// <summary>Частые имена параметров.</summary>
    public static IReadOnlyList<string> NameSuggestions { get; } = ["D", "d", "L", "l", "B", "b", "H", "h", "R", "r", "t", "A", "α", "Ra", "Rz", "M", "P", "S", "K"];

    partial void OnSelectedChanged(ParamRow? value)
    {
        if (value is not null) _highlight?.Invoke(value.Id);
    }

    private void OnChanged(object? sender, EventArgs e) => Refresh();

    private void Refresh()
    {
        var keep = Selected?.Id;
        Rows.Clear();
        foreach (var o in _session.Text.Objects.Where(o => o is not SymbolObj))
            Rows.Add(new ParamRow(this, o));
        Selected = Rows.FirstOrDefault(r => r.Id == keep);
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(IsReadOnly));
    }

    internal void Update(Guid id, Action<InlineObject> change)
    {
        if (!_session.Update(id, change)) Refresh();
    }

    [RelayCommand]
    private void Edit(ParamRow? row)
    {
        if ((row ?? Selected) is { } r) _session.Edit(r.Id);
    }

    [RelayCommand]
    private void Remove(ParamRow? row)
    {
        if ((row ?? Selected) is { } r) _session.Remove(r.Id);
    }

    public void Dispose() => _session.Document.Changed -= OnChanged;
}

/// <summary>Строка «Параметров» — один объект текста.</summary>
public sealed class ParamRow(ParametersViewModel owner, InlineObject obj) : ObservableObject
{
    public Guid Id { get; } = obj.Id;
    public string Kind { get; } = RichTextOps.KindTitle(obj);
    /// <summary>Значение, как в ТП (без имени параметра).</summary>
    public string Value { get; } = Render(obj);

    private static string Render(InlineObject o)
    {
        var copy = RichTextOps.CloneObject(o);
        copy.ShowParamName = false;
        return copy.Render(new TextRenderOptions());
    }

    /// <summary>«Парам.=» — печатать «Имя=значение».</summary>
    public bool ShowParamName
    {
        get => obj.ShowParamName;
        set { if (value != obj.ShowParamName) owner.Update(Id, o => o.ShowParamName = value); }
    }

    public string Name
    {
        get => obj.ParamName ?? "";
        set
        {
            var v = (value ?? "").Trim();
            if (v != (obj.ParamName ?? "")) owner.Update(Id, o => o.ParamName = v.Length == 0 ? null : v);
        }
    }

    public string Comment
    {
        get => obj.Comment ?? "";
        set
        {
            var v = (value ?? "").Trim();
            if (v != (obj.Comment ?? "")) owner.Update(Id, o => o.Comment = v.Length == 0 ? null : v);
        }
    }
}
