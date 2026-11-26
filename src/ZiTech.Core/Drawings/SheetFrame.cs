using System.Text.Json.Serialization;

namespace ZiTech.Core.Drawings;

/// <summary>Где на листе графа 26 (обозначение документа, повёрнутое) по ГОСТ 2.104.</summary>
public enum Graph26Place
{
    /// <summary>В левом верхнем углу рамки, 70×14 мм: горизонтальные листы и A4.</summary>
    TopLeft,
    /// <summary>В правом верхнем углу рамки, 14×70 мм вдоль правой стороны: вертикальные листы больше A4.</summary>
    TopRight,
    /// <summary>Графы нет.</summary>
    None,
}

/// <summary>Один лист чертежа: где он лежит в габарите документа, высота основной надписи и место графы 26.</summary>
public sealed class SheetPage
{
    /// <summary>Лист, мм (в нём лежит рамка).</summary>
    public RectMm Sheet { get; set; }
    /// <summary>Высота основной надписи: 55 мм — форма 1 (первый лист), 15 — форма 2а (последующие).</summary>
    public double StampHeightMm { get; set; } = 55;
    /// <summary>Графа 26; нет в старом файле — левый верхний угол.</summary>
    public Graph26Place Graph26 { get; set; }

    /// <summary>Лист <paramref name="sheet"/> с графой 26 там, где её ставит ГОСТ 2.104 для этой ориентации и формата.</summary>
    public static SheetPage Create(RectMm sheet, double stampHeightMm = 55)
    {
        var s = SheetFrame.Norm(sheet);
        var a4 = Math.Abs(s.Width - 210) < 1 && Math.Abs(s.Height - 297) < 1;
        return new SheetPage
        {
            Sheet = s, StampHeightMm = stampHeightMm,
            Graph26 = s.Height > s.Width + 1 && !a4 ? Graph26Place.TopRight : Graph26Place.TopLeft,
        };
    }

    /// <summary>Внутренняя рамка.</summary>
    [JsonIgnore]
    public RectMm Inner
    {
        get
        {
            var s = SheetFrame.Norm(Sheet);
            return new(s.X1 + SheetFrame.LeftMm, s.Y1 + SheetFrame.EdgeMm, s.X2 - SheetFrame.EdgeMm, s.Y2 - SheetFrame.EdgeMm);
        }
    }

    /// <summary>Основная надпись.</summary>
    [JsonIgnore]
    public RectMm Stamp
    {
        get
        {
            var i = Inner;
            return new(Math.Max(i.X1, i.X2 - SheetFrame.StampWidthMm), i.Y1, i.X2, i.Y1 + StampHeightMm);
        }
    }

    /// <summary>Графа 26 (вырожденный прямоугольник, если её нет).</summary>
    [JsonIgnore]
    public RectMm Graph26Rect
    {
        get
        {
            var i = Inner;
            return Graph26 switch
            {
                Graph26Place.TopRight => new(i.X2 - SheetFrame.TopLeftHeightMm, i.Y2 - SheetFrame.TopLeftWidthMm, i.X2, i.Y2),
                Graph26Place.None => new(i.X1, i.Y2, i.X1, i.Y2),
                _ => new(i.X1, i.Y2 - SheetFrame.TopLeftHeightMm, i.X1 + SheetFrame.TopLeftWidthMm, i.Y2),
            };
        }
    }

    /// <summary>Где чертёж может быть: внутренняя рамка без её линий.</summary>
    [JsonIgnore]
    public RectMm Allowed => SheetFrame.Grow(Inner, -SheetFrame.PadMm);

    /// <summary>Лист с запасом на линию его края: всё в нём вне <see cref="Allowed"/> — оформление.</summary>
    [JsonIgnore]
    public RectMm Outer => SheetFrame.Grow(Sheet, SheetFrame.PadMm);

    /// <summary>Блоки оформления внутри рамки, с запасом на линии.</summary>
    [JsonIgnore]
    public RectMm[] Blocks => Graph26 == Graph26Place.None
        ? [SheetFrame.Grow(Stamp, SheetFrame.PadMm)]
        : [SheetFrame.Grow(Stamp, SheetFrame.PadMm), SheetFrame.Grow(Graph26Rect, SheetFrame.PadMm)];

