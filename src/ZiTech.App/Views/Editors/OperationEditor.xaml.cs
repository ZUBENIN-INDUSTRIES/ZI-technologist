using System.Windows.Controls;
using ZiTech.App.Shell;
using ZiTech.App.ViewModels;
using ZiTech.Core.Model;
using ZiTech.Core.Ops;

namespace ZiTech.App.Views.Editors;

/// <summary>Редактор операции: поля §4.2 и вкладки «Оборудование‑Профессия» | «Оснащение».</summary>
public partial class OperationEditor : UserControl
{
    public OperationEditor() => InitializeComponent();
}

/// <summary>Вкладка «Информация об операции».</summary>
public sealed class OperationEditorTabProvider(IEnumerable<IResourceCatalogPicker> pickers) : IEditorTabProvider
{
    public string Id => "operation.info";
    public string Title => "Информация об операции";
    public int Order => 0;
    public bool AppliesTo(object target) => target is Operation;

    public System.Windows.FrameworkElement Create(EditorContext context) =>
        new OperationEditor { DataContext = new OperationEditorViewModel(context.Document, (Operation)context.Target, pickers.LastOrDefault(), context.Shell) };
}

/// <summary>Поля операции; номер — ручной (автонумерация его не трогает), пустой — снова автоматический.</summary>
public sealed class OperationEditorViewModel : EditorViewModelBase
{
    private readonly Operation _op;

    public OperationEditorViewModel(DocumentViewModel doc, Operation op, IResourceCatalogPicker? picker, IShell? shell) : base(doc)
    {
        _op = op;
        EquipmentList = ResourceListViewModel.ForEquipment(doc, op, picker, shell);
        ToolingList = ResourceListViewModel.ForTooling(doc, () => op.Tooling, picker, shell);
    }

    public ResourceListViewModel EquipmentList { get; }
    public ResourceListViewModel ToolingList { get; }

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
