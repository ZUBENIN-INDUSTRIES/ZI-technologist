using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using ZiTech.App.Shell;
using ZiTech.App.ViewModels;
using ZiTech.App.Views.Editors;
using ZiTech.Core.Model;
using ZiTech.Core.Text;
using ZiTech.Documents;

namespace ZiTech.App.Views.Documents;

/// <summary>Карта в списке комплекта.</summary>
public sealed class CardItemViewModel(CardDef card, int index)
{
    public Guid Id { get; } = card.Id;
    public string FormId { get; } = card.FormId;
    public string Title { get; } = FormCatalog.TryGet(card.FormId)?.Title ?? $"Неизвестная форма «{card.FormId}»";
    public int Index { get; } = index;
    public string Display => $"{Index + 1}. {Title}";
}

/// <summary>Вид вкладки «Комплект карт» (подвкладка «Карты»): список карт, параметры комплекта и выбранной карты.</summary>
public sealed class CardsViewModel : EditorViewModelBase
{
    private readonly IShell _shell;
    private CardDetailsViewModel? _details;
    private Guid? _selectedId;

    public CardsViewModel(DocumentViewModel doc, IShell shell) : base(doc)
    {
        _shell = shell;
        Sync();
        SelectedCard = Cards.FirstOrDefault();
    }

    private CardSet Model => Doc.Process.Cards;

    public ObservableCollection<CardItemViewModel> Cards { get; } = [];

    /// <summary>Диалог выбора шаблона (его ставит View); возвращает FormId или null.</summary>
    public Func<string?>? PickTemplate { get; set; }

    /// <summary>Сформировать комплект (ставит модуль, чтобы не связывать VM с окнами).</summary>
    public Action? Generate { get; set; }

    public bool MergeOperationCards
    {
        get => Model.MergeOperationCards;
        set { if (value != Model.MergeOperationCards) Doc.Execute(CardSetOps.SetMerge(value)); }
    }

    public bool ContinuousNumbering
    {
        get => Model.ContinuousNumbering;
        set { if (value != Model.ContinuousNumbering) Doc.Execute(CardSetOps.SetContinuousNumbering(value)); }
    }

