namespace ZiTech.Core.Drawings;

/// <summary>
/// Спецзнаки в строках текста КОМПАС (<c>ITextLine.Str</c>): запись «@номер~». Размер фаски «2×45°» приходит как
/// «2@4~45@1~». Неизвестный номер остаётся как есть.
/// </summary>
public static class KompasSymbols
{
    private static readonly (string Code, string Text)[] Map =
    [
        ("@1~", "°"),
        ("@4~", "×"),
    ];

    /// <summary>Строка с раскрытыми спецзнаками (и знаком Ø из шрифта Symbol, U+F0C7); null — пустая строка.</summary>
    public static string Expand(string? s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        if (s.Contains('@')) foreach (var (code, text) in Map) s = s.Replace(code, text);
        return s.Replace('', 'Ø');
    }
}
