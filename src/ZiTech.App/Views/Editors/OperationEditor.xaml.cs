using System.Windows.Controls;
using System.Windows.Input;
using ZiTech.App.Shell;
using ZiTech.App.ViewModels;
using ZiTech.App.Views.Catalogs;
using ZiTech.Catalogs;
using ZiTech.Core.Editing;
using ZiTech.Core.Model;
using ZiTech.Core.Ops;

namespace ZiTech.App.Views.Editors;

/// <summary>Редактор операции: поля §4.2 и вкладки «Оборудование‑Профессия» | «Оснащение».</summary>
public partial class OperationEditor : UserControl
{
    public OperationEditor() => InitializeComponent();
}

/// <summary>
/// Вкладка «Информация об операции». Справочники (выбор и подсказки) — необязательные сервисы DI: без них
/// кнопка «…» у наименования скрыта, а карточки подсказывают только «Объекты из ТП».
/// </summary>
public sealed class OperationEditorTabProvider : IEditorTabProvider
{
    private readonly IResourceCatalogPicker? _picker;
    private readonly ICatalogSuggest? _suggest;
    private readonly ICatalogPicker? _catalog;

    public OperationEditorTabProvider(IEnumerable<IResourceCatalogPicker> pickers) : this(pickers, [], []) { }

    public OperationEditorTabProvider(IEnumerable<IResourceCatalogPicker> pickers, IEnumerable<ICatalogSuggest> suggests, IEnumerable<ICatalogPicker> catalogs)
    {
        _picker = pickers.LastOrDefault();
        _suggest = suggests.LastOrDefault();
        _catalog = catalogs.LastOrDefault();
    }

    public string Id => "operation.info";
    public string Title => "Информация об операции";
    public int Order => 0;
    public bool AppliesTo(object target) => target is Operation;

    public System.Windows.FrameworkElement Create(EditorContext context) =>
        new OperationEditor { DataContext = new OperationEditorViewModel(context.Document, (Operation)context.Target, _picker, context.Shell, _suggest, _catalog) };
}

/// <summary>Поля операции; номер — ручной (автонумерация его не трогает), пустой — снова автоматический.</summary>
public sealed class OperationEditorViewModel : EditorViewModelBase
{
    private readonly Operation _op;

    private readonly ICatalogPicker? _catalog;

    /// <param name="suggest">Подсказки из справочника в карточках ресурсов.</param>
    /// <param name="catalog">Выбор наименования операции из справочника операций (кнопка «…»).</param>
    public OperationEditorViewModel(DocumentViewModel doc, Operation op, IResourceCatalogPicker? picker, IShell? shell,
        ICatalogSuggest? suggest = null, ICatalogPicker? catalog = null) : base(doc)
    {
        _op = op;
        _catalog = catalog;
        EquipmentList = ResourceListViewModel.ForEquipment(doc, op, picker, shell, suggest);
        ToolingList = ResourceListViewModel.ForTooling(doc, () => op.Tooling, picker, shell, suggest);
        PickOperationCommand = new ShellCommand(PickOperation, () => HasOperationCatalog && !IsReadOnly);
    }

    public ResourceListViewModel EquipmentList { get; }
    public ResourceListViewModel ToolingList { get; }

    /// <summary>Подключён ли справочник операций (иначе кнопка «…» скрыта).</summary>
    public bool HasOperationCatalog => _catalog is not null;

    /// <summary>«…» у наименования: выбрать операцию из справочника — наименование и код одной правкой.</summary>
    public ICommand PickOperationCommand { get; }

    private void PickOperation()
    {
        if (_catalog is null || IsReadOnly) return;
        if (_catalog.Pick(CatalogKind.Operation, _op.Name) is not { } item) return;
        var parts = new List<IEditCommand>();
        if (item.Name.Trim() is { Length: > 0 } name && name != _op.Name) parts.Add(ProcessOps.SetProperty(_op, nameof(Operation.Name), name));
        if (item.Code.Trim() is { Length: > 0 } code && code != _op.Code) parts.Add(ProcessOps.SetProperty(_op, nameof(Operation.Code), code));
        if (parts.Count > 0) Doc.Execute(ProcessOps.Composite("Операция из справочника", parts.ToArray()));
    }

    public string Number
    {
        get => _op.Number;
        set
        {
            var v = (value ?? "").Trim();
            if (v == _op.Number) return;
            if (!Doc.Execute(NumberingOps.SetNumber(_op.Id, v))) OnPropertyChanged(string.Empty);
        }
    }

    public string NumberHint => _op.ManualNumber
        ? "Номер задан вручную — автонумерация его не меняет. Очистите поле, чтобы вернуть автоматический номер."
        : "Номер ставится автонумерацией; введённый вручную номер сохраняется.";

    public string Code { get => _op.Code; set => SetText(_op, nameof(Operation.Code), value); }
    public string Name { get => _op.Name; set => SetText(_op, nameof(Operation.Name), value); }
    public string IotNumber { get => _op.IotNumber; set => SetText(_op, nameof(Operation.IotNumber), value); }
    public string Workshop { get => _op.Workshop; set => SetText(_op, nameof(Operation.Workshop), value); }
    public string Section { get => _op.Section; set => SetText(_op, nameof(Operation.Section), value); }
    public string Workplace { get => _op.Workplace; set => SetText(_op, nameof(Operation.Workplace), value); }
    public string Koid { get => _op.Koid.ToString(); set => SetInt(_op, nameof(Operation.Koid), value, 1); }

    public override void Dispose()
    {
        base.Dispose();
        EquipmentList.Dispose();
        ToolingList.Dispose();
    }
}
