namespace ZiTech.Core.Drawings;

/// <summary>Элемент векторного снимка листа. Порядок элементов — порядок рисования (поздние поверх ранних).</summary>
public abstract record VectorItem;

/// <summary>Ломаная (дуги КОМПАС отдаёт уже разбитыми на отрезки, штрихи осевых — отдельными ломаными).</summary>
/// <param name="Points">Точки x0, y0, x1, y1… в мм листа (Y вверх).</param>
/// <param name="WidthMm">Толщина линии на чертеже, мм (основная ≈0,6; тонкая ≈0,2; волосная — меньше 0,05).</param>
/// <param name="Rgb">Цвет 0xRRGGBB.</param>
public sealed record VectorLine(double[] Points, double WidthMm, int Rgb) : VectorItem;

/// <summary>Заливка: набор прямоугольников (стрелки, подложки под надписями) или многоугольник.</summary>
/// <param name="Rects">Прямоугольники x1, y1, x2, y2… в мм листа; пусто — см. <paramref name="Polygon"/>.</param>
/// <param name="Polygon">Вершины многоугольника x0, y0, x1, y1… в мм листа; пусто — см. <paramref name="Rects"/>.</param>
/// <param name="Rgb">Цвет 0xRRGGBB.</param>
public sealed record VectorFill(double[] Rects, double[] Polygon, int Rgb) : VectorItem;

/// <summary>Шрифт надписи, как он записан в снимке (GDI <c>LOGFONT</c>), размеры — в мм листа.</summary>
/// <param name="Face">Имя семейства («GOST type A», «Symbol type A»…).</param>
/// <param name="HeightMm">Высота: отрицательная — кегль (em), положительная — высота ячейки (верх + низ).</param>
/// <param name="AvgWidthMm">Средняя ширина знака; 0 — естественная (без сужения).</param>
/// <param name="EscapementDeg">Поворот строки против часовой стрелки, градусы (<c>lfEscapement</c>).</param>
public sealed record VectorFont(string Face, double HeightMm, double AvgWidthMm, bool Italic, int Weight, double EscapementDeg = 0);

/// <summary>Надпись (КОМПАС выводит по одному знаку).</summary>
/// <param name="X">Точка привязки, мм листа.</param>
/// <param name="Y">Точка привязки, мм листа (Y вверх).</param>
/// <param name="M11">Матрица поворота/растяжения надписи в осях экрана (Y вниз), как в GDI <c>XFORM</c>.</param>
/// <param name="Baseline">Привязка по базовой линии (иначе — по верху ячейки).</param>
public sealed record VectorText(string Text, double X, double Y, double M11, double M12, double M21, double M22,
    VectorFont Font, bool Baseline, int Rgb) : VectorItem;

/// <summary>
/// Векторный снимок листа чертежа: всё в мм листа КОМПАС (Y вверх) — те же координаты, что у габаритов надписей
/// размеров (<see cref="SketchDimensionRect"/>). Читается из EMF: <see cref="EmfSheetReader"/>.
/// </summary>
/// <param name="Gabarit">Габарит документа.</param>
/// <param name="MarginMm">Поле вокруг габарита, которое покрывает снимок (≈0,5 мм — туда попадает контур листа).</param>
public sealed record SheetVector(RectMm Gabarit, double MarginMm, IReadOnlyList<VectorItem> Items)
{
    /// <summary>Что покрывает снимок: габарит с полем.</summary>
    public RectMm Extent => new(
        Math.Min(Gabarit.X1, Gabarit.X2) - MarginMm, Math.Min(Gabarit.Y1, Gabarit.Y2) - MarginMm,
        Math.Max(Gabarit.X1, Gabarit.X2) + MarginMm, Math.Max(Gabarit.Y1, Gabarit.Y2) + MarginMm);

    /// <summary>
    /// Толщина линии на экране, px: зависит только от толщины на чертеже, не от масштаба показа.
    /// Основная (0,5–0,7 мм) — 2 px, тонкая, осевая и размерная — 1 px, утолщённая — до 3 px.
    /// </summary>
    public static double ScreenWidth(double widthMm) => Math.Clamp(Math.Round(widthMm * 3.4 * 2) / 2, 1, 3);
}

/// <summary>Вырезка чертежа из листа («Без рамки»): поле вокруг чертежа и привязка к целым пикселям картинки.</summary>
public static class SheetCrop
{
    /// <summary>Поле вокруг чертежа, мм.</summary>
    public const double MarginMm = 3;

    /// <summary>
    /// Что вырезать: <paramref name="content"/> (габарит видов и ТТ) с полем <paramref name="marginMm"/>, в пределах
    /// <paramref name="gabarit"/> (его покрывает экспорт). null — чертёж пуст или вне листа.
    /// </summary>
    public static RectMm? Around(RectMm content, RectMm gabarit, double marginMm = MarginMm)
    {
        if (content.Width <= 0 || content.Height <= 0) return null;
        var x1 = Math.Max(Math.Min(content.X1, content.X2) - marginMm, Math.Min(gabarit.X1, gabarit.X2));
        var y1 = Math.Max(Math.Min(content.Y1, content.Y2) - marginMm, Math.Min(gabarit.Y1, gabarit.Y2));
        var x2 = Math.Min(Math.Max(content.X1, content.X2) + marginMm, Math.Max(gabarit.X1, gabarit.X2));
        var y2 = Math.Min(Math.Max(content.Y1, content.Y2) + marginMm, Math.Max(gabarit.Y1, gabarit.Y2));
        return x2 > x1 && y2 > y1 ? new RectMm(x1, y1, x2, y2) : null;
    }

