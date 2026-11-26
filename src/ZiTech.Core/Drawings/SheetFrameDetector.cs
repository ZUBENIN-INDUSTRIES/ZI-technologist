namespace ZiTech.Core.Drawings;

/// <summary>
/// Запасной путь «Без рамки», когда КОМПАС не назвал листы (или они не легли в габарит): рамки ищутся в векторном снимке.
/// Внутренняя рамка — прямоугольник из толстых (основных) линий; лист — она с полями 20/5/5/5 мм; основная надпись —
/// по самой верхней толстой горизонтали, что упирается в правую сторону рамки не выше 60 мм от низа (без неё прямоугольник —
/// контур вида, не рамка).
/// </summary>
public static class SheetFrameDetector
{
    /// <summary>Толщина основной линии, от которой линия считается линией рамки, мм.</summary>
    public const double ThickMm = 0.35;
    private const double Tol = 1;
    private const double MinSide = 60;
    /// <summary>Меньшая сторона листа не меньше A5, мм.</summary>
    private const double MinSheet = 145;

    private readonly record struct Seg(double Fixed, double A, double B);

    /// <summary>Оформление листов, найденных в <paramref name="v"/>; null — рамки не нашлось.</summary>
    public static SheetFrame? Detect(SheetVector v)
    {
        var hor = new List<Seg>();
        var ver = new List<Seg>();
        foreach (var line in v.Items.OfType<VectorLine>())
        {
            if (line.WidthMm < ThickMm) continue;
            var p = line.Points;
            for (var i = 0; i + 3 < p.Length; i += 2)
            {
                double x1 = p[i], y1 = p[i + 1], x2 = p[i + 2], y2 = p[i + 3];
                if (Math.Abs(y1 - y2) < 0.05 && Math.Abs(x2 - x1) > 1) hor.Add(new((y1 + y2) / 2, Math.Min(x1, x2), Math.Max(x1, x2)));
                else if (Math.Abs(x1 - x2) < 0.05 && Math.Abs(y2 - y1) > 1) ver.Add(new((x1 + x2) / 2, Math.Min(y1, y2), Math.Max(y1, y2)));
            }
        }
        hor = Merge(hor);
        ver = Merge(ver);
        var longV = ver.Where(v => v.B - v.A >= MinSide).ToList();

        // Склеенные линии могут выходить за угол рамки (доп. графы в поле подшивки продолжают её низ влево),
        // поэтому стороны проверяются покрытием, а углы берутся по паре вертикалей
        bool Covered(List<Seg> segs, double at, double a, double b) =>
            segs.Any(s => Math.Abs(s.Fixed - at) < Tol && s.A <= a + Tol && s.B >= b - Tol);

        var frames = new List<RectMm>();
        foreach (var left in longV)
            foreach (var right in longV)
            {
                if (right.Fixed - left.Fixed < MinSide) continue;
                if (Math.Abs(left.A - right.A) > Tol || Math.Abs(left.B - right.B) > Tol) continue;
                double y1 = Math.Max(left.A, right.A), y2 = Math.Min(left.B, right.B);
                if (!Covered(hor, y1, left.Fixed, right.Fixed) || !Covered(hor, y2, left.Fixed, right.Fixed)) continue;
                // Координаты EMF — с шагом в доли пикселя: до 0,1 мм
                frames.Add(new RectMm(Math.Round(left.Fixed, 1), Math.Round(y1, 1), Math.Round(right.Fixed, 1), Math.Round(y2, 1)));
            }
        // Самые большие, не вложенные друг в друга и не пересекающиеся — по рамке на лист
        var chosen = new List<RectMm>();
        foreach (var f in frames.OrderByDescending(f => f.Width * f.Height))
            if (!chosen.Any(c => SheetFrame.Intersects(SheetFrame.Grow(c, -Tol), SheetFrame.Grow(f, -Tol)))) chosen.Add(f);
        if (chosen.Count == 0) return null;

        var pages = new List<SheetPage>();
        foreach (var inner in chosen.OrderBy(f => f.X1).ThenBy(f => f.Y1))
        {
            var sheet = new RectMm(inner.X1 - SheetFrame.LeftMm, inner.Y1 - SheetFrame.EdgeMm, inner.X2 + SheetFrame.EdgeMm, inner.Y2 + SheetFrame.EdgeMm);
            if (Math.Min(sheet.Width, sheet.Height) < MinSheet) continue;
            // Без верхней линии основной надписи у правой стороны — это контур вида, а не рамка
            var stamp = hor.Where(h => Math.Abs(h.B - inner.X2) < Tol && h.B - h.A >= 100 && h.Fixed > inner.Y1 + 5 && h.Fixed <= inner.Y1 + 60.5)
                .Select(h => (double?)(h.Fixed - inner.Y1)).Max();
            if (stamp is not { } height) continue;
            pages.Add(SheetPage.Create(sheet, Math.Round(height, 1)));
        }
        return SheetFrame.ForPages(pages);
    }

    /// <summary>Склеить лежащие на одной прямой отрезки, что перекрываются или стыкуются.</summary>
    private static List<Seg> Merge(List<Seg> segs)
    {
        var result = new List<Seg>();
        foreach (var g in segs.OrderBy(s => s.Fixed).ThenBy(s => s.A))
        {
            var i = result.FindLastIndex(r => Math.Abs(r.Fixed - g.Fixed) < 0.1 && g.A <= r.B + 0.5);
            if (i >= 0) result[i] = result[i] with { B = Math.Max(result[i].B, g.B) };
            else result.Add(g);
        }
        return result;
    }
}
