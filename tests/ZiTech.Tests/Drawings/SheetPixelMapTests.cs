using ZiTech.Core.Drawings;

namespace ZiTech.Tests.Drawings;

/// <summary>Карта «мм листа ↔ пиксели PNG» — числа из исследования (docs/research/kompas-dimensions.md, п. 3).</summary>
public sealed class SheetPixelMapTests
{
    private static readonly RectMm A3 = new(0, 0, 420, 297);

    /// <summary>overlay-200.png: A3, 200 dpi → 3316×2347, поле 4,46 и 4,21 px.</summary>
    [Fact]
    public void Dpi200_margin_matches_research()
    {
        var m = new SheetPixelMap(A3, 200, 3316, 2347);
        Assert.Equal(200 / 25.4, m.PixelsPerMm, 9);
        Assert.Equal(4.46, m.OffsetX, 2);
        Assert.Equal(4.21, m.OffsetY, 2);
    }

    [Fact]
    public void Sheet_corners_map_to_picture_corners_with_y_down()
    {
        var m = new SheetPixelMap(A3, 200, 3316, 2347);
        var (x0, y0) = m.ToPixel(0, 0);          // низ-лево листа → низ-лево картинки
        Assert.Equal(4.46, x0, 2);
        Assert.Equal(2347 - 4.21, y0, 2);
        var (x1, y1) = m.ToPixel(420, 297);      // верх-право листа → верх-право картинки
        Assert.Equal(3316 - 4.46, x1, 2);
        Assert.Equal(4.21, y1, 2);
        var (cx, cy) = m.ToPixel(210, 148.5);    // центр — центр
        Assert.Equal(1658, cx, 6);
        Assert.Equal(1173.5, cy, 6);
    }

    /// <summary>Поле ≈0,5 мм с каждой стороны: размеры PNG для 100/200/300 dpi; формула от dpi не зависит.</summary>
    [Theory]
    [InlineData(100, 1658, 1173)]
    [InlineData(200, 3316, 2347)]
    [InlineData(300, 4973, 3520)]
    public void Any_dpi_point_round_trips_and_margin_is_about_half_mm(double dpi, int w, int h)
    {
        var m = new SheetPixelMap(A3, dpi, w, h);
        Assert.InRange(m.OffsetX / m.PixelsPerMm, 0.3, 0.7);
        Assert.InRange(m.OffsetY / m.PixelsPerMm, 0.3, 0.7);
        var (px, py) = m.ToPixel(123.4, 56.7);
        Assert.Equal(m.OffsetX + 123.4 * dpi / 25.4, px, 9);
        Assert.Equal(h - m.OffsetY - 56.7 * dpi / 25.4, py, 9);
        var (x, y) = m.ToMm(px, py);
        Assert.Equal(123.4, x, 9);
        Assert.Equal(56.7, y, 9);
    }

    /// <summary>Объект за краем листа расширяет габарит: считаем от габарита документа, не от формата.</summary>
    [Fact]
    public void Gabarit_with_negative_origin()
    {
        var g = new RectMm(-30, -30, 420, 297);
        var k = 200 / 25.4;
        int w = (int)Math.Round(451 * k), h = (int)Math.Round(328 * k);
        var m = new SheetPixelMap(g, 200, w, h);
        var (px, py) = m.ToPixel(-30, -30);
        Assert.Equal(m.OffsetX, px, 9);
        Assert.Equal(h - m.OffsetY, py, 9);
        var (x0, _) = m.ToPixel(0, 0);
        Assert.Equal(m.OffsetX + 30 * k, x0, 9);
    }