    /// <summary>Точка в оформлении этого листа.</summary>
    public bool IsDecor(double x, double y) =>
        SheetFrame.Contains(Outer, x, y) && (!SheetFrame.Contains(Allowed, x, y) || Blocks.Any(b => SheetFrame.Contains(b, x, y)));
}

/// <summary>
/// Оформление листов КОМПАС по ЕСКД (ГОСТ 2.104, 2.301) — то, чего «Без рамки» не выводит никогда: на каждом листе всё
/// вне внутренней рамки (поле подшивки с дополнительными графами слева, края листа, сама рамка), основная надпись в правом
/// нижнем углу рамки и графа 26 (<see cref="Graph26Place"/>). Что лежит вне листов (виды, вынесенные за лист), — чертёж.
/// Объекты <see cref="Keep"/> (ТТ, знак шероховатости) и надписи размеров остаются, даже если заходят в основную надпись.
/// Первый лист — <see cref="Sheet"/>, <see cref="StampHeightMm"/>, <see cref="Graph26"/> (так он записан и в файлах 0.2.3),
/// остальные — <see cref="More"/>.
/// </summary>
public sealed class SheetFrame
{
    /// <summary>Поле подшивки слева, мм.</summary>
    public const double LeftMm = 20;
    /// <summary>Поле сверху, справа и снизу, мм.</summary>
    public const double EdgeMm = 5;
    /// <summary>Ширина основной надписи, мм.</summary>
    public const double StampWidthMm = 185;
    /// <summary>Графа 26: длина и высота, мм (на вертикальном листе больше A4 повёрнута — 14×70).</summary>
    public const double TopLeftWidthMm = 70, TopLeftHeightMm = 14;
    /// <summary>Запас на толщину линий оформления, мм (основная линия до 1 мм).</summary>
    public const double PadMm = 0.6;

    /// <summary>Первый лист, мм (в нём лежит рамка).</summary>
    public RectMm Sheet { get; set; }
    /// <summary>Высота основной надписи первого листа: 55 мм — форма 1, 15 — форма 2а.</summary>
    public double StampHeightMm { get; set; } = 55;
    /// <summary>Графа 26 первого листа; нет в старом файле — левый верхний угол.</summary>
    public Graph26Place Graph26 { get; set; }
    /// <summary>Остальные листы многолистового чертежа; null — лист один.</summary>
    public List<SheetPage>? More { get; set; }
    /// <summary>Что оставить, даже если заходит в оформление: блоки ТТ, знак неуказанной шероховатости.</summary>
    public List<RectMm> Keep { get; set; } = [];
    /// <summary>Знак «в остальном», перенесённый к чертежу: откуда (мм листа); null — не переносился.</summary>
    public RectMm? Moved { get; set; }
    /// <summary>Сдвиг перенесённого знака, мм.</summary>
    public double MoveDx { get; set; }
    /// <summary>Сдвиг перенесённого знака, мм.</summary>
    public double MoveDy { get; set; }

    /// <summary>Все листы по порядку.</summary>
    [JsonIgnore]
    public IReadOnlyList<SheetPage> Pages =>
        [new SheetPage { Sheet = Sheet, StampHeightMm = StampHeightMm, Graph26 = Graph26 }, .. More ?? []];

    /// <summary>Внутренняя рамка первого листа.</summary>
    [JsonIgnore]
    public RectMm Inner => Pages[0].Inner;

    /// <summary>Основная надпись первого листа.</summary>
    [JsonIgnore]
    public RectMm Stamp => Pages[0].Stamp;

    /// <summary>Графа 26 первого листа.</summary>
    [JsonIgnore]
    public RectMm TopLeft => Pages[0].Graph26Rect;

    /// <summary>Где чертёж может быть на первом листе: внутренняя рамка без её линий.</summary>
    [JsonIgnore]
    public RectMm Allowed => Pages[0].Allowed;

    /// <summary>Блоки оформления внутри рамок всех листов, с запасом на линии.</summary>
    [JsonIgnore]
    public RectMm[] Blocks => Pages.SelectMany(p => p.Blocks).ToArray();

    /// <summary>Точка в оформлении какого-либо листа (вне листов — чертёж).</summary>
    public bool IsDecor(double x, double y) => Pages.Any(p => p.IsDecor(x, y));

