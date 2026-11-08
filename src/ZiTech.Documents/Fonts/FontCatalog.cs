using PdfSharp.Drawing;
using PdfSharp.Fonts;

namespace ZiTech.Documents;

/// <summary>Шрифты Windows (C:\Windows\Fonts и шрифты пользователя), найденные по имени семейства.</summary>
internal static class FontCatalog
{
    private static readonly object Sync = new();
    private static readonly Dictionary<string, List<FontFile>> Faces = new(StringComparer.OrdinalIgnoreCase);
    private static bool _scanned;

    /// <summary>Файлы известных семейств — чтобы не сканировать всю папку шрифтов ради них.</summary>
    private static readonly Dictionary<string, string[]> KnownFiles = new(StringComparer.OrdinalIgnoreCase)
    {
        ["GOST type B"] = ["GOST_B.TTF"],
        ["GOST type A"] = ["GOST_A.TTF"],
        ["Arial"] = ["arial.ttf", "ariali.ttf", "arialbd.ttf", "arialbi.ttf"],
        ["Segoe UI Symbol"] = ["seguisym.ttf"],
        ["Segoe UI"] = ["segoeui.ttf", "segoeuii.ttf"],
    };

    private static IEnumerable<string> FontDirs()
    {
        var sys = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
        if (string.IsNullOrEmpty(sys))
            sys = Path.Combine(Environment.GetEnvironmentVariable("WINDIR") ?? @"C:\Windows", "Fonts");
        yield return sys;
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (!string.IsNullOrEmpty(local)) yield return Path.Combine(local, "Microsoft", "Windows", "Fonts");
    }

    /// <summary>Начертания семейства; нет такого — пустой список.</summary>
    public static IReadOnlyList<FontFile> Get(string family)
    {
        lock (Sync)
        {
            if (Faces.TryGetValue(family, out var list) && list.Count > 0) return list;
            if (KnownFiles.TryGetValue(family, out var files))
            {
                foreach (var dir in FontDirs())
                    foreach (var f in files)
                    {
                        var path = Path.Combine(dir, f);
                        if (File.Exists(path) && FontFile.TryRead(path) is { } ff) Register(ff);
                    }
                if (Faces.TryGetValue(family, out list) && list.Count > 0) return list;
            }
            if (!_scanned)
            {
                _scanned = true;
                foreach (var dir in FontDirs())
                {
                    if (!Directory.Exists(dir)) continue;
                    foreach (var path in Directory.EnumerateFiles(dir, "*.ttf"))
                        if (FontFile.TryRead(path) is { } ff) Register(ff);
                }
            }
            return Faces.TryGetValue(family, out list) ? list : [];
        }
    }

    public static bool IsInstalled(string family) => Get(family).Count > 0;

    private static void Register(FontFile ff)
    {
        foreach (var fam in ff.Families)
        {
            if (!Faces.TryGetValue(fam, out var list)) Faces[fam] = list = [];
            if (!list.Any(x => string.Equals(x.Path, ff.Path, StringComparison.OrdinalIgnoreCase))) list.Add(ff);
        }
    }

    /// <summary>Лучшее начертание семейства для заданного стиля.</summary>
    public static FontFile? Pick(string family, bool bold, bool italic)
    {
        var faces = Get(family);
        return faces.FirstOrDefault(f => f.Bold == bold && f.Italic == italic)
            ?? faces.FirstOrDefault(f => f.Italic == italic)
            ?? faces.FirstOrDefault(f => !f.Bold && !f.Italic)
            ?? faces.FirstOrDefault();
    }
}

/// <summary>Выбор шрифта карт.</summary>
public static class CardFonts
{
    /// <summary>Шрифт ГОСТ 2.304 тип А (ставится с КОМПАС-3D) — шрифт карт по умолчанию.</summary>
    public const string GostTypeA = "GOST type A";
    /// <summary>Шрифт ГОСТ 2.304 тип Б (ставится с КОМПАС-3D) — если типа А нет.</summary>
    public const string GostTypeB = "GOST type B";
    /// <summary>Запасной шрифт, если шрифтов ГОСТ нет.</summary>
    public const string FallbackFamily = "Arial";
    /// <summary>Сжатие Arial Italic, чтобы ширина строки была близка к шрифту ГОСТ.</summary>
    public const double ArialCondense = 0.8;

    /// <summary>Семейства для символов, которых нет в основном шрифте (−, ′, ≤ …).</summary>
    internal static readonly string[] GlyphFallbacks = [FallbackFamily, "Segoe UI Symbol", "Segoe UI"];

    /// <summary>Шрифты с наклоном «по рисунку»: курсив для них не имитируется.</summary>
    internal static readonly HashSet<string> ObliqueByDesign = new(StringComparer.OrdinalIgnoreCase) { "GOST type B", "GOST type A" };

    /// <summary>
    /// Семейство и сжатие: шрифт из настроек, если он установлен; иначе «GOST type A», если установлен;
    /// иначе «GOST type B»; иначе Arial Italic со сжатием <see cref="ArialCondense"/>.
    /// </summary>
    public static (string Family, double Condense) Choose(string? preferred)
    {
        if (!string.IsNullOrWhiteSpace(preferred) && FontCatalog.IsInstalled(preferred.Trim()))
            return (preferred.Trim(), CondenseFor(preferred.Trim()));
        if (FontCatalog.IsInstalled(GostTypeA)) return (GostTypeA, 1.0);
        if (FontCatalog.IsInstalled(GostTypeB)) return (GostTypeB, 1.0);
        return (FallbackFamily, ArialCondense);
    }

