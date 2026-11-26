using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ZiTech.Core.Drawings;

namespace ZiTech.Kompas;

/// <summary>«Без рамки»: вырезка чертежа из PNG листа по прямоугольнику листа, с привязкой к целым пикселям.</summary>
public static class SheetImageCrop
{
    /// <summary>
    /// Вырезать <paramref name="crop"/> (мм листа) из PNG экспорта, покрывающего <paramref name="gabarit"/> при <paramref name="dpi"/>.
    /// Возвращает PNG вырезки и ровно покрытый им прямоугольник листа (<see cref="SketchDrawingSource.Crop"/>); null — не вышло.
    /// </summary>
    public static (byte[] Png, RectMm Crop)? Crop(byte[] png, RectMm gabarit, double dpi, RectMm crop)
    {
        try
        {
            var frame = BitmapDecoder.Create(new MemoryStream(png), BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad).Frames[0];
            var map = new SheetPixelMap(gabarit, dpi, frame.PixelWidth, frame.PixelHeight);
            var (x, y, w, h, exact) = SheetCrop.Snap(map, crop, frame.PixelWidth, frame.PixelHeight);
            return (Encode(new CroppedBitmap(frame, new Int32Rect(x, y, w, h))), exact);
        }
        catch (Exception e) when (e is NotSupportedException or ArgumentException or IOException or FileFormatException or InvalidOperationException)
        {
            return null;
        }
    }