    [Fact]
    public void Rect_flips_y_and_applies_padding()
    {
        var m = new SheetPixelMap(A3, 200, 3316, 2347);
        var r = m.ToPixelRect(new RectMm(100, 50, 120, 55));
        var (l, b) = m.ToPixel(100, 50);
        var (rr, t) = m.ToPixel(120, 55);
        Assert.Equal((l, t, rr, b), (r.Left, r.Top, r.Right, r.Bottom));
        Assert.True(r.Top < r.Bottom);
        Assert.Equal(20 * m.PixelsPerMm, r.Width, 9);
        Assert.Equal(5 * m.PixelsPerMm, r.Height, 9);

        var padded = m.ToPixelRect(new RectMm(120, 55, 100, 50), padMm: 0.5);   // углы в любом порядке
        Assert.Equal(r.Left - 0.5 * m.PixelsPerMm, padded.Left, 9);
        Assert.Equal(r.Bottom + 0.5 * m.PixelsPerMm, padded.Bottom, 9);
    }

    [Fact]
    public void HitTest_center_of_each_label_finds_its_dimension()
    {
        var m = new SheetPixelMap(A3, 200, 3316, 2347);
        var rects = new[]
        {
            new SketchDimensionRect(11, new RectMm(100, 200, 112, 204)),
            new SketchDimensionRect(12, new RectMm(150, 200, 162, 204)),
            new SketchDimensionRect(13, new RectMm(300, 40, 304, 52)),
        };
        foreach (var r in rects)
        {
            var (px, py) = m.ToPixel((r.Rect.X1 + r.Rect.X2) / 2, (r.Rect.Y1 + r.Rect.Y2) / 2);
            Assert.Equal(r.Id, m.HitTest(px, py, rects));
        }
        var (ex, ey) = m.ToPixel(10, 10);
        Assert.Null(m.HitTest(ex, ey, rects));
    }

    /// <summary>Наклонная надпись: осевой габарит перекрывает соседа — берётся наименьший по площади.</summary>
    [Fact]
    public void HitTest_overlap_takes_smaller_rectangle()
    {
        var m = new SheetPixelMap(A3, 200, 3316, 2347);
        var rects = new[]
        {
            new SketchDimensionRect(1, new RectMm(100, 100, 130, 130)),   // большой (надпись под 45°)
            new SketchDimensionRect(2, new RectMm(110, 110, 120, 114)),   // маленький внутри
        };
        var (px, py) = m.ToPixel(115, 112);
        Assert.Equal(2, m.HitTest(px, py, rects));
        (px, py) = m.ToPixel(125, 125);
        Assert.Equal(1, m.HitTest(px, py, rects));
    }

    [Fact]
    public void HitTest_padding_in_mm()
    {
        var m = new SheetPixelMap(A3, 200, 3316, 2347);
        var rects = new[] { new SketchDimensionRect(5, new RectMm(100, 100, 110, 104)) };
        var (px, py) = m.ToPixel(110.8, 102);
        Assert.Equal(5, m.HitTest(px, py, rects));               // запас 1 мм по умолчанию
        Assert.Null(m.HitTest(px, py, rects, padMm: 0.5));
        (px, py) = m.ToPixel(111.5, 102);
        Assert.Null(m.HitTest(px, py, rects));
    }

    [Fact]
    public void Source_builds_map_and_collects_rects_from_snapshot()
    {
        var snap = new DrawingSnapshot(@"C:\d\shaft.cdw", A3,
        [
            Dim(1, new RectMm(10, 10, 20, 14)),
            Dim(2, null),
            Dim(3, new RectMm(30, 10, 40, 14)),
        ], DateTime.UtcNow);
        var src = SketchDrawingSource.From(snap, 200);
        Assert.Equal((@"C:\d\shaft.cdw", 200d, A3), (src.CdwPath, src.Dpi, src.DocumentGabarit));
        Assert.Equal([1L, 3L], src.Dimensions.Select(d => d.Id));
        var m = src.CreateMap(3316, 2347);
        var (px, py) = m.ToPixel(35, 12);
        Assert.Equal(3, m.HitTest(px, py, src.Dimensions));
    }

    private static DrawingDimension Dim(long id, RectMm? rect) =>
        new(id, 1, DrawingDimensionKind.Linear, 0, 40, "40", "", null, null, "", "", "a" + id, rect);
}
