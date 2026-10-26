using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using ZiTech.App.ViewModels;
using ZiTech.Catalogs;
using ZiTech.Core.Model;
using ZiTech.Core.Validation;

namespace ZiTech.App.Views.Check;

/// <summary>Строка панели «Проверка ТП».</summary>
public sealed record IssueRow(Issue Issue)
{
    public IssueSeverity Severity => Issue.Severity;
    public string Message => Issue.Message;
}

/// <summary>Строка группы «Советы»: «После «Закалка» обычно следует «Отпуск» — …».</summary>
public sealed record AdviceRow(ProcessAdvice Advice, string AfterName)
{
    public string Message =>
        $"После «{AfterName}» обычно следует «{Advice.Hint.Name}»" + (string.IsNullOrWhiteSpace(Advice.Hint.Why) ? "" : $" — {Advice.Hint.Why}");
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

    private readonly INextOperationAdvisor? _advisor;
    private readonly IStandardCatalog? _standard;

    public CheckViewModel(DocumentViewModel doc, Action<string>? setTitle = null,
        INextOperationAdvisor? advisor = null, IStandardCatalog? standard = null)
    {
        _doc = doc;
        _setTitle = setTitle;
        _advisor = advisor;
        _standard = standard;
        Attach();
    }

    public ObservableCollection<IssueRow> Items { get; } = [];

    /// <summary>Советы (не ошибки): в счётчик замечаний и заголовок вкладки не входят.</summary>
    public ObservableCollection<AdviceRow> Advice { get; } = [];

    /// <summary>Заголовок группы: «Советы (2)»; пустой — группа скрыта.</summary>
    [ObservableProperty] private string _adviceTitle = "";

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
        RefreshAdvice();
    }

    private void RefreshAdvice()
    {
        Advice.Clear();
        foreach (var a in _advisor?.Review(_doc.Process) ?? [])
            if (_doc.Process.Find(a.AfterOperationId) is Operation op) Advice.Add(new AdviceRow(a, op.Name));
        AdviceTitle = Advice.Count == 0 ? "" : $"Советы ({Advice.Count})";
    }

    /// <summary>«Добавить»: вставить предложенную операцию сразу после той, к которой относится совет.</summary>
    public bool AddAdvice(AdviceRow? row) =>
        row is not null && AdviceOps.Insert(_doc, row.Advice.AfterOperationId, row.Advice.Hint, _standard);

    /// <summary>«Не советовать»: скрыть совет в этом ТП (сохраняется в файле).</summary>
    public bool DismissAdvice(AdviceRow? row) => row is not null && AdviceOps.Dismiss(_doc, row.Advice);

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