    public string FirstPage
    {
        get => Model.FirstPage.ToString(CultureInfo.InvariantCulture);
        set
        {
            if (int.TryParse((value ?? "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) && n >= 1)
            {
                if (n != Model.FirstPage) Doc.Execute(CardSetOps.SetFirstPage(n));
            }
            else OnPropertyChanged();
        }
    }

    public CardItemViewModel? SelectedCard
    {
        get => Cards.FirstOrDefault(c => c.Id == _selectedId);
        set
        {
            if (_selectedId == value?.Id) return;
            _selectedId = value?.Id;
            _details = null;
            OnPropertyChanged();
            OnPropertyChanged(nameof(Details));
            OnPropertyChanged(nameof(HasSelection));
            OnPropertyChanged(nameof(RootSelected));
        }
    }

    public bool HasSelection => SelectedCard is not null;
    public bool RootSelected => SelectedCard is null;

    /// <summary>Обозначения и параметры выбранной карты.</summary>
    public CardDetailsViewModel? Details =>
        _details ??= Doc.Process.Cards.Cards.FirstOrDefault(c => c.Id == _selectedId) is { } c ? new CardDetailsViewModel(Doc, c.Id) : null;

    public IReadOnlyList<ICardForm> Templates => FormCatalog.All;

    public bool CanMoveUp => SelectedCard is { Index: > 0 } && IsEditable;
    public bool CanMoveDown => SelectedCard is { } s && s.Index < Cards.Count - 1 && IsEditable;

    /// <summary>Добавить карту по шаблону и выбрать её.</summary>
    public Guid? AddCard(string formId)
    {
        Guid? id = null;
        if (Doc.Execute(CardSetOps.AddCard(formId, g => id = g)) && id is { } g2)
        {
            Sync();
            SelectedCard = Cards.FirstOrDefault(c => c.Id == g2);
        }
        return id;
    }

    public void AddFromDialog()
    {
        if (PickTemplate?.Invoke() is { } formId) AddCard(formId);
    }

    public void MoveSelected(int delta)
    {
        if (SelectedCard is { } s) Doc.Execute(CardSetOps.MoveCard(s.Id, delta));
    }

    public void RemoveSelected()
    {
        if (SelectedCard is not { } s) return;
        if (!_shell.Dialogs.Confirm($"Удалить карту «{s.Title}» из комплекта?", "Комплект карт")) return;
        var next = Cards.ElementAtOrDefault(s.Index + 1) ?? Cards.ElementAtOrDefault(s.Index - 1);
        if (Doc.Execute(CardSetOps.RemoveCard(s.Id))) SelectedCard = next;
    }

    protected override void OnModelChanged()
    {
        Sync();
        if (_selectedId is { } id && Cards.All(c => c.Id != id))
        {
            _selectedId = null;
            _details = null;
        }
        base.OnModelChanged();
        _details?.Refresh();
    }

    /// <summary>Привести список карт к модели, не пересоздавая неизменённые элементы.</summary>
    private void Sync()
    {
        var fresh = Doc.Process.Cards.Cards.Select((c, i) => new CardItemViewModel(c, i)).ToList();
        if (fresh.Count == Cards.Count && fresh.Zip(Cards).All(x => x.First.Id == x.Second.Id && x.First.Title == x.Second.Title && x.First.Index == x.Second.Index))
            return;
        Cards.Clear();
        foreach (var f in fresh) Cards.Add(f);
    }
}

/// <summary>Строка таблицы «Документ | Обозначение».</summary>
public sealed class DesignationRowViewModel(DocumentViewModel doc, Guid cardId, Guid? operationId, string label) : ObservableObject
{
    public Guid? OperationId { get; } = operationId;
    public string Label { get; } = label;

    private CardDef? Card => doc.Process.Cards.Cards.FirstOrDefault(c => c.Id == cardId);

    public string Designation
    {
        get => Card is not { } c ? "" : OperationId is { } id ? (c.Designations.TryGetValue(id, out var v) ? v : "") : c.Designation;
        set
        {
            var text = (value ?? "").Trim();
            if (text != Designation) doc.Execute(CardSetOps.SetDesignation(cardId, OperationId, text));
            else OnPropertyChanged();
        }
    }

    public void Refresh() => OnPropertyChanged(string.Empty);
}

/// <summary>Обозначения документа по операциям и параметры выбранной карты (опись §8.1).</summary>
public sealed class CardDetailsViewModel : ObservableObject
{
    public static readonly IReadOnlyList<string> DimensionPrintNames = ["Только маркер", "Только значения", "Маркер и значение", "Как в ТП"];
    public static readonly IReadOnlyList<string> DocColumnNames = ["ИОТ", "ИОТ и трудовое нормирование"];
    public static readonly IReadOnlyList<string> ToolingPrintNames =
        ["Многострочный", "В одну строку", "Группировка по типу", "Группировка по типу в одну строку"];

    /// <summary>Коды вида документа (титульный лист).</summary>
    public static readonly IReadOnlyList<string> DocumentKinds =
    [
        "Комплект технологической документации", "Комплект документов", "Комплект документов ТП (операции)",
        "Комплект временных документов ТП", "Комплект проектной технологической документации",
        "Комплект директивной технологической документации", "Комплект документов ТП информационного назначения",
        "Стандартный комплект документов ТП", "Ведомость технологических документов", "Ведомость оснастки",
        "Ведомость материалов", "Ведомость оборудования",
    ];

    private readonly DocumentViewModel _doc;
    private readonly Guid _cardId;
    private readonly string _formId;
    private List<DesignationRowViewModel> _rows = [];

    public CardDetailsViewModel(DocumentViewModel doc, Guid cardId)
    {
        _doc = doc;
        _cardId = cardId;
        _formId = Card?.FormId ?? "";
        SyncRows();
    }

    private CardDef? Card => _doc.Process.Cards.Cards.FirstOrDefault(c => c.Id == _cardId);
    private CardSettings S => CardSettings.From(Card?.Options);
    public bool IsEditable => !_doc.IsReadOnly;

    public string Title => FormCatalog.TryGet(_formId)?.Title ?? _formId;
    public bool PerOperation => FormCatalog.TryGet(_formId)?.PerOperation ?? false;

    public bool IsTitle => _formId == FormIds.TitlePage;
    public bool IsRoute => _formId == FormIds.RouteCard;
    public bool IsOperation => _formId == FormIds.OperationCard;
    public bool IsSketch => _formId == FormIds.SketchCard;
    public bool IsInspection => _formId == FormIds.InspectionCard;
    public bool ShowTooling => IsRoute || IsOperation || IsInspection;
    public bool ShowDimension => IsRoute || IsOperation || IsInspection;
    public bool ShowEmptyAfterStep => IsRoute || IsOperation;
    public bool ShowMatch => IsOperation || IsSketch || IsInspection;

    public IReadOnlyList<DesignationRowViewModel> Rows => _rows;

    private void Edit(Action<CardSettings> change) => _doc.Execute(CardSetOps.EditOptions(_cardId, change));

    // ── Поля параметров ──

    public string EmptyRowsAfterOperation
    {
        get => S.EmptyRowsAfterOperation.ToString(CultureInfo.InvariantCulture);
        set => SetInt(value, S.EmptyRowsAfterOperation, n => Edit(s => s.EmptyRowsAfterOperation = n));
    }

    public string EmptyRowsAfterStep
    {
        get => S.EmptyRowsAfterStep.ToString(CultureInfo.InvariantCulture);
        set => SetInt(value, S.EmptyRowsAfterStep, n => Edit(s => s.EmptyRowsAfterStep = n));
    }

    private void SetInt(string? text, int current, Action<int> apply)
    {
        if (int.TryParse((text ?? "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) && n is >= 0 and <= 50)
        {
            if (n != current) apply(n);
        }
        else OnPropertyChanged(string.Empty);
    }

    public bool PrintComments { get => S.PrintComments; set { if (value != PrintComments) Edit(s => s.PrintComments = value); } }
    public bool PrintModes { get => S.PrintModes; set { if (value != PrintModes) Edit(s => s.PrintModes = value); } }
    public bool OperationOnNewSheet { get => S.OperationOnNewSheet; set { if (value != OperationOnNewSheet) Edit(s => s.OperationOnNewSheet = value); } }
    public bool MatchSheets { get => S.MatchSheetsWithNeighbors; set { if (value != MatchSheets) Edit(s => s.MatchSheetsWithNeighbors = value); } }
    public bool ToolingDesignation { get => S.ToolingDesignation; set { if (value != ToolingDesignation) Edit(s => s.ToolingDesignation = value); } }

    public int DimensionPrintIndex
    {
        get => S.DimensionPrint is { } d ? (int)d : (int)DimensionPrint.AsInProcess;
        set { if (value is >= 0 and <= 3 && value != DimensionPrintIndex) Edit(s => s.DimensionPrint = (DimensionPrint)value); }
    }

    public int DocColumnIndex { get => (int)S.DocColumn; set { if (value is >= 0 and <= 1 && value != DocColumnIndex) Edit(s => s.DocColumn = (DocColumnContent)value); } }
    public int ToolingPrintIndex { get => (int)S.ToolingPrint; set { if (value is >= 0 and <= 3 && value != ToolingPrintIndex) Edit(s => s.ToolingPrint = (ToolingPrint)value); } }

    public string TitleDocumentKind { get => S.TitleDocumentKind; set { var v = (value ?? "").Trim(); if (v != TitleDocumentKind) Edit(s => s.TitleDocumentKind = v); } }
    public string TitleName { get => S.TitleName; set { var v = (value ?? "").Trim(); if (v != TitleName) Edit(s => s.TitleName = v); } }
    public string TitleExecution { get => S.TitleExecution; set { var v = (value ?? "").Trim(); if (v != TitleExecution) Edit(s => s.TitleExecution = v); } }
    public string TitleImplementationAct { get => S.TitleImplementationAct; set { var v = (value ?? "").Trim(); if (v != TitleImplementationAct) Edit(s => s.TitleImplementationAct = v); } }
    public string TitleConformityMark { get => S.TitleConformityMark; set { var v = (value ?? "").Trim(); if (v != TitleConformityMark) Edit(s => s.TitleConformityMark = v); } }

    /// <summary>Модель изменилась: перечитать поля и строки обозначений (без пересоздания строк — фокус не теряется).</summary>
    public void Refresh()
    {
        SyncRows();
        OnPropertyChanged(string.Empty);
        foreach (var r in _rows) r.Refresh();
    }

    private void SyncRows()
    {
        var fresh = new List<(Guid? Id, string Label)>();
        if (PerOperation)
            fresh.AddRange(_doc.Process.Operations().Select(o => ((Guid?)o.Id, $"{o.Number} {o.Name}".Trim())));
        else
            fresh.Add((null, string.IsNullOrWhiteSpace(_doc.Process.Info.DocumentDesignation) ? "ТП" : _doc.Process.Info.DocumentDesignation));
        if (fresh.Count == _rows.Count && fresh.Zip(_rows).All(x => x.First.Id == x.Second.OperationId && x.First.Label == x.Second.Label))
            return;
        _rows = fresh.Select(f => new DesignationRowViewModel(_doc, _cardId, f.Id, f.Label)).ToList();
    }
}
