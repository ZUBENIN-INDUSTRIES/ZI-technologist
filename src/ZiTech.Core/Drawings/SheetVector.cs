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