    /// <summary>Все листы лежат в <paramref name="gabarit"/> (с допуском 1 мм).</summary>
    public bool FitsIn(RectMm gabarit)
    {
        var g = Grow(gabarit, 1);
        return Pages.All(p => Contains(g, p.Sheet.X1, p.Sheet.Y1) && Contains(g, p.Sheet.X2, p.Sheet.Y2));
    }

    /// <summary>Оформление по листам <paramref name="pages"/> (первый — основной); null — листов нет или лист меньше рамки.</summary>
    public static SheetFrame? ForPages(IReadOnlyList<SheetPage> pages)
    {
        if (pages.Count == 0 || pages.Any(p => p.Sheet.Width < LeftMm + EdgeMm + 50 || p.Sheet.Height < 2 * EdgeMm + 50)) return null;
        return new SheetFrame
        {
            Sheet = Norm(pages[0].Sheet), StampHeightMm = pages[0].StampHeightMm, Graph26 = pages[0].Graph26,
            More = pages.Count > 1 ? pages.Skip(1).ToList() : null,
        };
    }

    /// <summary>
    /// Оформление листа <paramref name="gabarit"/> (габарит документа = лист) формата <paramref name="formatW"/>×<paramref name="formatH"/>
    /// в любой ориентации. null — габарит не совпал с листом (тогда — <see cref="Row"/> по листам из КОМПАС или
    /// <see cref="SheetFrameDetector"/> по векторному снимку).
    /// </summary>
    public static SheetFrame? ForSheet(RectMm gabarit, double formatW, double formatH, double stampHeightMm = 55)
    {
        var g = Norm(gabarit);
        bool Same(double a, double b) => Math.Abs(a - b) < 1;
        if (!(Same(g.Width, formatW) && Same(g.Height, formatH)) && !(Same(g.Width, formatH) && Same(g.Height, formatW))) return null;
        return ForPages([SheetPage.Create(g, stampHeightMm)]);
    }

    /// <summary>
    /// Листы чертежа КОМПАС в габарите документа: идут слева направо вплотную, низом на y = 0 (проверено на КОМПАС v23:
    /// A3 + A4 → габарит 630×297, A3 + A4 + A2 → 1224×420). <paramref name="sizes"/> — ширина, высота листа в его
    /// ориентации и высота основной надписи.
    /// </summary>
    public static List<SheetPage> Row(IEnumerable<(double Width, double Height, double StampHeightMm)> sizes)
    {
        var pages = new List<SheetPage>();
        double x = 0;
        foreach (var (w, h, stamp) in sizes)
        {
            pages.Add(SheetPage.Create(new RectMm(x, 0, x + w, h), stamp));
            x += w;
        }
        return pages;
    }

    internal static RectMm Norm(RectMm r) =>
        new(Math.Min(r.X1, r.X2), Math.Min(r.Y1, r.Y2), Math.Max(r.X1, r.X2), Math.Max(r.Y1, r.Y2));

    /// <summary>Прямоугольник, расширенный на <paramref name="d"/> мм во все стороны (отрицательное — сужен).</summary>
    public static RectMm Grow(RectMm r, double d)
    {
        var n = Norm(r);
        return new(n.X1 - d, n.Y1 - d, n.X2 + d, n.Y2 + d);
    }

    /// <summary>Точка внутри (границы включены).</summary>
    public static bool Contains(RectMm r, double x, double y)
    {
        var n = Norm(r);
        return x >= n.X1 && x <= n.X2 && y >= n.Y1 && y <= n.Y2;
    }

    /// <summary>Прямоугольники пересекаются.</summary>
    public static bool Intersects(RectMm a, RectMm b)
    {
        var p = Norm(a); var q = Norm(b);
        return p.X1 <= q.X2 && q.X1 <= p.X2 && p.Y1 <= q.Y2 && q.Y1 <= p.Y2;
    }

    /// <summary>Объединение.</summary>
    public static RectMm Union(RectMm a, RectMm b)
    {
        var p = Norm(a); var q = Norm(b);
        return new(Math.Min(p.X1, q.X1), Math.Min(p.Y1, q.Y1), Math.Max(p.X2, q.X2), Math.Max(p.Y2, q.Y2));
    }

