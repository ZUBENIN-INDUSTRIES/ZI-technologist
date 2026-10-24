using System.Windows;
using System.Windows.Controls;
using Microsoft.Extensions.DependencyInjection;
using ZiTech.App.Shell;
using ZiTech.App.Views.Catalogs;
using ZiTech.Catalogs;
using ZiTech.Core.Model;

namespace ZiTech.App.Views.SourceData;

/// <summary>
/// Вкладка «Исходные данные» (DataContext — <see cref="SourceDataViewModel"/>): материалы и заготовка, ДСЕ, чертёж, 3D-модель.
/// В ячейке «Основной материал» — подсказки из справочника и ТП, F2 открывает справочник материалов.
/// </summary>
public partial class SourceDataView : UserControl
{
    private IDisposable? _suggest;

    public SourceDataView() => InitializeComponent();

    /// <summary>Подсказки по справочнику (null — без автодополнения).</summary>
    public ICatalogSuggest? Suggest { get; init; }

    public static IReadOnlyList<BlankShapeOption> ShapeOptions => BlankShapeOption.All;

    private void OnPreparingCell(object? sender, DataGridPreparingCellForEditEventArgs e)
    {
        _suggest?.Dispose();
        _suggest = null;
        if (Suggest is null || DataContext is not SourceDataViewModel vm) return;
        if (e.Column.DisplayIndex != 0 || e.EditingElement is not TextBox box || e.Row.Item is not MaterialItemViewModel item) return;
        _suggest = Suggest.Attach(box, CatalogKind.Material, () => vm.MaterialNames, picked => vm.ApplyCatalog(item, picked));
    }

    private void OnCellEditEnding(object? sender, DataGridCellEditEndingEventArgs e)
    {
        // Отключаем подсказки после завершения правки: выпадающий список не должен жить дольше ячейки.
        Dispatcher.BeginInvoke(() => { _suggest?.Dispose(); _suggest = null; }, System.Windows.Threading.DispatcherPriority.Background);
    }
}

/// <summary>Вкладка «Исходные данные»: одинакова на корне, операции и переходе.</summary>
public sealed class SourceDataTabProvider(IServiceProvider services) : IEditorTabProvider
{
    public string Id => "source.data";
    public string Title => "Исходные данные";
    public int Order => 35;
    public bool AppliesTo(object target) => target is TechProcess or Operation or Step;

    public FrameworkElement Create(EditorContext context)
    {
        var vm = new SourceDataViewModel(context.Document, services.GetService<ICatalogPicker>(), context.Shell);
        return new SourceDataView { DataContext = vm, Suggest = services.GetService<ICatalogSuggest>() };
    }
}
