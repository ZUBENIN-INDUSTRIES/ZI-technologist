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
    public static IServiceCollection AddCatalogsUi(this IServiceCollection services)
    {
        services.AddSingleton<ICatalogPicker, CatalogPicker>();
        services.AddSourceDataSupport();
        services.AddSingleton<CatalogsRibbon>();
        services.AddSingleton<IRibbonContributor>(sp => sp.GetRequiredService<CatalogsRibbon>());
        return services;
    }
}

/// <summary>
/// «Сервис → Справочники» — отдельное окно со справочниками (один экземпляр; повторное нажатие поднимает его),
/// и контекстная «Переход → Шаблоны перехода» — то же окно на разделе шаблонов.
/// </summary>
internal sealed class CatalogsRibbon(IShell shell, ICatalogStore store, IStandardCatalog standard) : IRibbonContributor
{
    private CatalogsWindow? _window;

    public IEnumerable<RibbonItem> GetItems()
    {
        yield return new RibbonItem(RibbonTabs.Service, "Программа", "Справочники", SymbolRegular.Library24, new ShellCommand(Open))
        {
            Id = "service.catalogs",
            Order = 0,
            ToolTip = "Окно справочников: станки, инструмент, материалы, профессии, шаблоны переходов — свои и стандартные",
        };
        yield return new RibbonItem(RibbonTabs.ContextStep, "Переход", "Шаблоны перехода", SymbolRegular.DocumentText24,
            new ShellCommand(() => Open(CatalogKind.StepTemplate)))
        {
            Id = "context.step.templates",
            Order = 2,
            ToolTip = "Справочник шаблонов текста переходов: свои и стандартные; в тексте перехода они подсказываются при вводе",
        };
    }

    /// <summary>Открыть (или поднять) окно справочников.</summary>
    public void Open() => Open(null);

    /// <summary>Открыть (или поднять) окно справочников; <paramref name="kind"/> — сразу на этом разделе.</summary>
    public void Open(CatalogKind? kind)
    {
        if (_window is null)
        {
            var owner = Application.Current?.MainWindow;
            var vm = new CatalogsViewModel(store, shell.Dialogs,
                (title, label, initial) => PromptWindow.Ask(_window ?? owner, title, label, initial), standard);
            _window = new CatalogsWindow(vm);
            if (owner is { IsVisible: true } && !ReferenceEquals(owner, _window)) _window.Owner = owner;
            _window.Closed += (_, _) => _window = null;
            _window.Show();
        }
        else
        {
            if (_window.WindowState == WindowState.Minimized) _window.WindowState = WindowState.Normal;
            _window.Activate();
        }
        if (kind is { } k && _window.Model.Kinds.FirstOrDefault(e => e.Kind == k) is { } entry) _window.Model.SelectedKind = entry;
    }

    /// <summary>Открытое окно справочников (для тестов); null — закрыто.</summary>
    internal CatalogsWindow? Window => _window;
}
