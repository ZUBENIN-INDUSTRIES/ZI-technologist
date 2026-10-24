using PdfSharp.Drawing;
using PdfSharp.Pdf;

namespace ZiTech.Documents;

/// <summary>Вывод комплекта в PDF (PDFsharp 6). Шрифты встраиваются (подмножество глифов).</summary>
public static class PdfRenderer
{
    private const double MmToPt = 72.0 / 25.4;

    /// <summary>Сохранить листы в PDF.</summary>
    /// <param name="fontFamily">Шрифт карт; пусто — <see cref="CardFonts.Choose"/>.</param>
    public static void Save(IReadOnlyList<Page> pages, string path, string fontFamily)
    {
        using var ms = new MemoryStream();
        Save(pages, ms, fontFamily);
        var dir = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        // Через временный файл: открытый в просмотрщике старый PDF не портится при ошибке.
        var temp = path + ".tmp";
        File.WriteAllBytes(temp, ms.ToArray());
        File.Move(temp, path, true);
    }

    /// <summary>Записать PDF в поток.</summary>
    public static void Save(IReadOnlyList<Page> pages, Stream output, string fontFamily)
    {
        CardFontResolver.EnsureInstalled();
        if (string.IsNullOrWhiteSpace(fontFamily)) fontFamily = CardFonts.Choose(null).Family;
        using var doc = new PdfDocument();
        doc.Info.Creator = "ZI-технолог";
        doc.Info.Title = "Комплект документов";
        foreach (var page in pages)
        {
            var pdfPage = doc.AddPage();
            pdfPage.Width = XUnit.FromMillimeter(page.WidthMm);
            pdfPage.Height = XUnit.FromMillimeter(page.HeightMm);
            using var gfx = XGraphics.FromPdfPage(pdfPage);
            foreach (var item in page.Items)
            {
                switch (item)
                {
                    case PLine l:
                        var pen = new XPen(XColors.Black, l.WidthMm * MmToPt) { LineCap = XLineCap.Round };
                        gfx.DrawLine(pen, l.X1 * MmToPt, l.Y1 * MmToPt, l.X2 * MmToPt, l.Y2 * MmToPt);
                        break;
                    case PText t:
                        DrawText(gfx, t, fontFamily);
                        break;
                    case PImage im:
                        DrawImage(gfx, im);
                        break;
                }
            }
        }
        doc.Save(output, false);
    }

    private static void DrawText(XGraphics gfx, PText t, string family)
    {
        if (string.IsNullOrEmpty(t.Text)) return;
        var width = TextMeasurer.WidthMm(CardText.Normalize(t.Text), family, t.SizePt, t.Condense, t.Italic);
        var x = t.Align switch
        {
            HAlign.Center => t.X + (t.W - width) / 2,
            HAlign.Right => t.X + t.W - width,
            _ => t.X,
        };
        var state = gfx.Save();
        if (t.Rotation != 0)
        {
            gfx.TranslateTransform(t.X * MmToPt, (t.Y + t.H) * MmToPt);
            gfx.RotateTransform(-t.Rotation);
            gfx.TranslateTransform((x - t.X) * MmToPt, -PText.BaselineOffsetMm * MmToPt);
        }
        else
            gfx.TranslateTransform(x * MmToPt, t.Baseline * MmToPt);
        gfx.ScaleTransform(t.Condense, 1);
        double dx = 0;
        foreach (var (run, fam) in TextMeasurer.Runs(CardText.Normalize(t.Text), family))
        {
            var font = TextMeasurer.Font(fam, t.SizePt, t.Italic);
            gfx.DrawString(run, font, XBrushes.Black, dx, 0, XStringFormats.BaseLineLeft);
            dx += TextMeasurer.WidthMm(run, fam, t.SizePt, 1.0, t.Italic) * MmToPt;
        }
        gfx.Restore(state);
    }

    private static void DrawImage(XGraphics gfx, PImage im)
    {
        try
        {
            using var ms = new MemoryStream(im.Png);
            using var img = XImage.FromStream(ms);
            gfx.DrawImage(img, im.X * MmToPt, im.Y * MmToPt, im.W * MmToPt, im.H * MmToPt);
        }
        catch (Exception e) when (e is InvalidOperationException or NotSupportedException or ArgumentException)
        {
            // Нечитаемая картинка не роняет весь комплект: рамка-заглушка с подписью.
            var pen = new XPen(XColors.Black, 0.2 * MmToPt);
            gfx.DrawRectangle(pen, im.X * MmToPt, im.Y * MmToPt, im.W * MmToPt, im.H * MmToPt);
        }
    }
}
