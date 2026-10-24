using System.Globalization;
using System.Text.RegularExpressions;

namespace ZiTech.Kompas;

/// <summary>Материал, разобранный на части для строки материала ТП.</summary>
/// <param name="Profile">Сортамент из числителя дроби («Круг 20 ГОСТ 2590-2006»), пусто — нет.</param>
/// <param name="Name">Наименование («Сталь»).</param>
/// <param name="Grade">Марка («45»).</param>
/// <param name="Standard">Стандарт на материал («ГОСТ 1050-2013»).</param>
public sealed record KompasMaterial(string Profile, string Name, string Grade, string Standard);

/// <summary>Разбор текстов КОМПАС: графы штампа, материал (в том числе дробью), масса.</summary>
public static partial class KompasText
{
    /// <summary>
    /// Текст графы без служебной разметки КОМПАС: переводы строк → пробел, дробь «$dчислитель;знаменатель$» →
    /// «числитель / знаменатель», лишние пробелы убраны.
    /// </summary>
    public static string Clean(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "";
        var s = FractionRx().Replace(raw, m => $"{m.Groups[1].Value.Trim()} / {m.Groups[2].Value.Trim()}");
        s = s.Replace("\r", " ").Replace("\n", " ").Replace("\t", " ");
        return SpacesRx().Replace(s, " ").Trim();
    }

    /// <summary>
    /// Материал КОМПАС → части. Дробь «$dКруг 20 ГОСТ 2590-2006;Сталь 45 ГОСТ 1050-2013$» (сортамент над материалом)
    /// и материал одной строкой «Сталь 45 ГОСТ 1050-2013». Первое слово из одних букв — наименование, остальное — марка.
    /// </summary>
    public static KompasMaterial ParseMaterial(string? raw)
    {
        var profile = "";
        var text = raw ?? "";
        var m = FractionRx().Match(text);
        if (m.Success)
        {
            profile = Clean(m.Groups[1].Value);
            text = m.Groups[2].Value;
        }
        text = Clean(text);
        if (text.Length == 0) return new KompasMaterial(profile, "", "", "");

        var standard = "";
        var st = StandardRx().Match(text);
        if (st.Success && st.Index > 0)
        {
            standard = text[st.Index..].Trim();
            text = text[..st.Index].Trim();
        }

        var name = text;
        var grade = "";
        var space = text.IndexOf(' ');
        if (space > 0 && text[..space].All(char.IsLetter))
        {
            name = text[..space];
            grade = text[(space + 1)..].Trim();
        }
        return new KompasMaterial(profile, name, grade, standard);
    }

    /// <summary>Масса из графы штампа («0,42», «1.5 кг», «-») в кг; null — не число.</summary>
    public static double? ParseMass(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var m = NumberRx().Match(raw);
        if (!m.Success) return null;
        var v = double.Parse(m.Value.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture);
        if (raw.Contains("г", StringComparison.Ordinal) && !raw.Contains("кг", StringComparison.Ordinal)) v /= 1000;
        return v > 0 ? v : null;
    }

    /// <summary>Сравнение путей файлов без учёта регистра и разделителей.</summary>
    public static bool SamePath(string? a, string? b)
    {
        if (string.IsNullOrWhiteSpace(a) || string.IsNullOrWhiteSpace(b)) return false;
        try { return string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase); }
        catch (ArgumentException) { return false; }
    }

    [GeneratedRegex(@"\$d(.*?);(.*?)\$", RegexOptions.Singleline)]
    private static partial Regex FractionRx();

    [GeneratedRegex(@"\s+")]
    private static partial Regex SpacesRx();

    [GeneratedRegex(@"\b(ГОСТ|ОСТ|ТУ|СТО|DIN|ISO|EN|ASTM)\b", RegexOptions.CultureInvariant)]
    private static partial Regex StandardRx();

    [GeneratedRegex(@"\d+(?:[.,]\d+)?")]
    private static partial Regex NumberRx();
}
