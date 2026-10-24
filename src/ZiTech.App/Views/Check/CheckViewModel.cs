using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using ZiTech.App.ViewModels;
using ZiTech.Core.Validation;

namespace ZiTech.App.Views.Check;

/// <summary>Строка панели «Проверка ТП».</summary>
public sealed record IssueRow(Issue Issue)
{
    public IssueSeverity Severity => Issue.Severity;
    public string Message => Issue.Message;
}

/// <summary>
/// Панель «Проверка ТП» (история 27): список замечаний <see cref="ProcessValidator"/>,
/// пересчитывается при любой правке документа; <see cref="Navigate"/> ведёт к объекту.
/// </summary>
public sealed partial class CheckViewModel : ObservableObject, IDisposable
{
    public const string BaseTitle = "Проверка ТП";

    private readonly DocumentViewModel _doc;
    private readonly Action<string>? _setTitle;
    private bool _attached;

    public CheckViewModel(DocumentViewModel doc, Action<string>? setTitle = null)
    {
        _doc = doc;
        _setTitle = setTitle;
        Attach();
    }

    public ObservableCollection<IssueRow> Items { get; } = [];

    /// <summary>Текст над списком: «Замечаний нет» или «Замечаний: 3».</summary>
    [ObservableProperty] private string _summary = "";

    /// <summary>Подписаться на правки и пересчитать (панель могла быть выгружена и загружена снова).</summary>
    public void Attach()
    {
        if (!_attached)
        {
            _doc.Changed += OnChanged;
            _attached = true;
        }
        Refresh();
    }

    public void Detach()
    {
        if (!_attached) return;
        _doc.Changed -= OnChanged;
        _attached = false;
    }

    public void Dispose() => Detach();

    private void OnChanged(object? sender, EventArgs e) => Refresh();

    public void Refresh()
    {
        var issues = ProcessValidator.Validate(_doc.Process);
        Items.Clear();
        foreach (var i in issues) Items.Add(new IssueRow(i));
        Summary = issues.Count == 0 ? "Замечаний нет." : $"Замечаний: {issues.Count}";
        _setTitle?.Invoke(issues.Count == 0 ? BaseTitle : $"{BaseTitle} ({issues.Count})");
    }

    /// <summary>Перейти к объекту замечания (двойной щелчок): выбрать его в навигаторе.</summary>
    public bool Navigate(IssueRow? row)
    {
        if (row?.Issue.TargetId is not { } id) return false;
        object? target = id == _doc.Process.Id ? _doc.Process : _doc.Process.Find(id);
        if (target is null) return false;
        _doc.SelectedObject = target;
        return true;
    }
}
