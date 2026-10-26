using ZiTech.Catalogs;
using ZiTech.Storage;

namespace ZiTech.App.UI.Autocomplete;

/// <summary>
/// Последние значения полей без справочника (<see cref="IFieldHistory"/>): по ключу поля, свежие первыми, не больше
/// <see cref="Capacity"/>. Хранится в <see cref="AppSettings.Extra"/> под ключом <c>autocomplete.history.{поле}</c>.
/// </summary>
public sealed class FieldHistory(AppSettings settings) : IFieldHistory
{
    public const int Capacity = 50;
    public const string KeyPrefix = "autocomplete.history.";
    private const char Separator = '\u001F';

    public IReadOnlyList<string> Recent(string fieldKey) =>
        settings.Extra.TryGetValue(KeyPrefix + fieldKey, out var s) && !string.IsNullOrEmpty(s)
            ? s.Split(Separator, StringSplitOptions.RemoveEmptyEntries)
            : [];

    /// <summary>Запомнить значение (вперёд списка, без повторов без учёта регистра) и сохранить настройки.</summary>
    public void Remember(string fieldKey, string? value)
    {
        var v = (value ?? "").Trim().Replace(Separator, ' ');
        if (v.Length == 0 || v.Length > 200 || v.Contains('\n')) return;
        var key = CatalogText.Normalize(v);
        var list = Recent(fieldKey).Where(x => CatalogText.Normalize(x) != key).Prepend(v).Take(Capacity).ToList();
        settings.Extra[KeyPrefix + fieldKey] = string.Join(Separator, list);
        try { settings.Save(); }
        catch (Exception) { /* история — удобство; ошибка записи настроек не мешает вводу */ }
    }
}
