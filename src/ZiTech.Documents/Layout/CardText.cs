using System.Globalization;
using System.Text;

namespace ZiTech.Documents;

/// <summary>Текст карт: измерение шрифтом карт, перенос по словам, нормализация символов.</summary>
public static class CardText
{
    /// <summary>Ширина строки, мм (шрифт карт, курсив, со сжатием).</summary>
    public static double WidthMm(string text, string family, double sizePt, double condense = 1.0) =>
        TextMeasurer.WidthMm(Normalize(text), family, sizePt, condense);

    /// <summary>
    /// Перенос по словам в строки не шире <paramref name="widthMm"/>. Явные переводы строк сохраняются;
    /// слово длиннее строки режется по символам. Пустой текст — пустой список.
    /// </summary>
    public static List<string> Wrap(string text, double widthMm, string family, double sizePt, double condense = 1.0)
    {
        var result = new List<string>();
        text = Normalize(text);
        if (string.IsNullOrWhiteSpace(text)) return result;
        foreach (var para in text.Replace("\r\n", "\n").Split('\n'))
        {
            var words = para.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var line = new StringBuilder();
            foreach (var word in words)
            {
                var candidate = line.Length == 0 ? word : line + " " + word;
                if (WidthMm(candidate, family, sizePt, condense) <= widthMm)
                {
                    line.Clear().Append(candidate);
                    continue;
                }
                if (line.Length > 0)
                {
                    result.Add(line.ToString());
                    line.Clear();
                }
                // Слово не помещается и в пустую строку — режем по символам.
                var rest = word;
                while (WidthMm(rest, family, sizePt, condense) > widthMm && rest.Length > 1)
                {
                    var n = rest.Length - 1;
                    while (n > 1 && WidthMm(rest[..n], family, sizePt, condense) > widthMm) n--;
                    // Пару отклонений столбиком не разрываем.
                    var safe = ZiTech.Core.Text.StackedText.SafeCut(rest, n);
                    n = safe > 0 ? safe : Math.Min(rest.Length, rest.IndexOf(ZiTech.Core.Text.StackedText.Close) + 1);
                    if (n >= rest.Length) break;
                    result.Add(rest[..n]);
                    rest = rest[n..];
                }
                line.Append(rest);
            }
            if (line.Length > 0) result.Add(line.ToString());
        }
        return result;
    }

    /// <summary>
    /// Символы для карт: знаки из частного шрифта Timeline (SDISymbols) — в Unicode (⌀ U+2300, ±),
    /// «Ø» в значении диаметра остаётся как есть; табуляции — пробелы.
    /// </summary>
    public static string Normalize(string? s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        return s.Replace('', '⌀').Replace('', '±').Replace('\t', ' ');
    }

    /// <summary>Число для граф карт: до трёх знаков после запятой, десятичная запятая; null — пусто.</summary>
    public static string Num(double? v) =>
        v is { } d ? d.ToString("0.###", CultureInfo.InvariantCulture).Replace('.', ',') : "";
}
