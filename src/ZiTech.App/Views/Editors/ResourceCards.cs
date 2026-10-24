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

/// <summary>Карточка ресурса: поля читаются из модели, правка — командой.</summary>
public abstract class CardViewModel : ObservableObject, ISuggestionSource
{
    private readonly ResourceListViewModel _owner;

    protected CardViewModel(ResourceListViewModel owner, object model)
    {
        _owner = owner;
        Model = model;
    }

    /// <summary>Объект модели (<see cref="Equipment"/>, <see cref="Worker"/>, <see cref="Tooling"/>).</summary>
    public object Model { get; }

    protected DocumentViewModel Doc => _owner.Document;
    public bool IsEditable => !Doc.IsReadOnly;

    /// <summary>Заголовок карточки («Оборудование», «Профессия», «Инструмент»…).</summary>
    public abstract string Caption { get; }

    public abstract IReadOnlyList<string> Suggestions(string field);

    /// <summary>Сколько подсказок показывать при наборе.</summary>
    public const int SuggestLimit = 20;

    /// <summary>
    /// Подсказки при наборе <paramref name="text"/>: значения из ТП и записи справочника того же вида
    /// (<see cref="ICatalogSuggest"/>), совпадающие по началу — первыми. Пустой ввод или нет справочника — значения из ТП.
    /// </summary>
    public IReadOnlyList<string> Suggestions(string field, string text)
    {
        var own = Suggestions(field);
        if (_owner.CatalogSuggest is not { } catalog || string.IsNullOrWhiteSpace(text) || CatalogKindOf(field) is not { } kind) return own;
        return catalog.Suggest(kind, text, own, SuggestLimit);
    }

    /// <summary>Справочник, из которого подсказывается поле (наименование), или null.</summary>
    protected virtual CatalogKind? CatalogKindOf(string field) => null;

    /// <summary>Перечитать поля после правки/отмены.</summary>
    public void Refresh() => OnPropertyChanged(string.Empty);

    protected void Set(string property, object? value)
    {
        var current = Model.GetType().GetProperty(property)!.GetValue(Model);
        if (Equals(current, value)) return;
        if (!Doc.Execute(ProcessOps.SetProperty(Model, property, value))) Refresh();
    }

    protected void SetText(string property, string? value) => Set(property, (value ?? "").Trim());

    protected void SetNullable(string property, string? text)
    {
        if (Numbers.TryParse(text, out var v)) Set(property, v);
        else Refresh();
    }

    protected void SetDouble(string property, string? text)
    {
        if (Numbers.TryParse(text, out var v) && v is { } d) Set(property, d);
        else Refresh();
    }

    protected void SetInt(string property, string? text)
    {
        if (int.TryParse((text ?? "").Trim(), out var v) && v >= 0) Set(property, v);
        else Refresh();
    }

    /// <summary>
    /// Перенести поля записи справочника в карточку одной правкой (все публичные свойства, кроме Id).
    /// </summary>
    public void ApplyFrom(object picked)
    {
        if (picked.GetType() != Model.GetType()) return;
        var parts = Model.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.CanRead && p.CanWrite && p.Name != "Id" && !Equals(p.GetValue(Model), p.GetValue(picked)))
            .Select(p => ProcessOps.SetProperty(Model, p.Name, p.GetValue(picked)))
            .ToArray();
        if (parts.Length > 0) Doc.Execute(ProcessOps.Composite("Из справочника", parts));
    }
}

/// <summary>Карточка оборудования: код, наименование, модель, устройство ЧПУ, инв. №.</summary>
public sealed class EquipmentCardViewModel(ResourceListViewModel owner, Equipment model) : CardViewModel(owner, model)
{
    private Equipment E => (Equipment)Model;
    public override string Caption => "Оборудование";
    public string Code { get => E.Code; set => SetText(nameof(Equipment.Code), value); }
    public string Name { get => E.Name; set => SetText(nameof(Equipment.Name), value); }
    public string ModelName { get => E.Model; set => SetText(nameof(Equipment.Model), value); }
    public string CncDevice { get => E.CncDevice; set => SetText(nameof(Equipment.CncDevice), value); }
    public string InventoryNo { get => E.InventoryNo; set => SetText(nameof(Equipment.InventoryNo), value); }

