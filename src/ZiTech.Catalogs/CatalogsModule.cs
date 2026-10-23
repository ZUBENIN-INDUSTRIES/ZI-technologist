using Microsoft.Extensions.DependencyInjection;

namespace ZiTech.Catalogs;

/// <summary>Регистрация модуля ZiTech.Catalogs в DI. Вызывается из App (<c>App.ConfigureServices</c>).</summary>
public static class CatalogsModule
{
    /// <summary>Справочники: ICatalogStore и т. п.</summary>
    public static IServiceCollection AddCatalogs(this IServiceCollection services)
    {
        // Сервисы модуля регистрируются здесь (таск модуля).
        return services;
    }
}
