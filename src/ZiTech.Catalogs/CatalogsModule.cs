using Microsoft.Extensions.DependencyInjection;

namespace ZiTech.Catalogs;

/// <summary>Регистрация модуля ZiTech.Catalogs в DI. Вызывается из App (<c>App.ConfigureServices</c>).</summary>
public static class CatalogsModule
{
    /// <summary>Справочники: ICatalogStore и т. п.</summary>
    public static IServiceCollection AddCatalogs(this IServiceCollection services, string? dbPath = null)
    {
        // База создаётся лениво — при первом обращении, пустой.
        services.AddSingleton<ICatalogStore>(_ => new SqliteCatalogStore(dbPath ?? SqliteCatalogStore.DefaultPath));
        return services;
    }
}