    public override IReadOnlyList<string> Suggestions(string field) => field switch
    {
        nameof(Code) => ProcessObjects.Values<Equipment>(Doc.Process, e => e.Code),
        nameof(Name) => ProcessObjects.Values<Equipment>(Doc.Process, e => e.Name),
        nameof(ModelName) => ProcessObjects.Values<Equipment>(Doc.Process, e => e.Model),
        nameof(CncDevice) => ProcessObjects.Values<Equipment>(Doc.Process, e => e.CncDevice),
        _ => [],
    };

    protected override CatalogKind? CatalogKindOf(string field) => field == nameof(Name) ? CatalogKind.Equipment : null;
}

/// <summary>Карточка профессии: код, профессия, разряд, СМ, УТ, КР, Кшт.</summary>
public sealed class WorkerCardViewModel(ResourceListViewModel owner, Worker model) : CardViewModel(owner, model)
{
    private Worker W => (Worker)Model;
    public override string Caption => "Профессия";
    public string ProfessionCode { get => W.ProfessionCode; set => SetText(nameof(Worker.ProfessionCode), value); }
    public string Profession { get => W.Profession; set => SetText(nameof(Worker.Profession), value); }
    public string Grade { get => W.Grade; set => SetText(nameof(Worker.Grade), value); }
    public string Sm { get => W.Sm; set => SetText(nameof(Worker.Sm), value); }
    public string Ut { get => W.Ut; set => SetText(nameof(Worker.Ut), value); }
    public string Kr { get => W.Kr.ToString(); set => SetInt(nameof(Worker.Kr), value); }
    public string Kpc { get => Numbers.Format(W.Kpc); set => SetDouble(nameof(Worker.Kpc), value); }

    public override IReadOnlyList<string> Suggestions(string field) => field switch
    {
        nameof(ProfessionCode) => ProcessObjects.Values<Worker>(Doc.Process, w => w.ProfessionCode),
        nameof(Profession) => ProcessObjects.Values<Worker>(Doc.Process, w => w.Profession),
        nameof(Grade) => ProcessObjects.Values<Worker>(Doc.Process, w => w.Grade),
        _ => [],
    };

    protected override CatalogKind? CatalogKindOf(string field) => field == nameof(Profession) ? CatalogKind.Profession : null;
}

/// <summary>Вид оснащения для списка «Тип оснастки».</summary>
public sealed record ToolingKindOption(ToolingKind Kind, string Code, string Title)
{
    public override string ToString() => Code;
}

/// <summary>
/// Карточка оснащения: приспособление/инструмент (тип РИ/ВИ/СИ/СП/ПР/СЛ, наименование, обозначение, ГОСТ/ТУ, количество)
/// или материал (наименование, ГОСТ/ТУ, СОЖ, ЕН, норма расхода).
/// </summary>
public sealed class ToolingCardViewModel(ResourceListViewModel owner, Tooling model) : CardViewModel(owner, model)
{
    public static readonly IReadOnlyList<ToolingKindOption> ToolKinds =
        new[] { ToolingKind.CuttingTool, ToolingKind.AuxTool, ToolingKind.MeasuringTool, ToolingKind.Special, ToolingKind.Fixture, ToolingKind.Locksmith }
            .Select(k => new ToolingKindOption(k, ToolingKinds.Code(k), ToolingKinds.Title(k))).ToList();

    private Tooling T => (Tooling)Model;

    public override string Caption => T.Kind switch
    {
        ToolingKind.Fixture => "Приспособление",
        ToolingKind.Material => "Материал",
        ToolingKind.Coolant => "Материал (СОЖ)",
        _ => "Инструмент",
    };

    public bool IsMaterial => ToolingKinds.IsMaterial(T.Kind);
    public bool IsTool => !IsMaterial;

    public IReadOnlyList<ToolingKindOption> KindOptions => ToolKinds;

    public ToolingKindOption? KindOption
    {
        get => ToolKinds.FirstOrDefault(o => o.Kind == T.Kind);
        set { if (value is not null && !IsMaterial) Set(nameof(Tooling.Kind), value.Kind); }
    }

    public bool IsCoolant
    {
        get => T.Kind == ToolingKind.Coolant;
        set { if (IsMaterial) Set(nameof(Tooling.Kind), value ? ToolingKind.Coolant : ToolingKind.Material); }
    }