    /// <summary>
    /// Вырезка <paramref name="crop"/> из картинки всего листа (<paramref name="map"/>, <paramref name="pixelWidth"/>×<paramref name="pixelHeight"/>):
    /// прямоугольник целых пикселей и ровно покрываемый им прямоугольник листа — карта по нему
    /// (<see cref="SheetPixelMap"/> с этим габаритом и размером вырезки) совпадает с картой листа без сдвига.
    /// </summary>
    public static (int X, int Y, int Width, int Height, RectMm Crop) Snap(SheetPixelMap map, RectMm crop, int pixelWidth, int pixelHeight)
    {
        var r = map.ToPixelRect(crop);
        var x0 = Math.Clamp((int)Math.Floor(r.Left), 0, pixelWidth - 1);
        var y0 = Math.Clamp((int)Math.Floor(r.Top), 0, pixelHeight - 1);
        var x1 = Math.Clamp((int)Math.Ceiling(r.Right), x0 + 1, pixelWidth);
        var y1 = Math.Clamp((int)Math.Ceiling(r.Bottom), y0 + 1, pixelHeight);
        var (mx1, my2) = map.ToMm(x0, y0);
        var (mx2, my1) = map.ToMm(x1, y1);
        return (x0, y0, x1 - x0, y1 - y0, new RectMm(mx1, my1, mx2, my2));
    }
}

/// <summary>Вырезка векторного снимка.</summary>
public static class SheetVectorCrop
{
    /// <summary>
    /// Только то, что внутри <paramref name="crop"/>: ломаные обрезаются по краю, заливки-прямоугольники — тоже,
    /// многоугольник и надпись остаются, если внутри их середина или точка привязки. Поле снимка — 0.
    /// </summary>
    public static SheetVector CropTo(this SheetVector v, RectMm crop)
    {
        double l = Math.Min(crop.X1, crop.X2), r = Math.Max(crop.X1, crop.X2);
        double b = Math.Min(crop.Y1, crop.Y2), t = Math.Max(crop.Y1, crop.Y2);
        bool Inside(double x, double y) => x >= l && x <= r && y >= b && y <= t;
        var items = new List<VectorItem>(v.Items.Count);
        foreach (var item in v.Items)
        {
            switch (item)
            {
                case VectorLine line:
                {
                    var run = new List<double>();
                    void Flush()
                    {
                        if (run.Count >= 4) items.Add(line with { Points = [.. run] });
                        run = [];
                    }
                    var p = line.Points;
                    for (var i = 0; i + 3 < p.Length; i += 2)
                    {
                        if (!Clip(p[i], p[i + 1], p[i + 2], p[i + 3], l, b, r, t, out var a))
                        {
                            Flush();
                            continue;
                        }
                        // Продолжение той же ломаной — если отрезок начинается там, где кончился прежний
                        if (run.Count >= 2 && (run[^2] != a.X1 || run[^1] != a.Y1)) Flush();
                        if (run.Count == 0) { run.Add(a.X1); run.Add(a.Y1); }
                        run.Add(a.X2); run.Add(a.Y2);
                    }
                    Flush();
                    break;
                }
                case VectorFill { Rects.Length: > 0 } fill:
                {
                    var rects = new List<double>();
                    for (var i = 0; i + 3 < fill.Rects.Length; i += 4)
                    {
                        var x1 = Math.Max(Math.Min(fill.Rects[i], fill.Rects[i + 2]), l);
                        var x2 = Math.Min(Math.Max(fill.Rects[i], fill.Rects[i + 2]), r);
                        var y1 = Math.Max(Math.Min(fill.Rects[i + 1], fill.Rects[i + 3]), b);
                        var y2 = Math.Min(Math.Max(fill.Rects[i + 1], fill.Rects[i + 3]), t);
                        if (x2 > x1 && y2 > y1) rects.AddRange([x1, y1, x2, y2]);
                    }
                    if (rects.Count > 0) items.Add(fill with { Rects = [.. rects] });
                    break;
                }
                case VectorFill fill:
                {
                    double sx = 0, sy = 0;
                    var n = fill.Polygon.Length / 2;
                    for (var i = 0; i < n; i++) { sx += fill.Polygon[2 * i]; sy += fill.Polygon[2 * i + 1]; }
                    if (n > 0 && Inside(sx / n, sy / n)) items.Add(fill);
                    break;
                }
                case VectorText text when Inside(text.X, text.Y):
                    items.Add(text);
                    break;
            }
        }
        return new SheetVector(new RectMm(l, b, r, t), 0, items);
    }

    /// <summary>Отрезок внутри прямоугольника (Лианг — Барски); false — целиком снаружи.</summary>
    private static bool Clip(double x1, double y1, double x2, double y2, double l, double b, double r, double t,
        out (double X1, double Y1, double X2, double Y2) result)
    {
        double t0 = 0, t1 = 1, dx = x2 - x1, dy = y2 - y1;
        result = default;
        foreach (var (pp, q) in new[] { (-dx, x1 - l), (dx, r - x1), (-dy, y1 - b), (dy, t - y1) })
        {
            if (pp == 0) { if (q < 0) return false; continue; }
            var u = q / pp;
            if (pp < 0) { if (u > t1) return false; if (u > t0) t0 = u; }
            else { if (u < t0) return false; if (u < t1) t1 = u; }
        }
        result = (x1 + t0 * dx, y1 + t0 * dy, x1 + t1 * dx, y1 + t1 * dy);
        return true;
    }
}
