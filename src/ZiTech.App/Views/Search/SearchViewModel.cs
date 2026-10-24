using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using ZiTech.App.ViewModels;
using ZiTech.Core.Search;

namespace ZiTech.App.Views.Search;

/// <summary>
/// Найти / Заменить (история 28) для одного документа. «Заменить всё» — одна команда в истории отмены.
/// </summary>
public sealed partial class SearchViewModel : ObservableObject
{
    [ObservableProperty] private DocumentViewModel? _document;
    [ObservableProperty] private string _findText = "";
    [ObservableProperty] private string _replaceText = "";
    [ObservableProperty] private bool _matchCase;
    [ObservableProperty] private bool _inText = true;
    [ObservableProperty] private bool _inResources = true;
    [ObservableProperty] private bool _inOperations = true;
    [ObservableProperty] private string _status = "";

    public ObservableCollection<Match> Results { get; } = [];

    public SearchScope Scope =>
        (InText ? SearchScope.StepText : 0) | (InResources ? SearchScope.Resources : 0) | (InOperations ? SearchScope.OperationFields : 0);

    /// <summary>Заменять можно, если документ открыт для правки.</summary>
    public bool CanReplace => Document is { IsReadOnly: false };

    partial void OnDocumentChanged(DocumentViewModel? value)
    {
        Results.Clear();
        Status = "";
        OnPropertyChanged(nameof(CanReplace));
    }

    public void Find()
    {
        Results.Clear();
        if (Document is null) { Status = "Нет открытого ТП."; return; }
        if (FindText.Length == 0) { Status = "Введите, что искать."; return; }
        foreach (var m in ProcessSearch.Find(Document.Process, FindText, Scope, MatchCase)) Results.Add(m);
        Status = Results.Count == 0 ? "Ничего не найдено." : $"Найдено мест: {Results.Count}";
    }

    /// <summary>Заменить во всём ТП; возвращает число изменённых полей.</summary>
    public int ReplaceAll()
    {
        if (Document is null) { Status = "Нет открытого ТП."; return 0; }
        if (Document.IsReadOnly) { Status = "Документ открыт только для чтения."; return 0; }
        if (FindText.Length == 0) { Status = "Введите, что заменять."; return 0; }
        var cmd = ProcessSearch.ReplaceAll(Document.Process, FindText, ReplaceText, Scope, MatchCase);
        if (cmd is null)
        {
            Results.Clear();
            Status = "Ничего не найдено.";
            return 0;
        }
        Document.Execute(cmd);
        Find();
        Status = $"Заменено в полях: {cmd.Count}. Отменить — Ctrl+Z.";
        return cmd.Count;
    }

    /// <summary>Перейти к найденному (двойной щелчок).</summary>
    public bool Navigate(Match? m)
    {
        if (m is null || Document is null) return false;
        object? target = m.TargetId == Document.Process.Id ? Document.Process : Document.Process.Find(m.TargetId);
        if (target is null) return false;
        Document.SelectedObject = target;
        return true;
    }
}
