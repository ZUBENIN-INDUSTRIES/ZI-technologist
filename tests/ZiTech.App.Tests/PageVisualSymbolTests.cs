using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ZiTech.App.Views.Documents;
using ZiTech.Documents;

namespace ZiTech.App.Tests;

/// <summary>
/// Предпросмотр при шрифте «GOST type B»: в нём на месте «×» и «Ø» нарисованы «Ч» и «Ш» (раскладка cp1251),
/// поэтому эти знаки рисуются запасным шрифтом — как в PDF.
/// </summary>
[Collection(WpfCollection.Name)]
public sealed class PageVisualSymbolTests(WpfApp wpf)
{
    [Fact]
    public void Gost_type_B_preview_draws_multiply_and_diameter_not_as_cyrillic_letters()
    {
        if (!CardFonts.IsInstalled(CardFonts.GostTypeB)) return;   // проверка имеет смысл только с этим шрифтом
        wpf.Run(() =>
        {
            Assert.NotEqual(Render("×"), Render("Ч"));
            Assert.NotEqual(Render("Ø"), Render("Ш"));
            Assert.Equal(Render("Ч"), Render("Ч"));                // сам рендер детерминирован
        });
    }

    private static string Render(string text)
    {
        var page = new Page(20, 10, [new PText(2, 1, 16, 8, text, 14, HAlign.Left, true, 1.0)], "test", null);
        var visual = new PageVisual { FontFamilyName = CardFonts.GostTypeB, Page = page, Zoom = 4 };
        visual.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        visual.Arrange(new Rect(visual.DesiredSize));
        var w = (int)Math.Ceiling(visual.DesiredSize.Width);
        var h = (int)Math.Ceiling(visual.DesiredSize.Height);
        var bmp = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(visual);
        var pixels = new byte[w * h * 4];
        bmp.CopyPixels(pixels, w * 4, 0);
        return Convert.ToBase64String(System.Security.Cryptography.SHA256.HashData(pixels));
    }
}
