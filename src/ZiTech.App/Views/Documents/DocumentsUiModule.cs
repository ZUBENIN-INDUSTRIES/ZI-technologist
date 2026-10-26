using Microsoft.Extensions.DependencyInjection;
using ZiTech.App.Shell;
using ZiTech.App.Views.Documents;

// Пространство имён ZiTech.App — чтобы App.ConfigureServices вызывал AddDocumentsUi() без правки блока using.
namespace ZiTech.App;

/// <summary>UI комплекта документов: вкладка «Комплект карт» на корне ТП, панель «Предпросмотр», «Сформировать» (Ctrl+P), «Предпросмотр» (F5).</summary>
public static class DocumentsUiModule
{
    public static IServiceCollection AddDocumentsUi(this IServiceCollection services)
    {
        services.AddSingleton<DocumentsController>();
        services.AddSingleton<PreviewHub>();
        services.AddSingleton<IEditorTabProvider, CardSetTabProvider>();
        services.AddSingleton<IRightPanelProvider, PreviewPanelProvider>();
        services.AddSingleton<IEditorTabProvider, PreviewTabProvider>();
        services.AddSingleton<IRibbonContributor, DocumentsRibbon>();
        return services;
    }
}
