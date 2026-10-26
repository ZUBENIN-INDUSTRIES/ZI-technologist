using Microsoft.Extensions.DependencyInjection;
using ZiTech.App.UI.Autocomplete;
using ZiTech.Catalogs;

// Пространство имён ZiTech.App — чтобы App.ConfigureServices вызывал AddAutocomplete() без правки блока using.
namespace ZiTech.App;

/// <summary>Автодополнение: история значений, заполнение связанных полей. Подсказки даёт <see cref="ISuggestionService"/> (модуль справочников).</summary>
public static class AutocompleteModule
{
    public static IServiceCollection AddAutocomplete(this IServiceCollection services)
    {
        services.AddSingleton<FieldHistory>();
        services.AddSingleton<IFieldHistory>(sp => sp.GetRequiredService<FieldHistory>());
        services.AddSingleton<ISuggestionApplier, OperationApplier>();
        services.AddSingleton<ISuggestionApplier, EquipmentApplier>();
        services.AddSingleton<ISuggestionApplier, WorkerApplier>();
        services.AddSingleton<ISuggestionApplier, ToolingApplier>();
        services.AddSingleton<ISuggestionApplier, MaterialApplier>();
        return services;
    }
}