    public string Name { get => T.Name; set => SetText(nameof(Tooling.Name), value); }
    public string Designation { get => T.Designation; set => SetText(nameof(Tooling.Designation), value); }
    public string Standard { get => T.Standard; set => SetText(nameof(Tooling.Standard), value); }
    public string Quantity { get => Numbers.Format(T.Quantity); set => SetDouble(nameof(Tooling.Quantity), value); }
    public string Unit { get => Numbers.Format(T.Unit); set => SetNullable(nameof(Tooling.Unit), value); }
    public string ConsumptionRate { get => Numbers.Format(T.ConsumptionRate); set => SetNullable(nameof(Tooling.ConsumptionRate), value); }
    public string ConsumptionUnit { get => T.ConsumptionUnit; set => SetText(nameof(Tooling.ConsumptionUnit), value); }

    public override IReadOnlyList<string> Suggestions(string field) => field switch
    {
        nameof(Name) => ProcessObjects.Values<Tooling>(Doc.Process, t => t.Name),
        nameof(Designation) => ProcessObjects.Values<Tooling>(Doc.Process, t => t.Designation),
        nameof(Standard) => ProcessObjects.Values<Tooling>(Doc.Process, t => t.Standard),
        _ => [],
    };

    protected override CatalogKind? CatalogKindOf(string field) =>
        field == nameof(Name) ? ResourceCatalogPicker.CatalogKindFor(T.Kind) : null;
}

/// <summary>Что показывает список карточек.</summary>
public enum ResourceListKind
{
    /// <summary>«Оборудование‑Профессия» операции.</summary>
    EquipmentAndWorkers,
    /// <summary>«Оснащение» операции или перехода.</summary>
    Tooling,
}

/// <summary>Пункт меню «Добавить ▾» (с подменю «Объекты из ТП ▸»).</summary>
public sealed record AddMenuEntry(string Header, Action? Run, IReadOnlyList<AddMenuEntry>? Children = null);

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

    /// <summary>Список «Оборудование‑Профессия» операции. <paramref name="suggest"/> — подсказки из справочника при наборе.</summary>
    public static ResourceListViewModel ForEquipment(DocumentViewModel doc, Operation op, IResourceCatalogPicker? picker, IShell? shell,
        ICatalogSuggest? suggest = null) =>
        new(doc, ResourceListKind.EquipmentAndWorkers, () => op.Equipment, () => op.Workers, () => null, picker, shell, suggest);

    /// <summary>Список «Оснащение» (операции — <c>op.Tooling</c>, перехода — <c>step.Tooling</c>).</summary>
    public static ResourceListViewModel ForTooling(DocumentViewModel doc, Func<List<Tooling>> tooling, IResourceCatalogPicker? picker, IShell? shell,
        ICatalogSuggest? suggest = null) =>
        new(doc, ResourceListKind.Tooling, () => null, () => null, tooling, picker, shell, suggest);

    private ResourceListViewModel(DocumentViewModel doc, ResourceListKind kind, Func<List<Equipment>?> equipment, Func<List<Worker>?> workers,
        Func<List<Tooling>?> tooling, IResourceCatalogPicker? picker, IShell? shell, ICatalogSuggest? suggest)
    {
        Document = doc;
        CatalogSuggest = suggest;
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

    /// <summary>Подсказки из справочника для полей карточек (null — только «Объекты из ТП»).</summary>
    public ICatalogSuggest? CatalogSuggest { get; }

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
            entries.Add(new AddMenuEntry("Оборудование", () => Add(_equipment()!, new Equipment())));
            entries.Add(new AddMenuEntry("Профессию", () => Add(_workers()!, new Worker())));
        }
        else
        {
            entries.Add(new AddMenuEntry("Приспособление", () => Add(_tooling()!, new Tooling { Kind = ToolingKind.Fixture })));
            entries.Add(new AddMenuEntry("Инструмент", () => Add(_tooling()!, new Tooling { Kind = ToolingKind.CuttingTool })));
            entries.Add(new AddMenuEntry("Материал", () => Add(_tooling()!, new Tooling { Kind = ToolingKind.Material })));
        }
        var objects = ProcessObjects.Collect(Document.Process)
            .Where(o => _kind == ResourceListKind.Tooling ? o.Item is Tooling : o.Item is Equipment or Worker)
            .Select(o => new AddMenuEntry(o.Label, () => AddCopy(o.Item)))
            .ToList();
        entries.Add(new AddMenuEntry("Объекты из ТП", null, objects));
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

    private void Add<T>(List<T> list, T item) where T : class
    {
        if (!Document.Execute(ResourceOps.Add(list, item))) return;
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
