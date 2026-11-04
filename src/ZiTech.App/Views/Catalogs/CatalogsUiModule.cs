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
        services.AddSingleton<CatalogsRibbon>();
        services.AddSingleton<IRibbonContributor>(sp => sp.GetRequiredService<CatalogsRibbon>());
        services.AddSingleton<ISidebarItemProvider>(sp => new ZiTech.App.Shell.BuiltIn.SidebarItem("sidebar.catalogs", "Справочники",
            SymbolRegular.Library24, 30, _ => sp.GetRequiredService<CatalogsRibbon>().Open()));
        return services;
    }
}

/// <summary>Окно справочников служебной вкладкой: значок «Справочники» боковой панели и контекстная «Переход → Шаблоны перехода».</summary>
internal sealed class CatalogsRibbon(IShell shell, ICatalogStore store, IStandardCatalog standard) : IRibbonContributor
{
    private CatalogsViewModel? _open;

    public IEnumerable<RibbonItem> GetItems()
    {
        yield return new RibbonItem(RibbonTabs.ContextStep, "Переход", "Шаблоны перехода", SymbolRegular.DocumentText24,
            new ShellCommand(() => Open(CatalogKind.StepTemplate)))
        {
            Id = "context.step.templates",
            Order = 2,
            ToolTip = "Справочник шаблонов текста переходов: свои и стандартные; в тексте перехода они подсказываются при вводе",
        };
    }

    /// <summary>Открыть (или активировать) вкладку справочников; <paramref name="kind"/> — сразу на этом разделе.</summary>
    public void Open() => Open(null);

    public void Open(CatalogKind? kind)
    {
        shell.ShowToolTab(CatalogsUiModule.TabId, "Справочники", () =>
        {
            _open = new CatalogsViewModel(store, shell.Dialogs,
                (title, label, initial) => PromptWindow.Ask(Application.Current?.MainWindow, title, label, initial), standard);
            return new CatalogsView(_open);
        });
        if (kind is { } k && _open?.Kinds.FirstOrDefault(e => e.Kind == k) is { } entry) _open.SelectedKind = entry;
    }
}
