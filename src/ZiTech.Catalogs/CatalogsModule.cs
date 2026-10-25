using Microsoft.Extensions.DependencyInjection;

namespace ZiTech.Catalogs;

/// <summary>Регистрация модуля ZiTech.Catalogs в DI. Вызывается из App (<c>App.ConfigureServices</c>).</summary>
public static class CatalogsModule
{
    /// <summary>
    /// Справочники: свои (<see cref="ICatalogStore"/>, SQLite), стандартный слой (<see cref="IStandardCatalog"/>, встроенный),
    /// подсказки (<see cref="ISuggestionService"/>; <see cref="IFieldHistory"/> — необязательно, регистрирует App) и советник
    /// (<see cref="INextOperationAdvisor"/>).
    /// </summary>
    public static IServiceCollection AddCatalogs(this IServiceCollection services, string? dbPath = null)
    {
        // База создаётся лениво — при первом обращении, пустой.
        services.AddSingleton<ICatalogStore>(_ => new SqliteCatalogStore(dbPath ?? SqliteCatalogStore.DefaultPath));
        // Стандартные наборы читаются из ресурсов лениво, при первом поиске.
        services.AddSingleton<IStandardCatalog>(_ => new EmbeddedStandardCatalog());
        services.AddSingleton<INextOperationAdvisor>(sp => new NextOperationAdvisor(sp.GetRequiredService<IStandardCatalog>()));
        services.AddSingleton<ISuggestionService>(sp => new SuggestionService(
            sp.GetRequiredService<ICatalogStore>(), sp.GetRequiredService<IStandardCatalog>(),
            sp.GetRequiredService<INextOperationAdvisor>(), sp.GetService<IFieldHistory>()));
        return services;
    }
}