    /// <summary>
    /// Куда перенести знак «в остальном» <paramref name="sign"/>, если он далеко (дальше <paramref name="nearMm"/>) от
    /// чертежа <paramref name="content"/>: в правый верхний угол чертежа, если там пусто (<paramref name="isEmpty"/>),
    /// иначе — над ним, по правому краю. null — знак рядом, переносить не нужно.
    /// </summary>
    public static RectMm? PlaceSign(RectMm content, RectMm sign, double nearMm, Func<RectMm, bool> isEmpty)
    {
        var c = Norm(content); var s = Norm(sign);
        if (Intersects(Grow(c, nearMm), s)) return null;
        var inside = new RectMm(c.X2 - s.Width, c.Y2 - s.Height, c.X2, c.Y2);
        if (s.Width < c.Width && s.Height < c.Height && isEmpty(Grow(inside, 1))) return inside;
        const double gap = 2;
        return new RectMm(c.X2 - s.Width, c.Y2 + gap, c.X2, c.Y2 + gap + s.Height);
    }
}

/// <summary>Векторный снимок без оформления листа.</summary>
public static class SheetFrameFilter
{
    /// <summary>
    /// Без рамки, основной надписи, графы 26 и всего вне рамки: ломаные режутся по этим областям, надписи и заливки
    /// выпадают по точке привязки (середине); в основной надписи и графе 26 остаются лежащие в <see cref="SheetFrame.Keep"/>
    /// и <paramref name="keep"/> (надписи размеров), вне рамки — ничего. Перенесённый знак «в остальном» сдвигается (<see cref="SheetFrame.Moved"/>).
    /// </summary>
    public static SheetVector WithoutFrame(this SheetVector v, SheetFrame frame, IEnumerable<RectMm>? keep = null)
    {
        var protect = frame.Keep.Concat(keep ?? []).Select(r => SheetFrame.Grow(r, 1)).ToArray();
        bool Kept(double x, double y) => protect.Any(r => SheetFrame.Contains(r, x, y));
        var pages = frame.Pages;
        // На листе вне рамки — ничего; в основной надписи и графе 26 — только защищённое; вне листов — всё
        bool Drop(double x, double y) => pages.Any(p => SheetFrame.Contains(p.Outer, x, y)
            && (!SheetFrame.Contains(p.Allowed, x, y) || (p.Blocks.Any(r => SheetFrame.Contains(r, x, y)) && !Kept(x, y))));
        var items = new List<VectorItem>(v.Items.Count);
        foreach (var item in v.Items)
        {
            switch (item)
            {
                case VectorLine line:
                    foreach (var piece in Split(line.Points, pages)) items.Add(line with { Points = piece });
                    break;
                case VectorFill { Rects.Length: > 0 } fill:
                {
                    var rects = new List<double>();
                    for (var i = 0; i + 3 < fill.Rects.Length; i += 4)
                        if (!Drop((fill.Rects[i] + fill.Rects[i + 2]) / 2, (fill.Rects[i + 1] + fill.Rects[i + 3]) / 2))
                            rects.AddRange(fill.Rects.AsSpan(i, 4).ToArray());
                    if (rects.Count > 0) items.Add(fill with { Rects = [.. rects] });
                    break;
                }
                case VectorFill fill:
                {
                    var (cx, cy) = Center(fill.Polygon);
                    if (fill.Polygon.Length >= 2 && !Drop(cx, cy)) items.Add(fill);
                    break;
                }
                case VectorText text when !Drop(text.X, text.Y):
                    items.Add(text);
                    break;
            }
        }
        if (frame.Moved is { } from && (frame.MoveDx != 0 || frame.MoveDy != 0))
        {
            var area = SheetFrame.Grow(from, 0.5);
            double dx = frame.MoveDx, dy = frame.MoveDy;
            for (var i = 0; i < items.Count; i++)
            {
                items[i] = items[i] switch
                {
                    VectorLine l when SheetFrame.Contains(area, l.Points[0], l.Points[1]) => l with { Points = Shift(l.Points, dx, dy) },
                    VectorFill { Rects.Length: > 0 } f when SheetFrame.Contains(area, (f.Rects[0] + f.Rects[2]) / 2, (f.Rects[1] + f.Rects[3]) / 2)
                        => f with { Rects = Shift(f.Rects, dx, dy) },
                    VectorFill f when f.Polygon.Length >= 2 && Center(f.Polygon) is var (cx, cy) && SheetFrame.Contains(area, cx, cy)
                        => f with { Polygon = Shift(f.Polygon, dx, dy) },
                    VectorText t when SheetFrame.Contains(area, t.X, t.Y) => t with { X = t.X + dx, Y = t.Y + dy },
                    var other => other,
                };
            }
        }
        return v with { Items = items };
    }

