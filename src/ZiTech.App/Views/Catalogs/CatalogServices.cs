using System.Windows.Controls;
using Microsoft.Extensions.DependencyInjection;
using ZiTech.App.Shell;
using ZiTech.Catalogs;

namespace ZiTech.App.Views.Catalogs;

/// <summary>
/// Выбор записи справочника (окно с поиском, F2 или кнопка «…» в поле) и «Добавить в справочник».
/// Регистрируется в DI; вызывать из UI-потока.
/// </summary>
public interface ICatalogPicker
{
    /// <summary>Окно выбора. <paramref name="initialSearch"/> — начальный текст поиска. null — пользователь отказался.</summary>
    CatalogItem? Pick(CatalogKind kind, string? initialSearch = null);

    /// <summary>
    /// Добавить запись в справочник из карточки ТП. <paramref name="fields"/>: «Code», «Name» и ключи полей вида
    /// (<see cref="CatalogSchema.Fields"/>). Пустое «Name» — null и сообщение. Такая же запись (вид, код, наименование)
    /// уже есть — возвращается она, дубль не создаётся. Результат пишется в «Сообщения».
    /// </summary>
    CatalogItem? AddFrom(CatalogKind kind, IReadOnlyDictionary<string, string> fields);
}

internal sealed class CatalogPicker(ICatalogStore store, IServiceProvider services) : ICatalogPicker
{
    public CatalogItem? Pick(CatalogKind kind, string? initialSearch = null) =>
        CatalogPickerWindow.Show(System.Windows.Application.Current?.MainWindow, store, kind, initialSearch, services.GetService<IStandardCatalog>());

    public CatalogItem? AddFrom(CatalogKind kind, IReadOnlyDictionary<string, string> fields)
    {
        var shell = services.GetService<IShell>();
        string Get(string key) => fields.TryGetValue(key, out var v) ? (v ?? "").Trim() : "";
        var name = Get("Name");
        if (name.Length == 0)
        {
            shell?.Log($"В справочник «{CatalogSchema.Title(kind)}» не добавлено: пустое наименование.", MessageSeverity.Warning);
            return null;
        }
        var code = Get("Code");
        var existing = store.Search(kind, name, 1000)
            .FirstOrDefault(i => string.Equals(i.Name, name, StringComparison.CurrentCultureIgnoreCase)
                                 && string.Equals(i.Code, code, StringComparison.CurrentCultureIgnoreCase));
        if (existing is not null)
        {
            shell?.Log($"«{name}» уже есть в справочнике «{CatalogSchema.Title(kind)}».");
            return existing;
        }
        var data = CatalogSchema.Fields(kind)
            .Where(f => Get(f.Key).Length > 0)
            .ToDictionary(f => f.Key, f => Get(f.Key));
        var saved = store.Save(new CatalogItem(0, kind, null, code, name, data));
        shell?.Log($"«{name}» добавлено в справочник «{CatalogSchema.Title(kind)}».");
        return saved;
    }
}