    /// <summary>Установлен ли шрифт в Windows.</summary>
    public static bool IsInstalled(string family) => FontCatalog.IsInstalled(family);

    /// <summary>
    /// Куски строки и семейство для каждого: знаки, которых в шрифте карт нет (или на их месте нарисовано другое,
    /// как «Ч» вместо «×» в GOST type B), берутся из запасных шрифтов. Один разбор для PDF и предпросмотра.
    /// </summary>
    public static IReadOnlyList<(string Text, string Family)> Runs(string text, string family) => TextMeasurer.Runs(text, family);

    private static double CondenseFor(string family) =>
        string.Equals(family, FallbackFamily, StringComparison.OrdinalIgnoreCase) ? ArialCondense : 1.0;
}

/// <summary>Шрифты для PDFsharp — прямо из файлов Windows (встраиваются в PDF).</summary>
internal sealed class CardFontResolver : IFontResolver
{
    private static readonly object Sync = new();
    private static readonly Dictionary<string, byte[]> Cache = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Подключить резолвер к PDFsharp (один раз на процесс).</summary>
    public static void EnsureInstalled()
    {
        lock (Sync)
        {
            if (GlobalFontSettings.FontResolver is CardFontResolver) return;
            try { GlobalFontSettings.FontResolver = new CardFontResolver(); }
            catch (InvalidOperationException) { /* резолвер уже задан приложением — работаем с ним */ }
        }
    }

    public FontResolverInfo? ResolveTypeface(string familyName, bool isBold, bool isItalic)
    {
        var face = FontCatalog.Pick(familyName, isBold, isItalic) ?? FontCatalog.Pick(CardFonts.FallbackFamily, isBold, isItalic);
        if (face == null) return null;
        var oblique = face.Families.Any(CardFonts.ObliqueByDesign.Contains);
        var simItalic = isItalic && !face.Italic && !oblique;
        var simBold = isBold && !face.Bold;
        return new FontResolverInfo(face.Path, simBold, simItalic);
    }

    public byte[]? GetFont(string faceName)
    {
        lock (Sync)
        {
            if (!Cache.TryGetValue(faceName, out var data)) Cache[faceName] = data = File.ReadAllBytes(faceName);
            return data;
        }
    }
}

/// <summary>Измерение строк тем же шрифтом, которым пишется PDF.</summary>
internal static class TextMeasurer
{
    private static readonly object Sync = new();
    private static XGraphics? _gfx;
    private static readonly Dictionary<(string, double, bool), XFont> Fonts = [];
    private const double PtToMm = 25.4 / 72.0;

    /// <summary>Куски строки и шрифт для каждого: символы, которых нет в основном шрифте, берутся из запасных.</summary>
    public static IReadOnlyList<(string Text, string Family)> Runs(string text, string family)
    {
        var result = new List<(string, string)>();
        if (string.IsNullOrEmpty(text)) return result;
        var main = FontCatalog.Pick(family, false, true);
        var sb = new System.Text.StringBuilder();
        string? current = null;
        foreach (var rune in text.EnumerateRunes())
        {
            var fam = family;
            if (main != null && rune.Value > 0x20 && !main.Has(rune.Value))
            {
                foreach (var fb in CardFonts.GlyphFallbacks)
                    if (FontCatalog.Pick(fb, false, false) is { } f && f.Has(rune.Value)) { fam = fb; break; }
            }
            if (current != null && fam != current)
            {
                result.Add((sb.ToString(), current));
                sb.Clear();
            }
            current = fam;
            sb.Append(rune.ToString());
        }
        if (current != null) result.Add((sb.ToString(), current));
        return result;
    }

    /// <summary>Ширина строки, мм, с учётом сжатия.</summary>
    public static double WidthMm(string text, string family, double sizePt, double condense, bool italic = true)
    {
        if (string.IsNullOrEmpty(text)) return 0;
        lock (Sync)
        {
            CardFontResolver.EnsureInstalled();
            _gfx ??= XGraphics.CreateMeasureContext(new XSize(2000, 2000), XGraphicsUnit.Point, XPageDirection.Downwards);
            double w = 0;
            foreach (var (run, fam) in Runs(text, family))
                w += _gfx.MeasureString(run, Font(fam, sizePt, italic)).Width;
            return w * PtToMm * condense;
        }
    }

    /// <summary>Шрифт PDFsharp (курсив) для семейства и кегля.</summary>
    public static XFont Font(string family, double sizePt, bool italic = true)
    {
        lock (Sync)
        {
            CardFontResolver.EnsureInstalled();
            if (!Fonts.TryGetValue((family, sizePt, italic), out var f))
                Fonts[(family, sizePt, italic)] = f = new XFont(family, sizePt, italic ? XFontStyleEx.Italic : XFontStyleEx.Regular,
                    new XPdfFontOptions(PdfSharp.Pdf.PdfFontEncoding.Unicode));
            return f;
        }
    }
}
