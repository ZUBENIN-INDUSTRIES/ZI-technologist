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
/// Поля вводятся с автодополнением (<c>Autocomplete.Field</c>), F2 открывает справочник материалов.
/// </summary>
public partial class SourceDataView : UserControl
{
    public SourceDataView() => InitializeComponent();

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
