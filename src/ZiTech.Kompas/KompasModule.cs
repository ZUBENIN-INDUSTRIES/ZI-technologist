using Microsoft.Extensions.DependencyInjection;

namespace ZiTech.Kompas;

/// <summary>Регистрация модуля ZiTech.Kompas в DI. Вызывается из App (<c>App.ConfigureServices</c>).</summary>
public static class KompasModule
{
    /// <summary>КОМПАС-3D: <see cref="IKompasBridge"/> — <see cref="KompasBridge"/>, если КОМПАС установлен, иначе <see cref="NullKompasBridge"/>.</summary>
    public static IServiceCollection AddKompas(this IServiceCollection services)
    {
        services.AddSingleton<IKompasBridge>(_ =>
        {
            var bridge = new KompasBridge();
            if (bridge.IsAvailable) return bridge;
            bridge.Dispose();
            return new NullKompasBridge();
        });
        return services;
    }
}
