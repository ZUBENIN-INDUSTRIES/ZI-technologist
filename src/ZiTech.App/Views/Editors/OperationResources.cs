using System.Windows;
using System.Windows.Controls;
using ZiTech.App.Shell;
using ZiTech.Core.Model;

namespace ZiTech.App.Views.Editors;

/// <summary>
/// Вкладка «Ресурсы» операции: состав и порядок оборудования, профессий и оснастки (добавить, удалить, переставить,
/// «Из справочника»). Поля ресурсов — на вкладке «Атрибуты».
/// </summary>
public sealed class OperationResourcesTabProvider : IEditorTabProvider
{
    private readonly IResourceCatalogPicker? _picker;

    public OperationResourcesTabProvider(IEnumerable<IResourceCatalogPicker> pickers) => _picker = pickers.LastOrDefault();

    public string Id => "operation.resources";
    public string Title => "Ресурсы";
    public int Order => 10;
    public bool AppliesTo(object target) => target is Operation;

    public FrameworkElement Create(EditorContext context)
    {
        var op = (Operation)context.Target;
        var vm = new OperationResourcesViewModel(
            ResourceListViewModel.ForEquipment(context.Document, op, _picker, context.Shell),
            ResourceListViewModel.ForTooling(context.Document, () => op.Tooling, _picker, context.Shell));
        var tabs = new TabControl { DataContext = vm };
        if (Application.Current?.TryFindResource("ZsPanelTabs") is Style style) tabs.Style = style;
        tabs.Items.Add(new TabItem { Header = "Оборудование‑Профессия", Content = new ResourceListView { DataContext = vm.EquipmentList, Margin = new Thickness(0, 8, 0, 0) } });
        tabs.Items.Add(new TabItem { Header = "Оснащение", Content = new ResourceListView { DataContext = vm.ToolingList, Margin = new Thickness(0, 8, 0, 0) } });
        return tabs;
    }
}

/// <summary>Два списка ресурсов операции; освобождается оболочкой при смене объекта.</summary>
public sealed class OperationResourcesViewModel(ResourceListViewModel equipment, ResourceListViewModel tooling) : IDisposable
{
    public ResourceListViewModel EquipmentList { get; } = equipment;
    public ResourceListViewModel ToolingList { get; } = tooling;

    public void Dispose()
    {
        EquipmentList.Dispose();
        ToolingList.Dispose();
    }
}
