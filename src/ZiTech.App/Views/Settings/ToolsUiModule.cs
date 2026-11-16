using Microsoft.Extensions.DependencyInjection;
using Wpf.Ui.Controls;
using ZiTech.App.Shell;
using ZiTech.App.UI.Effects;
using ZiTech.App.ViewModels;
using ZiTech.App.Views.Check;
using ZiTech.App.Views.Search;
using ZiTech.App.Views.Settings;

// Пространство имён ZiTech.App — чтобы App.ConfigureServices вызывал AddToolsUi() без правки блока using.
namespace ZiTech.App;

/// <summary>Проверка ТП, поиск и замена, настройки (таск 11): панель, окно поиска, вкладка «Настройки» (кнопка «Сервис → Настройки»).</summary>
public static class ToolsUiModule
{
    public static IServiceCollection AddToolsUi(this IServiceCollection services)
    {
        services.AddSingleton<IBottomPanelProvider, CheckPanelProvider>();
        services.AddSingleton<SearchController>();
        services.AddSingleton<IRibbonContributor, SearchRibbon>();
        services.AddSingleton<SettingsApplier>();
        services.AddSingleton<SettingsRibbon>();
        services.AddSingleton<IRibbonContributor>(sp => sp.GetRequiredService<SettingsRibbon>());
        return services;
    }
}

/// <summary>«Сервис → Настройки», «Сервис → Тема» и вкладка «Настройки»; при создании применяет тему и размер шрифта из settings.json.</summary>
internal sealed class SettingsRibbon : IRibbonContributor
{
    private readonly SettingsApplier _applier;
    private readonly IShell _shell;

    public SettingsRibbon(SettingsApplier applier, IShell shell)
    {
        _applier = applier;
        _shell = shell;
        applier.ApplyAppearance();
    }

    public IEnumerable<RibbonItem> GetItems()
    {
        yield return new RibbonItem(RibbonTabs.Service, "Программа", "Настройки", SymbolRegular.Settings24, new ShellCommand(Open))
        {
            Id = "service.settings", Order = 5,
            ToolTip = "Тема, размер шрифта, папки, автосохранение, данные предприятия, карты и КОМПАС",
        };
        yield return new RibbonItem(RibbonTabs.Service, "Программа", "Тема", SymbolRegular.DarkTheme24,
            new ShellCommand(() => _applier.SetTheme(Theme.Current == UiTheme.Dark ? UiTheme.Light : UiTheme.Dark)))
        {
            Id = "service.theme", Order = 3, ToolTip = "Тёмная или светлая тема; меняется сразу и запоминается",
            MenuItems =
            [
                new RibbonItem(RibbonTabs.Service, "Программа", "Тёмная", SymbolRegular.WeatherMoon24,
                    new ShellCommand(() => _applier.SetTheme(UiTheme.Dark))) { Id = "service.theme.dark" },
                new RibbonItem(RibbonTabs.Service, "Программа", "Светлая", SymbolRegular.WeatherSunny24,
                    new ShellCommand(() => _applier.SetTheme(UiTheme.Light))) { Id = "service.theme.light" },
            ],
        };
    }

    /// <summary>Открыть вкладку «Настройки» (кнопка «Сервис → Настройки»).</summary>
    public void Open() =>
        _shell.ShowToolTab("settings", "Настройки", () => new SettingsView(new SettingsViewModel(_applier.Settings, _applier.Apply)));
}
