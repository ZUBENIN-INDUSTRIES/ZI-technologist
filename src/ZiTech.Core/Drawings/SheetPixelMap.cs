namespace ZiTech.Core.Drawings;

/// <summary>Прямоугольник в пикселях картинки (ось Y вниз): <c>Left ≤ Right</c>, <c>Top ≤ Bottom</c>.</summary>
public readonly record struct RectPx(double Left, double Top, double Right, double Bottom)
{
    public double Width => Right - Left;
    public double Height => Bottom - Top;
}

/// <summary>
/// Карта «мм листа КОМПАС (Y вверх) ↔ пиксели PNG экспорта (Y вниз)».
/// PNG = габарит документа + поле ≈0,5 мм с каждой стороны; поле берётся из фактического размера картинки
/// (картинка центрирована), поэтому формула не зависит от dpi. Исследование: <c>docs/research/kompas-dimensions.md</c>, п. 3.
/// </summary>
public sealed class SheetPixelMap
{
    private const double MmPerInch = 25.4;
    private readonly double _gx, _gy;
    private readonly int _height;

    public SheetPixelMap(RectMm gabarit, double dpi, int pixelWidth, int pixelHeight)
    {
        if (dpi <= 0) throw new ArgumentOutOfRangeException(nameof(dpi));
        PixelsPerMm = dpi / MmPerInch;
        _gx = Math.Min(gabarit.X1, gabarit.X2);
        _gy = Math.Min(gabarit.Y1, gabarit.Y2);
        _height = pixelHeight;
        OffsetX = (pixelWidth - gabarit.Width * PixelsPerMm) / 2;
        OffsetY = (pixelHeight - gabarit.Height * PixelsPerMm) / 2;
    }

    /// <summary>Пикселей на мм (масштаб экспорта 1.0).</summary>
    public double PixelsPerMm { get; }
    /// <summary>Поле слева и справа, px.</summary>
    public double OffsetX { get; }
    /// <summary>Поле сверху и снизу, px.</summary>
    public double OffsetY { get; }

    /// <summary>Точка листа, мм → точка картинки, px.</summary>
    public (double X, double Y) ToPixel(double x, double y) =>
        (OffsetX + (x - _gx) * PixelsPerMm, _height - OffsetY - (y - _gy) * PixelsPerMm);

    /// <summary>Точка картинки, px → точка листа, мм.</summary>
    public (double X, double Y) ToMm(double px, double py) =>
        (_gx + (px - OffsetX) / PixelsPerMm, _gy + (_height - OffsetY - py) / PixelsPerMm);

    /// <summary>Прямоугольник листа → прямоугольник картинки; <paramref name="padMm"/> — запас по краям, мм.</summary>
    public RectPx ToPixelRect(RectMm r, double padMm = 0)
    {
        var (left, top) = ToPixel(Math.Min(r.X1, r.X2) - padMm, Math.Max(r.Y1, r.Y2) + padMm);
        var (right, bottom) = ToPixel(Math.Max(r.X1, r.X2) + padMm, Math.Min(r.Y1, r.Y2) - padMm);
        return new RectPx(left, top, right, bottom);
    }

    /// <summary>
    /// Размер под точкой картинки: из всех надписей, в чей габарит (с запасом <paramref name="padMm"/>) попала точка, —
    /// наименьшая по площади (осевой габарит наклонной надписи перекрывает соседей). null — мимо.
    /// </summary>
    public long? HitTest(double px, double py, IEnumerable<SketchDimensionRect> rects, double padMm = 1.0)
    {
        var (x, y) = ToMm(px, py);
        return DimensionHit.Find(x, y, rects, padMm);
    }
}

/// <summary>Поиск надписи размера под точкой листа.</summary>
public static class DimensionHit
{
    /// <summary>
    /// Размер под точкой листа (мм, Y вверх): из всех надписей, в чей габарит (с запасом <paramref name="padMm"/>)
    /// попала точка, — наименьшая по площади. null — мимо.
    /// </summary>
    public static long? Find(double x, double y, IEnumerable<SketchDimensionRect> rects, double padMm = 1.0)
    {
        long? best = null;
        var bestArea = double.MaxValue;
        foreach (var (id, r) in rects)
        {
            if (x < Math.Min(r.X1, r.X2) - padMm || x > Math.Max(r.X1, r.X2) + padMm) continue;
            if (y < Math.Min(r.Y1, r.Y2) - padMm || y > Math.Max(r.Y1, r.Y2) + padMm) continue;
            var area = r.Width * r.Height;
            if (area >= bestArea) continue;
            (best, bestArea) = (id, area);
        }
        return best;
    }
}
