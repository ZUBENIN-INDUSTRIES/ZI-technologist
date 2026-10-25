using System.Text;

namespace ZiTech.Catalogs;

/// <summary>
/// Сравнение и ранжирование текста справочников: без учёта регистра (в том числе кириллицы) и «ё/е».
/// Не зависит от культуры ОС: одинаково на любой машине и в тестах.
/// </summary>
public static class CatalogText
{
    /// <summary>Нижний регистр (инвариант), «ё» → «е», пробельные символы схлопнуты в один пробел, края обрезаны.</summary>
    public static string Normalize(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        var sb = new StringBuilder(s.Length);
        var space = false;
        foreach (var ch in s)
        {
            if (char.IsWhiteSpace(ch))
            {
                space = sb.Length > 0;
                continue;
            }
            if (space) { sb.Append(' '); space = false; }
            var c = char.ToLowerInvariant(ch);
            sb.Append(c == 'ё' ? 'е' : c);
        }
        return sb.ToString();
    }

    /// <summary>
    /// Насколько запись подходит к запросу: &lt;0 — не подходит; 0 — название начинается с запроса; 1 — с запроса начинается
    /// другое слово названия; 2 — код начинается с запроса; 3 — запрос входит в название или код. Пустой запрос — 0.
    /// </summary>
    public static int Rank(string query, string? code, string name)
    {
        var q = Normalize(query);
        if (q.Length == 0) return 0;
        var n = Normalize(name);
        var c = Normalize(code ?? "");
        if (n.StartsWith(q, StringComparison.Ordinal)) return 0;
        for (var i = 1; i < n.Length; i++)
            if (!char.IsLetterOrDigit(n[i - 1]) && char.IsLetterOrDigit(n[i]) && string.CompareOrdinal(n, i, q, 0, q.Length) == 0)
                return 1;
        if (c.StartsWith(q, StringComparison.Ordinal)) return 2;
        if (n.Contains(q, StringComparison.Ordinal) || c.Contains(q, StringComparison.Ordinal)) return 3;
        return -1;
    }

    /// <summary>
    /// Сравнение для сортировки и поиска групп: по <see cref="Normalize"/> порядком кодов символов
    /// (цифры, латиница, затем кириллица по алфавиту; «ё» вместе с «е»). «Ж» и «ж» равны.
    /// </summary>
    public static readonly StringComparer Comparer = new NormalizedComparer();

    private sealed class NormalizedComparer : StringComparer
    {
        public override int Compare(string? x, string? y)
        {
            if (ReferenceEquals(x, y)) return 0;
            if (x is null) return -1;
            if (y is null) return 1;
            return string.CompareOrdinal(Normalize(x), Normalize(y));
        }

        public override bool Equals(string? x, string? y) => Compare(x, y) == 0;

        public override int GetHashCode(string obj) => string.GetHashCode(Normalize(obj), StringComparison.Ordinal);
    }
}