    /// <summary>
    /// «Без рамки» по оформлению листа: пиксели рамки, всего вне неё, основной надписи и графы 26 заливаются белым
    /// (кроме <see cref="SheetFrame.Keep"/> и надписей размеров <paramref name="keep"/>); далёкий от чертежа знак
    /// «в остальном» <paramref name="sign"/> переносится к чертежу (сдвиг — в целых пикселях, записан во
    /// <paramref name="frame"/>); вырезка — плотный габарит оставшихся тёмных пикселей с полем <paramref name="marginMm"/>.
    /// null — картинка не читается или на ней ничего не осталось.
    /// </summary>
    public static (byte[] Png, RectMm Crop)? WithoutFrame(byte[] png, RectMm gabarit, double dpi, SheetFrame frame,
        IEnumerable<RectMm> keep, RectMm? sign, double marginMm = SheetCrop.MarginMm)
    {
        try
        {
            var src = BitmapDecoder.Create(new MemoryStream(png), BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad).Frames[0];
            var bmp = new FormatConvertedBitmap(src, PixelFormats.Bgr32, null, 0);
            int w = bmp.PixelWidth, h = bmp.PixelHeight;
            var px = new int[w * h];
            bmp.CopyPixels(px, w * 4, 0);
            var map = new SheetPixelMap(gabarit, dpi, w, h);
            const int white = unchecked((int)0xFFFFFFFF);

            (int X0, int Y0, int X1, int Y1) Outer(RectMm r)
            {
                var p = map.ToPixelRect(r);
                return (Math.Clamp((int)Math.Floor(p.Left), 0, w), Math.Clamp((int)Math.Floor(p.Top), 0, h),
                        Math.Clamp((int)Math.Ceiling(p.Right), 0, w), Math.Clamp((int)Math.Ceiling(p.Bottom), 0, h));
            }
            var kept = frame.Keep.Concat(keep).Select(r => Outer(SheetFrame.Grow(r, 0.5))).ToArray();
            bool Kept(int x, int y)
            {
                foreach (var k in kept) if (x >= k.X0 && x < k.X1 && y >= k.Y0 && y < k.Y1) return true;
                return false;
            }
            void Whiten((int X0, int Y0, int X1, int Y1) r, bool honorKeep = false)
            {
                for (var y = r.Y0; y < r.Y1; y++)
                    for (var x = r.X0; x < r.X1; x++)
                        if (!honorKeep || !Kept(x, y)) px[y * w + x] = white;
            }

            // На каждом листе: вне рамки — всё (ТТ и размеры туда не заходят), внутри — только пиксели, целиком лежащие в
            // Allowed; блоки оформления — с захватом краевых пикселей. Вне листов (виды за краем листа) — ничего.
            foreach (var page in frame.Pages)
            {
                var (sx0, sy0, sx1, sy1) = Outer(page.Outer);
                var a = map.ToPixelRect(page.Allowed);
                int ax0 = Math.Clamp((int)Math.Ceiling(a.Left), sx0, sx1), ay0 = Math.Clamp((int)Math.Ceiling(a.Top), sy0, sy1);
                int ax1 = Math.Clamp((int)Math.Floor(a.Right), ax0, sx1), ay1 = Math.Clamp((int)Math.Floor(a.Bottom), ay0, sy1);
                Whiten((sx0, sy0, sx1, ay0));
                Whiten((sx0, ay1, sx1, sy1));
                Whiten((sx0, ay0, ax0, ay1));
                Whiten((ax1, ay0, sx1, ay1));
                foreach (var b in page.Blocks) Whiten(Outer(b), honorKeep: true);
            }

            static bool Dark(int c) => (c & 0xFF) < 230 || ((c >> 8) & 0xFF) < 230 || ((c >> 16) & 0xFF) < 230;
            var signPx = sign is { } s ? Outer(SheetFrame.Grow(s, 0.5)) : (0, 0, 0, 0);
            (int X0, int Y0, int X1, int Y1)? Bounds(bool skipSign)
            {
                int x0 = w, y0 = h, x1 = -1, y1 = -1;
                for (var y = 0; y < h; y++)
                    for (var x = 0; x < w; x++)
                    {
                        if (!Dark(px[y * w + x])) continue;
                        if (skipSign && x >= signPx.Item1 && x < signPx.Item3 && y >= signPx.Item2 && y < signPx.Item4) continue;
                        if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; if (y > y1) y1 = y;
                    }
                return x1 < 0 ? null : (x0, y0, x1 + 1, y1 + 1);
            }
            RectMm Mm((int X0, int Y0, int X1, int Y1) r)
            {
                var (mx1, my2) = map.ToMm(r.X0, r.Y0);
                var (mx2, my1) = map.ToMm(r.X1, r.Y1);
                return new RectMm(mx1, my1, mx2, my2);
            }

            if (Bounds(sign is not null) is not { } body) return null;
            var content = Mm(body);
            frame.Moved = null;
            frame.MoveDx = frame.MoveDy = 0;
            if (sign is { } sg && SheetFrame.PlaceSign(content, sg, 10, r =>
                {
                    var (x0, y0, x1, y1) = Outer(r);
                    for (var y = y0; y < y1; y++)
                        for (var x = x0; x < x1; x++)
                            if (Dark(px[y * w + x])) return false;
                    return true;
                }) is { } dest)
            {
                var k = map.PixelsPerMm;
                int dxPx = (int)Math.Round((Math.Max(dest.X1, dest.X2) - Math.Max(sg.X1, sg.X2)) * k);
                int dyPx = -(int)Math.Round((Math.Max(dest.Y1, dest.Y2) - Math.Max(sg.Y1, sg.Y2)) * k);   // пиксели — вниз
                var (sx0, sy0, sx1, sy1) = signPx;
                var block = new int[(sx1 - sx0) * (sy1 - sy0)];
                for (var y = sy0; y < sy1; y++)
                    for (var x = sx0; x < sx1; x++)
                    {
                        block[(y - sy0) * (sx1 - sx0) + x - sx0] = px[y * w + x];
                        px[y * w + x] = white;
                    }
                for (var y = sy0; y < sy1; y++)
                    for (var x = sx0; x < sx1; x++)
                    {
                        int tx = x + dxPx, ty = y + dyPx;
                        var c = block[(y - sy0) * (sx1 - sx0) + x - sx0];
                        if (tx >= 0 && tx < w && ty >= 0 && ty < h && Dark(c)) px[ty * w + tx] = c;
                    }
                frame.Moved = sg;
                frame.MoveDx = dxPx / k;
                frame.MoveDy = -dyPx / k;
            }
            if (Bounds(false) is not { } all) return null;
            if (SheetCrop.Around(Mm(all), gabarit, marginMm) is not { } crop) return null;
            var (cx, cy, cw, ch, exact) = SheetCrop.Snap(map, crop, w, h);
            var clean = BitmapSource.Create(w, h, src.DpiX, src.DpiY, PixelFormats.Bgr32, null, px, w * 4);
            return (Encode(new CroppedBitmap(clean, new Int32Rect(cx, cy, cw, ch))), exact);
        }
        catch (Exception e) when (e is NotSupportedException or ArgumentException or IOException or FileFormatException or InvalidOperationException)
        {
            return null;
        }
    }

    private static byte[] Encode(BitmapSource bitmap)
    {
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(bitmap));
        using var ms = new MemoryStream();
        enc.Save(ms);
        return ms.ToArray();
    }
}
