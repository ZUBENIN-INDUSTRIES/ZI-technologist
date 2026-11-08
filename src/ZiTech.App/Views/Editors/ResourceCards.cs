using System.Collections.ObjectModel;
using System.Reflection;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using ZiTech.App.Shell;
using ZiTech.App.ViewModels;
using ZiTech.App.Views.Calc;
using ZiTech.App.Views.Catalogs;
using ZiTech.Catalogs;
using ZiTech.Core.Editing;
using ZiTech.Core.Model;
using ZiTech.Core.Ops;

namespace ZiTech.App.Views.Editors;

/// <summary>
/// Выбор из справочника для карточек оборудования, профессии и оснащения (F2, кнопка «Из справочника»).
/// Реализует модуль справочников (таск 05) и регистрирует в DI: <c>services.AddSingleton&lt;IResourceCatalogPicker, …&gt;()</c>.
/// Пока реализации нет, кнопка скрыта, а F2 ничего не делает.
/// </summary>
public interface IResourceCatalogPicker
{
    /// <summary>
    /// Выбрать запись справочника для карточки <paramref name="card"/> (<see cref="Equipment"/>, <see cref="Worker"/>
    /// или <see cref="Tooling"/> — текущее содержимое: текст для поиска, вид оснащения). Вернуть объект того же типа
    /// с заполненными полями или null (отмена). Id результата не используется — карточка сохраняет свой; все остальные
    /// публичные свойства переносятся в карточку одной отменяемой правкой.
    /// </summary>
    object? Pick(object card, IShell shell);
}

/// <summary>
/// Строка ресурса в списке: вид и краткое название. Все поля ресурса правятся на вкладке «Атрибуты»
/// (выбор ресурса в дереве или операции), здесь — состав и порядок.
/// </summary>
public abstract class CardViewModel(ResourceListViewModel owner, object model) : ObservableObject
{
    /// <summary>Объект модели (<see cref="Equipment"/>, <see cref="Worker"/>, <see cref="Tooling"/>).</summary>
    public object Model { get; } = model;

    protected DocumentViewModel Doc => owner.Document;
    public bool IsEditable => !Doc.IsReadOnly;

    /// <summary>Заголовок строки («Оборудование», «Профессия», «Инструмент»…).</summary>
    public abstract string Caption { get; }

    /// <summary>Краткое название ресурса для списка.</summary>
    public abstract string Title { get; }

    /// <summary>Перечитать после правки/отмены.</summary>
    public void Refresh() => OnPropertyChanged(string.Empty);

    /// <summary>Перенести поля записи справочника одной правкой (все публичные свойства, кроме Id).</summary>
    public void ApplyFrom(object picked) => ZiTech.App.Views.Attributes.ResourceFill.Apply(Doc, Model, picked);

    protected static string OrNone(string name, string? extra = null) =>
        string.IsNullOrWhiteSpace(name) ? "(без наименования)" : string.IsNullOrWhiteSpace(extra) ? name : $"{name} — {extra}";
}

/// <summary>Оборудование в списке.</summary>
public sealed class EquipmentCardViewModel(ResourceListViewModel owner, Equipment model) : CardViewModel(owner, model)
{
    private Equipment E => (Equipment)Model;
    public override string Caption => "Оборудование";
    public override string Title => OrNone(E.Name, E.Model);
}

/// <summary>Профессия в списке.</summary>
public sealed class WorkerCardViewModel(ResourceListViewModel owner, Worker model) : CardViewModel(owner, model)
{
    private Worker W => (Worker)Model;
    public override string Caption => "Профессия";
    public override string Title => OrNone(W.Profession, string.IsNullOrWhiteSpace(W.Grade) ? null : $"разряд {W.Grade}");
}

/// <summary>Оснащение в списке: приспособление, инструмент, материал или СОЖ.</summary>
public sealed class ToolingCardViewModel(ResourceListViewModel owner, Tooling model) : CardViewModel(owner, model)
{
    private Tooling T => (Tooling)Model;
    public override string Caption => ZiTech.App.Views.Attributes.AttributeRows.ToolingTitle(T);
    public override string Title => OrNone(T.Name, T.Designation);
}

/// <summary>Что показывает список карточек.</summary>
public enum ResourceListKind
{
    /// <summary>«Оборудование‑Профессия» операции.</summary>
    EquipmentAndWorkers,
    /// <summary>«Оснащение» операции или перехода.</summary>
    Tooling,
}

/// <summary>Пункт меню «Добавить ▾» (с подменю «Объекты из ТП ▸»); <paramref name="Key"/> — ключ подсказки (<c>Hint.Key</c>).</summary>
public sealed record AddMenuEntry(string Header, string Key, Action? Run, IReadOnlyList<AddMenuEntry>? Children = null);

