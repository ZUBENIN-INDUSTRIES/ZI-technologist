using Microsoft.Extensions.DependencyInjection;

namespace ZiTech.Import.Timeline;

/// <summary>Регистрация модуля ZiTech.Import.Timeline в DI. Вызывается из App (<c>App.ConfigureServices</c>).</summary>
public static class TimelineImportModule
{
    /// <summary>Импорт .tdoc: регистрирует IProcessImporter.</summary>
    public static IServiceCollection AddTimelineImport(this IServiceCollection services)
    {
        // Сервисы модуля регистрируются здесь (таск модуля).
        return services;
    }
}
