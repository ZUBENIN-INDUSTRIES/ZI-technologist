using Microsoft.Extensions.DependencyInjection;

namespace ZiTech.Storage;

/// <summary>Регистрация модуля Storage в DI (вызывается из App).</summary>
public static class StorageModule
{
    /// <summary>
    /// <see cref="AppSettings"/> (загружены из <paramref name="settingsPath"/> или %AppData%), <see cref="RecentFiles"/>,
    /// <see cref="AutosaveService"/> — одиночки.
    /// </summary>
    public static IServiceCollection AddStorage(this IServiceCollection services, string? settingsPath = null)
    {
        services.AddSingleton(_ => AppSettings.Load(settingsPath));
        services.AddSingleton<RecentFiles>();
        services.AddSingleton(_ => new AutosaveService());
        return services;
    }
}