/// <summary>
/// Список карточек с панелью «Добавить ▾ / Удалить / Выше / Ниже / Из справочника (F2)».
/// Порядок карточек = порядок в картах. Список держит карточки в соответствии с моделью после каждой правки
/// (карточка того же объекта переиспользуется, чтобы не сбивать фокус ввода).
/// </summary>
public sealed class ResourceListViewModel : ObservableObject, IDisposable
{
    private readonly ResourceListKind _kind;
    private readonly Func<List<Equipment>?> _equipment;
    private readonly Func<List<Worker>?> _workers;
    private readonly Func<List<Tooling>?> _tooling;
    private readonly IResourceCatalogPicker? _picker;
    private readonly IShell? _shell;
    private CardViewModel? _selected;

    /// <summary>Список «Оборудование‑Профессия» операции.</summary>
    public static ResourceListViewModel ForEquipment(DocumentViewModel doc, Operation op, IResourceCatalogPicker? picker, IShell? shell) =>
        new(doc, ResourceListKind.EquipmentAndWorkers, () => op.Equipment, () => op.Workers, () => null, picker, shell);

    /// <summary>Список «Оснащение» (операции — <c>op.Tooling</c>, перехода — <c>step.Tooling</c>).</summary>
    public static ResourceListViewModel ForTooling(DocumentViewModel doc, Func<List<Tooling>> tooling, IResourceCatalogPicker? picker, IShell? shell) =>
        new(doc, ResourceListKind.Tooling, () => null, () => null, tooling, picker, shell);

    private ResourceListViewModel(DocumentViewModel doc, ResourceListKind kind, Func<List<Equipment>?> equipment, Func<List<Worker>?> workers,
        Func<List<Tooling>?> tooling, IResourceCatalogPicker? picker, IShell? shell)
    {
        Document = doc;
        _kind = kind;
        _equipment = equipment;
        _workers = workers;
        _tooling = tooling;
        _picker = picker;
        _shell = shell;
        RemoveCommand = new ShellCommand(Remove, () => CanEdit && Selected is not null);
        MoveUpCommand = new ShellCommand(() => Move(-1), () => CanMove(-1));
        MoveDownCommand = new ShellCommand(() => Move(+1), () => CanMove(+1));
        PickCommand = new ShellCommand(PickFromCatalog, () => CanEdit && Selected is not null && _picker is not null);
        Sync();
        Document.Changed += OnDocChanged;
    }

    public DocumentViewModel Document { get; }

    public ObservableCollection<CardViewModel> Cards { get; } = [];

    public CardViewModel? Selected
    {
        get => _selected;
        set => SetProperty(ref _selected, value);
    }

    public bool CanEdit => !Document.IsReadOnly;

    /// <summary>Подключён ли выбор из справочника (иначе кнопка скрыта).</summary>
    public bool HasCatalog => _picker is not null;

    public ICommand RemoveCommand { get; }
    public ICommand MoveUpCommand { get; }
    public ICommand MoveDownCommand { get; }
    /// <summary>F2 / «Из справочника» — заполнить выбранную карточку записью справочника (<see cref="IResourceCatalogPicker"/>).</summary>
    public ICommand PickCommand { get; }

    /// <summary>Пункты «Добавить ▾» для этого списка; последний — «Объекты из ТП ▸» с ресурсами, уже введёнными в ТП.</summary>
    public IReadOnlyList<AddMenuEntry> AddMenu()
    {
        var entries = new List<AddMenuEntry>();
        if (_kind == ResourceListKind.EquipmentAndWorkers)
        {
            entries.Add(new AddMenuEntry("Оборудование", "resources.add.equipment", () => Add(_equipment()!, new Equipment())));
            entries.Add(new AddMenuEntry("Профессию", "resources.add.worker", () => Add(_workers()!, new Worker())));
        }
        else
        {
            entries.Add(new AddMenuEntry("Приспособление", "resources.add.fixture", () => Add(_tooling()!, new Tooling { Kind = ToolingKind.Fixture })));
            entries.Add(new AddMenuEntry("Инструмент", "resources.add.tool", () => Add(_tooling()!, new Tooling { Kind = ToolingKind.CuttingTool })));
            entries.Add(new AddMenuEntry("Материал", "resources.add.material", () => Add(_tooling()!, new Tooling { Kind = ToolingKind.Material })));
        }
        var objects = ProcessObjects.Collect(Document.Process)
            .Where(o => _kind == ResourceListKind.Tooling ? o.Item is Tooling : o.Item is Equipment or Worker)
            .Select(o => new AddMenuEntry(o.Label, "resources.add.process.item", () => AddCopy(o.Item)))
            .ToList();
        entries.Add(new AddMenuEntry("Объекты из ТП", "resources.add.process", null, objects));
        return entries;
    }

