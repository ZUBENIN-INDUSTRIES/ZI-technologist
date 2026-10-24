using Microsoft.Extensions.DependencyInjection;
using ZiTech.App.Shell;
using ZiTech.App.Views.Editors;

namespace ZiTech.App.Views.Navigator;

/// <summary>
/// Модуль «Навигатор и редакторы»: дерево ТП, лента «Техпроцесс», «Сервис → Автонумерация», редакторы корня,
/// операции, перехода (текст, оснащение), комментария и ТИ. Подключение: <c>services.AddNavigator()</c>.
/// </summary>
public static class NavigatorModule
{
    public static IServiceCollection AddNavigator(this IServiceCollection services)
    {
        services.AddSingleton<NodeClipboard>(_ => new NodeClipboard());
        services.AddSingleton<INavigatorProvider, ProcessNavigatorProvider>();
        services.AddSingleton<IRibbonContributor, ProcessRibbonContributor>();
        services.AddSingleton<IEditorTabProvider, ProcessEditorTabProvider>();
        services.AddSingleton<IEditorTabProvider, OperationEditorTabProvider>();
        services.AddSingleton<IEditorTabProvider>(_ => NodeTextTabProvider.ForStep());
        services.AddSingleton<IEditorTabProvider>(_ => NodeTextTabProvider.ForComment());
        services.AddSingleton<IEditorTabProvider>(_ => NodeTextTabProvider.ForInstruction());
        services.AddSingleton<IEditorTabProvider, StepToolingTabProvider>();
        return services;
    }
}
