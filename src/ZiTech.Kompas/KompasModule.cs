using Microsoft.Extensions.DependencyInjection;

namespace ZiTech.Kompas;

/// <summary>Регистрация модуля ZiTech.Kompas в DI. Вызывается из App (<c>App.ConfigureServices</c>).</summary>
public static class KompasModule
{
    /// <summary>КОМПАС-3D: IKompasBridge.</summary>
    public static IServiceCollection AddKompas(this IServiceCollection services)
    {
        // Сервисы модуля регистрируются здесь (таск модуля).
        return services;
    }
}
