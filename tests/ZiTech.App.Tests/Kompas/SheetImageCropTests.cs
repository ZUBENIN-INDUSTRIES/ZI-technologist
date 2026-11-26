using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ZiTech.Core.Drawings;
using ZiTech.Kompas;

namespace ZiTech.App.Tests.Kompas;

/// <summary>«Без рамки» в PNG: оформление листа залито белым, вырезка — плотно по чертежу, далёкий знак шероховатости перенесён.</summary>
[Collection(WpfCollection.Name)]
public sealed class SheetImageCropTests
{
    private const double Dpi = 50;
    private static readonly RectMm A3 = new(0, 0, 420, 297);

    /// <summary>Лист A3 с рамкой, основной надписью, ТТ над ней, видом слева и знаком шероховатости в углу рамки.</summary>
    private static (byte[] Png, SheetPixelMap Map) Sheet(params RectMm[] solid)
    {
        var k = Dpi / 25.4;
        int w = (int)Math.Round((A3.Width + 1) * k), h = (int)Math.Round((A3.Height + 1) * k);
        var map = new SheetPixelMap(A3, Dpi, w, h);
        var px = Enumerable.Repeat(unchecked((int)0xFFFFFFFF), w * h).ToArray();
        void Box(RectMm r, bool fill)
        {
            var p = map.ToPixelRect(r);
            int x0 = (int)p.Left, y0 = (int)p.Top, x1 = (int)p.Right, y1 = (int)p.Bottom;
            for (var y = y0; y <= y1; y++)
                for (var x = x0; x <= x1; x++)
                    if (fill || x == x0 || x == x1 || y == y0 || y == y1) px[y * w + x] = unchecked((int)0xFF000000);
        }
        Box(new RectMm(0, 0, 420, 297), false);        // край листа
        Box(new RectMm(20, 5, 415, 292), false);       // рамка
        Box(new RectMm(230, 5, 415, 60), false);       // основная надпись
        Box(new RectMm(250, 20, 400, 30), true);       // её надписи
        Box(new RectMm(20, 278, 90, 292), false);      // графа 26
        Box(new RectMm(8, 150, 12, 250), true);        // доп. графы слева
        foreach (var r in solid) Box(r, true);
        var bmp = BitmapSource.Create(w, h, Dpi, Dpi, PixelFormats.Bgr32, null, px, w * 4);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(bmp));
        using var ms = new MemoryStream();
        enc.Save(ms);
        return (ms.ToArray(), map);
    }

    private static int[] Pixels(byte[] png, out int w, out int h)
    {
        var f = new FormatConvertedBitmap(BitmapDecoder.Create(new MemoryStream(png), 0, BitmapCacheOption.OnLoad).Frames[0], PixelFormats.Bgr32, null, 0);
        w = f.PixelWidth; h = f.PixelHeight;
        var px = new int[w * h];
        f.CopyPixels(px, w * 4, 0);
        return px;
    }

    [Fact]
    public void Title_block_and_frame_are_whitened_tt_kept_crop_tight_far_sign_moved()
    {
        var view = new RectMm(40, 80, 200, 200);
        var tt = new RectMm(240, 65, 400, 90);
        var sign = new RectMm(340, 270, 405, 285);
        var (png, _) = Sheet(view, tt, sign);
        var frame = SheetFrame.ForSheet(A3, 420, 297)!;
        frame.Keep.AddRange([tt, sign]);

        var (cut, crop) = SheetImageCrop.WithoutFrame(png, A3, Dpi, frame, [], sign)!.Value;

        // Вырезка — чертёж и ТТ с полем 3 мм (± пиксель), знак перенесён в пустой правый верхний угол
        var px1 = 25.4 / Dpi;
        Assert.InRange(crop.X1, 40 - SheetCrop.MarginMm - 2 * px1, 40 - SheetCrop.MarginMm + 2 * px1);
        Assert.InRange(crop.Y1, 65 - SheetCrop.MarginMm - 2 * px1, 65 - SheetCrop.MarginMm + 2 * px1);
        Assert.InRange(crop.X2, 400 + SheetCrop.MarginMm - 2 * px1, 400 + SheetCrop.MarginMm + 2 * px1);
        Assert.InRange(crop.Y2, 200 + SheetCrop.MarginMm - 2 * px1, 200 + SheetCrop.MarginMm + 2 * px1);
        Assert.NotNull(frame.Moved);
        Assert.InRange(frame.MoveDx, -5 - px1, -5 + px1);
        Assert.InRange(frame.MoveDy, -85 - px1, -85 + px1);

        var px = Pixels(cut, out var w, out var h);
        var map = new SheetPixelMap(crop, Dpi, w, h);
        bool Dark(double x, double y)
        {
            var (a, b) = map.ToPixel(x, y);
            int ix = (int)a, iy = (int)b;
            return ix >= 0 && iy >= 0 && ix < w && iy < h && (px[iy * w + ix] & 0xFF) < 128;
        }
        Assert.False(Dark(300, 25));                   // надписи основной надписи
        Assert.False(Dark(300, 60));                   // её верхняя линия
        Assert.True(Dark(100, 150));                   // вид
        Assert.True(Dark(300, 80));                    // ТТ
        Assert.True(Dark(370, 192));                   // знак — в углу чертежа
        var band = (int)(2 * map.PixelsPerMm);         // по краю вырезки — ни одной тёмной точки рамки
        for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
                if (x < band || y < band || x >= w - band || y >= h - band) Assert.True((px[y * w + x] & 0xFF) >= 128, $"{x},{y}");
    }

    [Fact]
    public void Drawing_overlapping_title_block_keeps_dimension_labels_inside_it()
    {
        var view = new RectMm(150, 30, 260, 200);      // вид залез на основную надпись
        var label = new RectMm(240, 40, 246, 44);      // надпись размера в её области
        var (png, _) = Sheet(view);
        var frame = SheetFrame.ForSheet(A3, 420, 297)!;
        var (cut, crop) = SheetImageCrop.WithoutFrame(png, A3, Dpi, frame, [label], null)!.Value;
        var px = Pixels(cut, out var w, out var h);
        var map = new SheetPixelMap(crop, Dpi, w, h);
        bool Dark(double x, double y) { var (a, b) = map.ToPixel(x, y); return (px[(int)b * w + (int)a] & 0xFF) < 128; }
        Assert.True(Dark(243, 42));                    // надпись размера осталась
        Assert.False(Dark(255, 35));                   // остальное в штампе — нет
        Assert.True(Dark(200, 100));
        Assert.Null(frame.Moved);
    }

    /// <summary>Картинка габарита <paramref name="gabarit"/>: оформление листов <paramref name="pages"/> и сплошные блоки.</summary>
    private static byte[] Pages(RectMm gabarit, IReadOnlyList<SheetPage> pages, params RectMm[] solid)
    {
        var k = Dpi / 25.4;
        int w = (int)Math.Round((gabarit.Width + 1) * k), h = (int)Math.Round((gabarit.Height + 1) * k);
        var map = new SheetPixelMap(gabarit, Dpi, w, h);
        var px = Enumerable.Repeat(unchecked((int)0xFFFFFFFF), w * h).ToArray();
        void Box(RectMm r, bool fill)
        {
            var p = map.ToPixelRect(r);
            int x0 = Math.Max(0, (int)p.Left), y0 = Math.Max(0, (int)p.Top), x1 = Math.Min(w - 1, (int)p.Right), y1 = Math.Min(h - 1, (int)p.Bottom);
            for (var y = y0; y <= y1; y++)
                for (var x = x0; x <= x1; x++)
                    if (fill || x == x0 || x == x1 || y == y0 || y == y1) px[y * w + x] = unchecked((int)0xFF000000);
        }
        foreach (var page in pages)
        {
            Box(page.Sheet, false);
            Box(page.Inner, false);
            Box(page.Stamp, false);
            Box(page.Graph26Rect, false);
            var st = page.Stamp;
            Box(new RectMm(st.X1 + 20, st.Y1 + 3, st.X2 - 20, st.Y1 + 8), true);
            Box(new RectMm(page.Sheet.X1 + 8, page.Sheet.Y1 + 30, page.Sheet.X1 + 12, page.Sheet.Y1 + 120), true);
        }
        foreach (var r in solid) Box(r, true);
        var bmp = BitmapSource.Create(w, h, Dpi, Dpi, PixelFormats.Bgr32, null, px, w * 4);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(bmp));
        using var ms = new MemoryStream();
        enc.Save(ms);
        return ms.ToArray();
    }

    [Theory]
    [InlineData(210, 297)]     // A4 вертикальный
    [InlineData(420, 594)]     // A2 вертикальный: графа 26 справа вверху
    [InlineData(841, 594)]     // A1
    public void Any_format_loses_frame_stamp_and_column_26(double width, double height)
    {
        var sheet = new RectMm(0, 0, width, height);
        var frame = SheetFrame.ForSheet(sheet, width, height)!;
        var view = new RectMm(60, 100, 150, 180);
        var (cut, crop) = SheetImageCrop.WithoutFrame(Pages(sheet, frame.Pages, view), sheet, Dpi, frame, [], null)!.Value;
        var px1 = 25.4 / Dpi;
        Assert.InRange(crop.X1, 60 - SheetCrop.MarginMm - 2 * px1, 60 - SheetCrop.MarginMm + 2 * px1);
        Assert.InRange(crop.X2, 150 + SheetCrop.MarginMm - 2 * px1, 150 + SheetCrop.MarginMm + 2 * px1);
        Assert.InRange(crop.Y2, 180 + SheetCrop.MarginMm - 2 * px1, 180 + SheetCrop.MarginMm + 2 * px1);
        Assert.NotNull(cut);
    }

    [Fact]
    public void Two_sheets_and_views_above_the_sheet_keep_drawing_only()
    {
        // A3 вертикальный + A4 (второй лист, форма 2а) и вид над первым листом — габарит документа выше листов
        var pages = SheetFrame.Row([(297, 420, 55), (210, 297, 15)]);
        var frame = SheetFrame.ForPages(pages)!;
        var gabarit = new RectMm(0, 0, 507, 700);
        var low = new RectMm(60, 100, 200, 200);
        var second = new RectMm(350, 100, 450, 150);
        var above = new RectMm(60, 500, 200, 650);
        var (cut, crop) = SheetImageCrop.WithoutFrame(Pages(gabarit, pages, low, second, above), gabarit, Dpi, frame, [], null)!.Value;
        var px1 = 25.4 / Dpi;
        Assert.InRange(crop.X1, 60 - SheetCrop.MarginMm - 2 * px1, 60 - SheetCrop.MarginMm + 2 * px1);
        Assert.InRange(crop.X2, 450 + SheetCrop.MarginMm - 2 * px1, 450 + SheetCrop.MarginMm + 2 * px1);
        Assert.InRange(crop.Y1, 100 - SheetCrop.MarginMm - 2 * px1, 100 - SheetCrop.MarginMm + 2 * px1);
        Assert.InRange(crop.Y2, 650 + SheetCrop.MarginMm - 2 * px1, 650 + SheetCrop.MarginMm + 2 * px1);
        var px = Pixels(cut, out var w, out var h);
        var map = new SheetPixelMap(crop, Dpi, w, h);
        bool Dark(double x, double y)
        {
            var (a, b) = map.ToPixel(x, y);
            return a >= 0 && b >= 0 && a < w && b < h && (px[(int)b * w + (int)a] & 0xFF) < 128;
        }
        Assert.False(Dark(150, 415));                  // верх рамки первого листа — не двойная линия посреди эскиза
        Assert.False(Dark(150, 420));                  // край листа
        Assert.False(Dark(400, 10));                   // основная надпись второго листа
        Assert.True(Dark(100, 150) && Dark(400, 120) && Dark(100, 600));
    }
}
