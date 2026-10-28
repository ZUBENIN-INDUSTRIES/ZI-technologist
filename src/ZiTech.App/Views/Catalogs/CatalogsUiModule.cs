using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using Wpf.Ui.Controls;
using ZiTech.App.Shell;
using ZiTech.App.Views.Catalogs;
using ZiTech.Catalogs;

// Пространство имён ZiTech.App — чтобы App.ConfigureServices вызывал AddCatalogsUi() без правки блока using.
namespace ZiTech.App;

/// <summary>UI справочников: окно, сервис выбора, кнопка ленты; заполнители и атрибуты материала («Исходные данные»).</summary>
public static class CatalogsUiModule
{
    public const string TabId = "catalogs";

    public static IServiceCollection AddCatalogsUi(this IServiceCollection services)
    {
        services.AddSingleton<ICatalogPicker, CatalogPicker>();
        services.AddSourceDataSupport();
        services.AddSingleton<IRibbonContributor, CatalogsRibbon>();
        return services;
    }
}

/// <summary>Вкладка ленты «Справочники»: открывает окно справочников служебной вкладкой.</summary>
internal sealed class CatalogsRibbon(IShell shell, ICatalogStore store, IStandardCatalog standard) : IRibbonContributor
{
    public IEnumerable<RibbonItem> GetItems()
    {
        yield return new RibbonItem(RibbonTabs.Catalogs, "Справочники", "Справочники", SymbolRegular.BookOpen24,
            new ShellCommand(Open))
        {
            Id = "catalogs.open",
            ToolTip = "Оборудование, инструмент, материалы, шаблоны переходов и другие справочники",
        };
    }

    /// <summary>Открыть (или активировать) вкладку справочников.</summary>
    public void Open() => shell.ShowToolTab(CatalogsUiModule.TabId, "Справочники", () =>
        new CatalogsView(new CatalogsViewModel(store, shell.Dialogs,
            (title, label, initial) => PromptWindow.Ask(Application.Current?.MainWindow, title, label, initial), standard)));
}
