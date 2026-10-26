using Microsoft.Extensions.DependencyInjection;
using ZiTech.App.Shell;
using ZiTech.App.Views.Attributes;

// Пространство имён ZiTech.App — чтобы App.ConfigureServices вызывал AddAttributes() без правки блока using.
namespace ZiTech.App;

/// <summary>
/// Вкладка «Атрибуты» (первая) для ТП, операции, перехода и ресурса. Подключение: <c>services.AddAttributes()</c>.
/// Свои источники атрибутов (материал, исходные данные) добавляются регистрацией <see cref="IAttributeSource"/>.
/// </summary>
public static class AttributesModule
{
    public static IServiceCollection AddAttributes(this IServiceCollection services)
    {
        services.AddSingleton<IAttributeSource, ProcessAttributeSource>();
        services.AddSingleton<IAttributeSource, OperationAttributeSource>();
        services.AddSingleton<IAttributeSource, StepAttributeSource>();
        services.AddSingleton<IAttributeSource, EquipmentAttributeSource>();
        services.AddSingleton<IAttributeSource, WorkerAttributeSource>();
        services.AddSingleton<IAttributeSource, ToolingAttributeSource>();
        services.AddSingleton<IEditorTabProvider, AttributesTabProvider>();
        // «Информация о ТП» (встроенная вкладка оболочки) заменена атрибутами: тот же Id, но не показывается.
        services.AddSingleton<IEditorTabProvider>(_ => new RetiredTab("process.info"));
        return services;
    }
}
