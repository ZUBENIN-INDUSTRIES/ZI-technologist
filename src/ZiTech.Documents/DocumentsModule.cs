using Microsoft.Extensions.DependencyInjection;

namespace ZiTech.Documents;

/// <summary>Регистрация модуля ZiTech.Documents в DI. Вызывается из App (<c>App.ConfigureServices</c>).</summary>
public static class DocumentsModule
{
    /// <summary>Карты ГОСТ: формы, DocumentSetBuilder, PDF/XLSX.</summary>
    public static IServiceCollection AddDocuments(this IServiceCollection services)
    {
        // Сервисы модуля регистрируются здесь (таск модуля).
        return services;
    }
}
