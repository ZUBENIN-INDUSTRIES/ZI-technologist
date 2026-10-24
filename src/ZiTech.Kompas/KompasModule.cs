using Microsoft.Extensions.DependencyInjection;
using ZiTech.Storage;

namespace ZiTech.Kompas;

/// <summary>Регистрация модуля ZiTech.Kompas в DI. Вызывается из App (<c>App.ConfigureServices</c>).</summary>
public static class KompasModule
{
    /// <summary>
    /// КОМПАС-3D: <see cref="IKompasBridge"/> — <see cref="KompasBridge"/>, если КОМПАС установлен (или в настройках
    /// задан путь к нему, <see cref="AppSettings.KompasPath"/>), иначе <see cref="NullKompasBridge"/>.
    /// </summary>
    public static IServiceCollection AddKompas(this IServiceCollection services)
    {
        services.AddSingleton<IKompasBridge>(sp =>
        {
            var settings = sp.GetService<AppSettings>();
            var bridge = new KompasBridge(() => settings?.KompasPath);
            if (bridge.IsAvailable) return bridge;
            bridge.Dispose();
            return new NullKompasBridge();
        });
        return services;
    }
}
