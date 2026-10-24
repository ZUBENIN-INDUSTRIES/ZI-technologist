namespace ZiTech.Documents.Layout;

/// <summary>Ячейка строки таблицы: границы графы по X и текст (уже перенесённый, одна строка).</summary>
internal sealed record RowCell(double X1, double X2, string Text, HAlign Align = HAlign.Left);

/// <summary>Строка табличной части карты.</summary>
/// <param name="Symbol">Служебный символ (кириллица): А, Б, О, Т, Р, М, К или пусто.</param>
/// <param name="Ticks">X «тиков» — штрихов 2 мм вниз от верхней линии строки.</param>
internal sealed record CardRow(string Symbol, IReadOnlyList<RowCell> Cells, IReadOnlyList<double> Ticks, Guid? SourceId = null)
{
    /// <summary>Не отрывать от следующей строки (пара А/Б, продолжение текста).</summary>
    public bool KeepWithNext { get; init; }
    /// <summary>Начать с нового листа («операция с нового листа»).</summary>
    public bool BreakBefore { get; init; }

    public static CardRow Empty(IReadOnlyList<double> ticks) => new("", [], ticks);
}

/// <summary>Служебные символы строк (ГОСТ 3.1118, 3.1404) — кириллица.</summary>
internal static class RowSymbols
{
    public const string A = "А";       // операция
    public const string B = "Б";       // оборудование
    public const string K = "К";       // комплектующие
    public const string M = "М";       // материал
    public const string O = "О";       // содержание перехода
    public const string T = "Т";       // оснастка
    public const string R = "Р";       // режимы
}

/// <summary>Раскладка строк по листам.</summary>
internal static class RowPaginator
{
    /// <summary>
    /// Строки по листам: на первом <paramref name="firstCap"/> строк, на следующих <paramref name="nextCap"/>.
    /// Группы <see cref="CardRow.KeepWithNext"/> не разрываются, если помещаются на чистый лист.
    /// Всегда хотя бы один лист.
    /// </summary>
    public static List<List<CardRow>> Paginate(IReadOnlyList<CardRow> rows, int firstCap, int nextCap)
    {
        var pages = new List<List<CardRow>> { new() };
        int Cap(int pageIndex) => pageIndex == 0 ? firstCap : nextCap;

        void Add(CardRow r)
        {
            if (pages[^1].Count >= Cap(pages.Count - 1)) pages.Add([]);
            pages[^1].Add(r);
        }

        var i = 0;
        while (i < rows.Count)
        {
            var end = i;
            while (end < rows.Count - 1 && rows[end].KeepWithNext) end++;
            var count = end - i + 1;
            var cur = pages[^1];
            if (rows[i].BreakBefore && cur.Count > 0)
                pages.Add(cur = []);
            var remaining = Cap(pages.Count - 1) - cur.Count;
            if (count > remaining && cur.Count > 0 && count <= nextCap)
                pages.Add([]);
            for (var k = i; k <= end; k++) Add(rows[k]);
            i = end + 1;
        }
        return pages;
    }
}
