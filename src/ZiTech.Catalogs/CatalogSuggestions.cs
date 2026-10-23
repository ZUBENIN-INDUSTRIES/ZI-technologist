namespace ZiTech.Catalogs;

/// <summary>Подсказки для автодополнения: наименования из справочника плюс значения, уже встречающиеся в ТП.</summary>
public static class CatalogSuggestions
{
    /// <summary>
    /// Совпадающие по началу идут первыми (сначала из ТП в их порядке, затем из справочника), затем содержащие текст.
    /// Дубликаты без учёта регистра убираются. Пустой текст — пустой список.
    /// </summary>
    public static IReadOnlyList<string> Suggest(ICatalogStore s, CatalogKind k, string text, IEnumerable<string>? extra = null, int limit = 10)
    {
        var needle = (text ?? "").Trim();
        if (needle.Length == 0) return [];
        var cmp = StringComparison.CurrentCultureIgnoreCase;

        var catalog = s.Search(k, needle, Math.Max(limit * 3, 30)).Select(i => i.Name);
        var all = (extra ?? []).Where(v => !string.IsNullOrWhiteSpace(v)).Select(v => v.Trim()).Concat(catalog)
            .Where(v => v.Contains(needle, cmp))
            .Distinct(StringComparer.CurrentCultureIgnoreCase)
            .ToList();
        return all.Where(v => v.StartsWith(needle, cmp)).Concat(all.Where(v => !v.StartsWith(needle, cmp))).Take(limit).ToList();
    }
}