    /// <summary>Добавить копию ресурса, уже введённого в ТП («Объекты из ТП»).</summary>
    public void AddCopy(object item)
    {
        switch (item)
        {
            case Equipment e when _equipment() is { } l: Add(l, ResourceOps.Copy(e)); break;
            case Worker w when _workers() is { } l: Add(l, ResourceOps.Copy(w)); break;
            case Tooling t when _tooling() is { } l: Add(l, ResourceOps.Copy(t)); break;
        }
    }

    /// <summary>Добавить одной правкой; оснащение сразу открывается в «Карточке» (курсор в «Наименовании»).</summary>
    private void Add<T>(List<T> list, T item) where T : class
    {
        var added = _kind == ResourceListKind.Tooling
            ? ZiTech.App.Views.Attributes.ResourceNavigator.AddAndOpen(Document, list, item)
            : Document.Execute(ResourceOps.Add(list, item));
        if (!added) return;
        Selected = Cards.FirstOrDefault(c => ReferenceEquals(c.Model, item));
    }

    private void Remove()
    {
        if (Selected is not { } card) return;
        var index = Cards.IndexOf(card);
        var ok = card.Model switch
        {
            Equipment e => Document.Execute(ResourceOps.Remove(_equipment()!, e)),
            Worker w => Document.Execute(ResourceOps.Remove(_workers()!, w)),
            Tooling t => Document.Execute(ResourceOps.Remove(_tooling()!, t)),
            _ => false,
        };
        if (ok && Cards.Count > 0) Selected = Cards[Math.Clamp(index - 1, 0, Cards.Count - 1)];
    }

    private bool CanMove(int delta)
    {
        if (!CanEdit || Selected is not { } card) return false;
        var (count, index) = card.Model switch
        {
            Equipment e => (_equipment()!.Count, _equipment()!.IndexOf(e)),
            Worker w => (_workers()!.Count, _workers()!.IndexOf(w)),
            Tooling t => (_tooling()!.Count, _tooling()!.IndexOf(t)),
            _ => (0, -1),
        };
        return index >= 0 && index + delta >= 0 && index + delta < count;
    }

    private void Move(int delta)
    {
        if (!CanMove(delta)) return;
        var card = Selected!;
        _ = card.Model switch
        {
            Equipment e => Document.Execute(ResourceOps.Move(_equipment()!, e, delta)),
            Worker w => Document.Execute(ResourceOps.Move(_workers()!, w, delta)),
            Tooling t => Document.Execute(ResourceOps.Move(_tooling()!, t, delta)),
            _ => false,
        };
        Selected = card;
    }

    private void PickFromCatalog()
    {
        if (_picker is null || _shell is null || Selected is not { } card) return;
        if (_picker.Pick(card.Model, _shell) is { } picked) card.ApplyFrom(picked);
    }

    private void OnDocChanged(object? sender, EventArgs e) => Sync();

    /// <summary>Привести карточки к спискам модели (по ссылкам на объекты), остальные — перечитать.</summary>
    private void Sync()
    {
        var models = new List<object>();
        models.AddRange(_equipment() ?? []);
        models.AddRange(_workers() ?? []);
        models.AddRange(_tooling() ?? []);

        var existing = Cards.ToDictionary(c => c.Model, ReferenceEqualityComparer.Instance);
        var desired = models.Select(m => existing.TryGetValue(m, out var c) ? c : Create(m)).ToList();
        for (var i = 0; i < desired.Count; i++)
        {
            var at = Cards.IndexOf(desired[i]);
            if (at == i) continue;
            if (at < 0) Cards.Insert(i, desired[i]);
            else Cards.Move(at, i);
        }
        while (Cards.Count > desired.Count) Cards.RemoveAt(Cards.Count - 1);
        foreach (var c in Cards) c.Refresh();
        if (Selected is not null && !Cards.Contains(Selected)) Selected = null;
        OnPropertyChanged(nameof(CanEdit));
    }

    private CardViewModel Create(object m) => m switch
    {
        Equipment e => new EquipmentCardViewModel(this, e),
        Worker w => new WorkerCardViewModel(this, w),
        Tooling t => new ToolingCardViewModel(this, t),
        _ => throw new ArgumentException("Неизвестная карточка.", nameof(m)),
    };

    public void Dispose() => Document.Changed -= OnDocChanged;
}
