using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using PdfSharp.Pdf;
using PdfSharp.Pdf.Advanced;
using PdfSharp.Pdf.IO;
using ZiTech.Documents;

namespace ZiTech.Tests.Documents;

/// <summary>
/// Знаки в PDF при шрифтах карт «GOST type A» и «GOST type B». Шрифты в раскладке cp1251: на месте «×» (U+00D7) и «Ø» (U+00D8)
/// в нём нарисованы «Ч» и «Ш». Такие знаки должны уходить в запасной шрифт.
/// </summary>
public sealed class PdfSymbolTests
{
    private const string Sample = "M10×1,5 Ø45×205 ⌀20 ±0,1 30° ≤ ≥ − ′ ″ ≈";

    [Theory]
    [InlineData(CardFonts.GostTypeA)]
    [InlineData(CardFonts.GostTypeB)]
    public void Gost_SymbolsWithoutOwnGlyphs_GoToFallbackFont(string family)
    {
        if (!CardFonts.IsInstalled(family)) return; // проверка имеет смысл только с этим шрифтом
        var fonts = RenderAndReadFonts(Sample, family);

        var gost = fonts.Where(f => f.BaseFont.Contains("GOST", StringComparison.OrdinalIgnoreCase)).SelectMany(f => f.Chars).ToHashSet();
        // В шрифтах GOST type A/B глиф U+00D7 — это «Ч», глиф U+00D8 — «Ш»: ими эти знаки рисовать нельзя.
        Assert.DoesNotContain('×', gost);
        Assert.DoesNotContain('Ø', gost);
        // Каждый знак образца напечатан каким-то шрифтом, и только как он сам.
        var all = fonts.SelectMany(f => f.Chars).ToHashSet();
        foreach (var c in Sample.Where(c => c != ' '))
            Assert.Contains(c, all);
        Assert.DoesNotContain('Ч', all);
        Assert.DoesNotContain('Ш', all);
    }

    [Theory]
    [InlineData(CardFonts.GostTypeA)]
    [InlineData(CardFonts.GostTypeB)]
    public void Gost_CyrillicAndOwnSymbols_StayInMainFont(string family)
    {
        if (!CardFonts.IsInstalled(family)) return;
        var fonts = RenderAndReadFonts("Точить Ø20 ±0,1 30° ЧШ", family);
        var gost = fonts.Where(f => f.BaseFont.Contains("GOST", StringComparison.OrdinalIgnoreCase)).SelectMany(f => f.Chars).ToHashSet();
        foreach (var c in "ТочитьЧШ±°0123,")
            Assert.Contains(c, gost);
    }

    private sealed record FontChars(string BaseFont, HashSet<char> Chars);

    private static List<FontChars> RenderAndReadFonts(string text, string family)
    {
        var page = new Page(100, 20, [new PText(5, 5, 90, 8, text, 5, HAlign.Left, true, 1.0)], "test", null);
        using var ms = new MemoryStream();
        PdfRenderer.Save([page], ms, family);
        ms.Position = 0;
        using var doc = PdfReader.Open(ms, PdfDocumentOpenMode.Import);
        var result = new List<FontChars>();
        var fontDict = doc.Pages[0].Resources.Elements.GetDictionary("/Font");
        Assert.NotNull(fontDict);
        foreach (var key in fontDict!.Elements.Keys)
        {
            var font = fontDict.Elements.GetDictionary(key);
            if (font == null) continue;
            var baseFont = font.Elements.GetName("/BaseFont");
            var toUnicode = font.Elements.GetDictionary("/ToUnicode");
            var chars = new HashSet<char>();
            if (toUnicode?.Stream != null)
            {
                toUnicode.Stream.TryUncompress();
                foreach (var c in ParseCMap(Encoding.ASCII.GetString(toUnicode.Stream.Value))) chars.Add(c);
            }
            result.Add(new FontChars(baseFont, chars));
        }
        return result;
    }

    /// <summary>Символы, на которые отображает CMap ToUnicode (bfchar и bfrange).</summary>
    private static IEnumerable<char> ParseCMap(string cmap)
    {
        foreach (Match block in Regex.Matches(cmap, @"beginbfchar(.*?)endbfchar", RegexOptions.Singleline))
            foreach (Match m in Regex.Matches(block.Groups[1].Value, @"<([0-9A-Fa-f]+)>\s*<([0-9A-Fa-f]+)>"))
                yield return (char)int.Parse(m.Groups[2].Value, NumberStyles.HexNumber);
        foreach (Match block in Regex.Matches(cmap, @"beginbfrange(.*?)endbfrange", RegexOptions.Singleline))
            foreach (Match m in Regex.Matches(block.Groups[1].Value, @"<([0-9A-Fa-f]+)>\s*<([0-9A-Fa-f]+)>\s*<([0-9A-Fa-f]+)>"))
            {
                int lo = int.Parse(m.Groups[1].Value, NumberStyles.HexNumber), hi = int.Parse(m.Groups[2].Value, NumberStyles.HexNumber);
                var start = int.Parse(m.Groups[3].Value, NumberStyles.HexNumber);
                for (var i = 0; i <= hi - lo; i++) yield return (char)(start + i);
            }
    }
}
