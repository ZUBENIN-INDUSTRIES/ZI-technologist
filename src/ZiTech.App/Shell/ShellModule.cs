using Microsoft.Extensions.DependencyInjection;
using ZiTech.App.Shell.BuiltIn;
using ZiTech.App.ViewModels;

namespace ZiTech.App.Shell;

/// <summary>
/// Регистрация оболочки и её встроенных частей. Вызывается в <c>App.ConfigureServices</c> ДО модулей UI,
/// чтобы модуль мог заменить встроенного провайдера своим с тем же Id.
/// </summary>
/// <remarks>
/// Как модуль UI подключает себя (пример для таска «Навигатор»):
/// <code>
/// public static class NavigatorModule
/// {
///     public static IServiceCollection AddNavigator(this IServiceCollection s)
///     {
///         s.AddSingleton&lt;INavigatorProvider, ProcessTreeProvider&gt;();
///         s.AddSingleton&lt;IRibbonContributor, ProcessRibbon&gt;();
///         return s;
///     }
/// }
/// // App.ConfigureServices: services.AddNavigator();   ← единственная строка в общем файле
/// </code>
/// Точки расширения окна: <see cref="IRibbonContributor"/>, <see cref="IRibbonContextContributor"/>, <see cref="ISidebarItemProvider"/>,
/// <see cref="INavigatorProvider"/>, <see cref="IEditorTabProvider"/>, <see cref="IBottomPanelProvider"/>, <see cref="IRightPanelProvider"/>,
/// <see cref="IStatusBarItemProvider"/>.
/// </remarks>
public static class ShellModule
{
    public static IServiceCollection AddShell(this IServiceCollection services)
    {
        services.AddSingleton<IDialogService, DialogService>();
        services.AddSingleton<MainViewModel>();
        services.AddSingleton<IShell>(sp => sp.GetRequiredService<MainViewModel>());
        services.AddSingleton<MainWindow>();
        services.AddSingleton<RibbonRegistry>();
        services.AddSingleton<ShellLayout>();

        services.AddSingleton<IRibbonContributor, FileRibbonContributor>();
        services.AddSingleton<IRibbonContributor, HomeRibbonContributor>();
        services.AddSingleton<IRibbonContextContributor, BuiltInContextTabs>();
        services.AddSingleton<IEditorTabProvider, ProcessInfoTabProvider>();
        services.AddSingleton<INavigatorProvider, SimpleNavigatorProvider>();
        services.AddSingleton<IBottomPanelProvider, MessagesPanelProvider>();
        services.AddSingleton<IStatusBarItemProvider, ProcessCountsStatusItem>();
        for (var i = 0; i < 6; i++)
        {
            var index = i;
            services.AddSingleton<ISidebarItemProvider>(sp => SidebarItems.Create(
                sp.GetRequiredService<ShellLayout>(), sp.GetRequiredService<RibbonRegistry>(), sp.GetService<IGlobalSearch>()).ElementAt(index));
        }
        return services;
    }
}