    private static double[] Shift(double[] p, double dx, double dy)
    {
        var r = new double[p.Length];
        for (var i = 0; i + 1 < p.Length; i += 2) { r[i] = p[i] + dx; r[i + 1] = p[i + 1] + dy; }
        return r;
    }

    private static (double X, double Y) Center(double[] p)
    {
        double sx = 0, sy = 0;
        var n = p.Length / 2;
        for (var i = 0; i < n; i++) { sx += p[2 * i]; sy += p[2 * i + 1]; }
        return n == 0 ? (double.NaN, double.NaN) : (sx / n, sy / n);
    }

    /// <summary>Куски ломаной вне оформления листов <paramref name="pages"/> (вне листов всё остаётся).</summary>
    private static List<double[]> Split(double[] p, IReadOnlyList<SheetPage> pages)
    {
        var result = new List<double[]>();
        var run = new List<double>();
        void Flush()
        {
            if (run.Count >= 4) result.Add([.. run]);
            run = [];
        }
        static List<(double A, double B)> Cut(List<(double A, double B)> spans, double a, double b)
        {
            if (b <= a) return spans;
            var next = new List<(double, double)>();
            foreach (var (s, e) in spans)
            {
                if (b <= s || a >= e) { next.Add((s, e)); continue; }
                if (a > s) next.Add((s, a));
                if (b < e) next.Add((b, e));
            }
            return next;
        }
        for (var i = 0; i + 3 < p.Length; i += 2)
        {
            double x1 = p[i], y1 = p[i + 1], x2 = p[i + 2], y2 = p[i + 3];
            var spans = new List<(double A, double B)> { (0, 1) };
            var point = x1 == x2 && y1 == y2;
            foreach (var page in pages)
            {
                if (Span(x1, y1, x2, y2, page.Outer) is not { } onSheet) continue;
                if (point)
                {
                    if (page.IsDecor(x1, y1)) spans.Clear();
                    continue;
                }
                // На листе остаётся только часть внутри рамки и вне основной надписи и графы 26
                if (Span(x1, y1, x2, y2, page.Allowed) is { } inside && inside.B > inside.A)
                {
                    spans = Cut(spans, onSheet.A, inside.A);
                    spans = Cut(spans, inside.B, onSheet.B);
                }
                else spans = Cut(spans, onSheet.A, onSheet.B);
                foreach (var b in page.Blocks)
                    if (Span(x1, y1, x2, y2, b) is { } block) spans = Cut(spans, block.A, block.B);
            }
            var whole = spans.Count == 1 && spans[0].A == 0 && spans[0].B == 1;
            foreach (var (s, e) in spans)
            {
                if (e - s < 1e-9 && !point) continue;
                double ax = x1 + s * (x2 - x1), ay = y1 + s * (y2 - y1), bx = x1 + e * (x2 - x1), by = y1 + e * (y2 - y1);
                if (run.Count >= 2 && (run[^2] != ax || run[^1] != ay)) Flush();
                if (run.Count == 0) { run.Add(ax); run.Add(ay); }
                run.Add(bx); run.Add(by);
            }
            if (!whole) Flush();
        }
        Flush();
        return result;
    }

    /// <summary>Часть отрезка (параметры 0…1) внутри прямоугольника (Лианг — Барски); null — снаружи.</summary>
    private static (double A, double B)? Span(double x1, double y1, double x2, double y2, RectMm rect)
    {
        var r = SheetFrame.Norm(rect);
        double t0 = 0, t1 = 1, dx = x2 - x1, dy = y2 - y1;
        foreach (var (pp, q) in new[] { (-dx, x1 - r.X1), (dx, r.X2 - x1), (-dy, y1 - r.Y1), (dy, r.Y2 - y1) })
        {
            if (pp == 0) { if (q < 0) return null; continue; }
            var u = q / pp;
            if (pp < 0) { if (u > t1) return null; if (u > t0) t0 = u; }
            else { if (u < t0) return null; if (u < t1) t1 = u; }
        }
        return t1 > t0 || (dx == 0 && dy == 0) ? (t0, t1) : null;
    }
}
