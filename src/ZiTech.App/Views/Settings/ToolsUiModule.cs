using Microsoft.Extensions.DependencyInjection;
using Wpf.Ui.Controls;
using ZiTech.App.Shell;
using ZiTech.App.ViewModels;
using ZiTech.App.Views.Check;
using ZiTech.App.Views.Search;
using ZiTech.App.Views.Settings;

// Пространство имён ZiTech.App — чтобы App.ConfigureServices вызывал AddToolsUi() без правки блока using.
namespace ZiTech.App;

/// <summary>Проверка ТП, поиск и замена, настройки (таск 11): панель, окно поиска, вкладка «Сервис → Настройки».</summary>
public static class ToolsUiModule
{
    public static IServiceCollection AddToolsUi(this IServiceCollection services)
    {
        services.AddSingleton<IBottomPanelProvider, CheckPanelProvider>();
        services.AddSingleton<SearchController>();
        services.AddSingleton<IRibbonContributor, SearchRibbon>();
        services.AddSingleton<SettingsApplier>();
        services.AddSingleton<IRibbonContributor, SettingsRibbon>();
        return services;
    }
}

/// <summary>«Сервис → Настройки»; при создании применяет размер шрифта интерфейса из settings.json.</summary>
internal sealed class SettingsRibbon : IRibbonContributor
{
    private readonly SettingsApplier _applier;
    private readonly IShell _shell;

    public SettingsRibbon(SettingsApplier applier, IShell shell)
    {
        _applier = applier;
        _shell = shell;
        applier.ApplyFont();
    }

    public IEnumerable<RibbonItem> GetItems()
    {
        yield return new RibbonItem(RibbonTabs.Service, "Программа", "Настройки", SymbolRegular.Settings24,
            new ShellCommand(Open))
        {
            Id = "service.settings", ToolTip = "Шрифт, папки, автосохранение, размеры в картах, предприятие, КОМПАС",
        };
    }

    private void Open() =>
        _shell.ShowToolTab("settings", "Настройки", () => new SettingsView(new SettingsViewModel(_applier.Settings, _applier.Apply)));
}
