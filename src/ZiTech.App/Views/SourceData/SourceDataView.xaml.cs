using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Microsoft.Extensions.DependencyInjection;
using ZiTech.App.Shell;
using ZiTech.App.UI.Hints;
using ZiTech.App.Views.Catalogs;
using ZiTech.Catalogs;
using ZiTech.Core.Model;

namespace ZiTech.App.Views.SourceData;

/// <summary>
/// Вкладка «Исходные данные» (DataContext — <see cref="SourceDataViewModel"/>): материалы и заготовка, ДСЕ, чертёж, 3D-модель.
/// Поля вводятся с автодополнением (<c>Autocomplete.Field</c>), F2 открывает справочник материалов.
/// </summary>
public partial class SourceDataView : UserControl
{
    public SourceDataView()
    {
        InitializeComponent();
        NameCells();
    }

    /// <summary>Ключ подсказки столбца таблицы материалов (он же AutomationId ячейки).</summary>
    private static readonly IReadOnlyDictionary<string, string> ReadOnlyColumnKeys = new Dictionary<string, string>
    {
        ["Размер заготовки"] = "blank.size",
        ["Норма"] = "material.rate",
        ["КИМ"] = "material.kim",
    };

    /// <summary>
    /// G03: ячейка таблицы видна в UI Automation с именем по заголовку столбца и AutomationId по ключу поля —
    /// внешний инструмент находит «Марку» строки, не входя в режим правки.
    /// </summary>
    private void NameCells()
    {
        var baseStyle = TryFindResource(typeof(DataGridCell)) as Style;
        foreach (var column in Grid.Columns)
        {
            if (column.Header is not string header) continue;
            var key = column is DataGridBoundColumn { EditingElementStyle: { } edit }
                ? edit.Setters.OfType<Setter>().FirstOrDefault(s => s.Property == Hint.KeyProperty)?.Value as string
                : null;
            key ??= column is DataGridComboBoxColumn { EditingElementStyle: { } combo }
                ? combo.Setters.OfType<Setter>().FirstOrDefault(s => s.Property == Hint.KeyProperty)?.Value as string
                : null;
            if (key is null && !ReadOnlyColumnKeys.TryGetValue(header, out key)) continue;
            var style = new Style(typeof(DataGridCell), column.CellStyle ?? baseStyle);
            style.Setters.Add(new Setter(AutomationProperties.AutomationIdProperty, key));
            style.Setters.Add(new Setter(AutomationProperties.NameProperty, header));
            column.CellStyle = style;
        }
    }

    public static IReadOnlyList<BlankShapeOption> ShapeOptions => BlankShapeOption.All;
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
        var vm = new SourceDataViewModel(context.Document, services.GetService<ICatalogPicker>(), context.Shell,
            standard: services.GetService<IStandardCatalog>());
        return new SourceDataView { DataContext = vm };
    }
}
