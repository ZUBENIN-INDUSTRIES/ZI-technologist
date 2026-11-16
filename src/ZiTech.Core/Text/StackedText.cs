using System.Text;

namespace ZiTech.Core.Text;

/// <summary>Кусок строки: обычный текст или пара отклонений столбиком (верхнее — верхним индексом, нижнее — нижним).</summary>
public readonly record struct TextPiece(string Text, string? Upper, string? Lower)
{
    public bool IsStack => Upper is not null || Lower is not null;
}

/// <summary>
/// Отклонения размера «как на чертеже» (ЕСКД): столбиком, а не через «/». В строке карты пара кодируется знаками
/// частной области Unicode — <see cref="Open"/> верхнее <see cref="Separator"/> нижнее <see cref="Close"/>; измерение,
/// перенос, PDF, предпросмотр и XLSX разбирают их через <see cref="Split"/>. Включается
/// <see cref="TextRenderOptions.StackedDeviations"/>; в чисто текстовых местах (дерево, поиск) пара пишется «+a/−b».
/// </summary>
public static class StackedText
{
    public const char Open = '';
    public const char Separator = '';
    public const char Close = '';

    /// <summary>Пара столбиком; пустая часть — отклонение, равное нулю (по ГОСТ 2.307 не пишется, место остаётся).</summary>
    public static string Make(string upper, string lower) => $"{Open}{upper}{Separator}{lower}{Close}";

    public static bool HasStack(string? s) => s is not null && s.IndexOf(Open) >= 0;

    /// <summary>Куски строки по порядку; незакрытая пара читается обычным текстом.</summary>
    public static IReadOnlyList<TextPiece> Split(string? s)
    {
        var result = new List<TextPiece>();
        if (string.IsNullOrEmpty(s)) return result;
        var at = 0;
        while (at < s.Length)
        {
            var open = s.IndexOf(Open, at);
            var sep = open < 0 ? -1 : s.IndexOf(Separator, open + 1);
            var close = sep < 0 ? -1 : s.IndexOf(Close, sep + 1);
            if (open < 0 || close < 0)
            {
                result.Add(new TextPiece(s[at..], null, null));
                break;
            }
            if (open > at) result.Add(new TextPiece(s[at..open], null, null));
            result.Add(new TextPiece("", s[(open + 1)..sep], s[(sep + 1)..close]));
            at = close + 1;
        }
        return result;
    }

    /// <summary>Строка без разметки: пара — «+a/−b» (одна часть — без «/»).</summary>
    public static string Flatten(string? s)
    {
        if (!HasStack(s)) return s ?? "";
        var sb = new StringBuilder();
        foreach (var p in Split(s))
        {
            if (!p.IsStack) { sb.Append(p.Text); continue; }
            var u = p.Upper ?? "";
            var l = p.Lower ?? "";
            sb.Append(u.Length > 0 && l.Length > 0 ? u + "/" + l : u + l);
        }
        return sb.ToString();
    }

    /// <summary>Сдвинуть позицию разреза <paramref name="cut"/> влево, если она внутри пары (пару не разрывать).</summary>
    public static int SafeCut(string s, int cut)
    {
        var open = s.LastIndexOf(Open, Math.Max(0, cut - 1));
        if (open < 0) return cut;
        var close = s.IndexOf(Close, open);
        return close >= cut ? open : cut;
    }
}
