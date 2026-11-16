using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ZiTech.App.UI.Controls;
using ZiTech.App.Views.Documents;
using ZiTech.App.Views.StepText;
using ZiTech.Core.Text;
using ZiTech.Documents;

namespace ZiTech.App.Tests;

/// <summary>Эскизы в PDF — чёрно-белые; отклонения в редакторе и предпросмотре — столбиком; плашка «в разработке».</summary>
[Collection(WpfCollection.Name)]
public sealed class CardOutputTests(WpfApp wpf)
{
    [Fact]
    public void Colored_lines_become_black_and_background_stays_white()
    {
        Assert.Equal(0, MonochromeImage.Level(255, 0, 0));       // красная линия КОМПАС
        Assert.Equal(0, MonochromeImage.Level(0, 0, 255));       // синяя
        Assert.Equal(0, MonochromeImage.Level(0, 160, 0));       // зелёная
        Assert.Equal(255, MonochromeImage.Level(255, 255, 255)); // фон
        Assert.Equal(255, MonochromeImage.Level(0, 0, 0, 0));    // прозрачное — на белом
        Assert.InRange(MonochromeImage.Level(210, 210, 210), 1, 254);   // сглаживание — серым
        wpf.Run(() =>
        {
            var src = BitmapSource.Create(3, 1, 96, 96, PixelFormats.Bgra32, null,
                new byte[] { 0, 0, 255, 255, /* красный */ 255, 255, 255, 255, /* белый */ 255, 128, 0, 255 /* синий */ }, 12);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(src));
            using var ms = new MemoryStream();
            enc.Save(ms);
            var bw = MonochromeImage.Convert(ms.ToArray());
            var frame = BitmapDecoder.Create(new MemoryStream(bw), BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad).Frames[0];
            Assert.Equal(PixelFormats.Gray8, frame.Format);
            var px = new byte[3];
            frame.CopyPixels(px, 3, 0);
            Assert.Equal(new byte[] { 0, 255, 0 }, px);
            // Нечитаемое — как есть
            var junk = new byte[] { 1, 2, 3 };
            Assert.Same(junk, MonochromeImage.Convert(junk));
        });
    }

    [Fact]
    public void Editor_object_shows_deviations_as_two_small_lines()
    {
        wpf.Run(() =>
        {
            var tb = new TextBlock { FontSize = 14 };
            RichTextEditor.FillObjectText(tb, new DimensionObj { Nominal = 30, Diameter = true, Deviation = "k", Grade = 6, Upper = 0.015, Lower = 0.002 }
                .Render(new TextRenderOptions { StackedDeviations = true }));
            var stack = Assert.IsType<StackPanel>(tb.Inlines.OfType<InlineUIContainer>().Single().Child);
            Assert.Equal(["+0,015", "+0,002"], stack.Children.OfType<TextBlock>().Select(t => t.Text));
            Assert.All(stack.Children.OfType<TextBlock>(), t => Assert.True(t.FontSize < 14));
            Assert.DoesNotContain("/", string.Concat(tb.Inlines.OfType<Run>().Select(r => r.Text)));
        });
    }

    [Fact]
    public void Preview_draws_stack_differently_from_slash_form()
    {
        wpf.Run(() =>
        {
            var stacked = "⌀30k6(" + StackedText.Make("+0,015", "+0,002") + ")";
            Assert.NotEqual(Render(stacked), Render("⌀30k6(+0,015/+0,002)"));
        });
    }

    [Fact]
    public void In_development_badge_uses_warning_color()
    {
        wpf.Run(() =>
        {
            var badge = new InDevelopmentBadge();
            Assert.Equal("*в разработке", ((TextBlock)badge.Child).Text);
            Assert.NotNull(badge.ReadLocalValue(Border.BorderBrushProperty));
        });
    }

    private static string Render(string text)
    {
        var page = new ZiTech.Documents.Page(60, 10, [new PText(2, 1, 56, 8, text, 14, HAlign.Left, true, 1.0)], "test", null);
        var visual = new PageVisual { Page = page, Zoom = 3 };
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
