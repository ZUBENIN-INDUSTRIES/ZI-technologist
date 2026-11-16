using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using ZiTech.Core.Drawings;

namespace ZiTech.App.Views.Sketches;

/// <summary>
/// Векторный снимок листа, подготовленный к рисованию: геометрия в мм от левого верхнего угла снимка (Y вниз),
/// собрана пачками подряд идущих элементов одного стиля. Рисуется под преобразованием «мм → экран», толщина пера
/// каждой пачки = пиксели экрана / масштаб — поэтому на экране линия одной толщины при любом приближении.
/// </summary>
internal sealed class SheetVectorDrawing
{
    private const double GlyphEm = 100;
    /// <summary>Кегль на экране, ниже которого знаки дополнительно обводятся, чтобы не таяли.</summary>
    private const double ThinTextEmPx = 14;

    private abstract record Batch(Geometry Geometry, Brush Brush);
    private sealed record LineBatch(Geometry Geometry, Brush Brush, double ScreenWidth) : Batch(Geometry, Brush);
    private sealed record FillBatch(Geometry Geometry, Brush Brush) : Batch(Geometry, Brush);
    private sealed record TextBatch(Geometry Geometry, Brush Brush, double MinEmMm) : Batch(Geometry, Brush);

    private readonly List<Batch> _batches = [];
    private readonly double _left, _top;

    private SheetVectorDrawing(SheetVector vector)
    {
        var e = vector.Extent;
        _left = e.X1;
        _top = e.Y2;
        Width = e.Width;
        Height = e.Height;
    }

    /// <summary>Ширина снимка, мм.</summary>
    public double Width { get; }
    public double Height { get; }

    /// <summary>Сколько пачек линий, заливок и надписей (для тестов).</summary>
    public (int Lines, int Fills, int Texts) Counts =>
        (_batches.Count(b => b is LineBatch), _batches.Count(b => b is FillBatch), _batches.Count(b => b is TextBatch));

    /// <summary>Толщины линий на экране, px, какие есть в снимке (для тестов).</summary>
    public IReadOnlyList<double> ScreenWidths => _batches.OfType<LineBatch>().Select(b => b.ScreenWidth).Distinct().Order().ToList();

    /// <summary>Мм листа (Y вверх) → мм снимка (Y вниз от левого верхнего угла).</summary>
    public Point ToContent(double x, double y) => new(x - _left, _top - y);

    /// <summary>Мм снимка → мм листа.</summary>
    public (double X, double Y) ToSheet(double cx, double cy) => (cx + _left, _top - cy);

    public static SheetVectorDrawing Build(SheetVector vector)
    {
        var d = new SheetVectorDrawing(vector);
        var brushes = new Dictionary<int, Brush>();
        var fonts = new GlyphSource();
        var i = 0;
        var items = vector.Items;
        while (i < items.Count)
        {
            switch (items[i])
            {
                case VectorLine first:
                {
                    var width = SheetVector.ScreenWidth(first.WidthMm);
                    var g = new StreamGeometry();
                    using (var ctx = g.Open())
                        for (; i < items.Count && items[i] is VectorLine l && l.Rgb == first.Rgb && SheetVector.ScreenWidth(l.WidthMm) == width; i++)
                            d.AddLine(ctx, l.Points);
                    g.Freeze();
                    d._batches.Add(new LineBatch(g, BrushOf(brushes, first.Rgb), width));
                    break;
                }
                case VectorFill first:
                {
                    var g = new StreamGeometry { FillRule = FillRule.Nonzero };
                    using (var ctx = g.Open())
                        for (; i < items.Count && items[i] is VectorFill f && f.Rgb == first.Rgb; i++)
                            d.AddFill(ctx, f);
                    g.Freeze();
                    d._batches.Add(new FillBatch(g, BrushOf(brushes, first.Rgb)));
                    break;
                }
                case VectorText first:
                {
                    var group = new GeometryGroup { FillRule = FillRule.Nonzero };
                    var minEm = double.MaxValue;
                    for (; i < items.Count && items[i] is VectorText t && t.Rgb == first.Rgb; i++)
                        if (fonts.Glyphs(t, d.ToContent(t.X, t.Y), out var em) is { } glyphs)
                        {
                            group.Children.Add(glyphs);
                            minEm = Math.Min(minEm, em);
                        }
                    if (group.Children.Count == 0) break;
                    group.Freeze();
                    d._batches.Add(new TextBatch(group, BrushOf(brushes, first.Rgb), minEm));
                    break;
                }
                default: i++; break;
            }
        }
        return d;
    }

    private static Brush BrushOf(Dictionary<int, Brush> cache, int rgb)
    {
        if (cache.TryGetValue(rgb, out var b)) return b;
        b = new SolidColorBrush(Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb));
        b.Freeze();
        return cache[rgb] = b;
    }

    private void AddLine(StreamGeometryContext ctx, double[] p)
    {
        if (p.Length < 4) return;
        ctx.BeginFigure(ToContent(p[0], p[1]), isFilled: false, isClosed: false);
        for (var k = 2; k + 1 < p.Length; k += 2) ctx.LineTo(ToContent(p[k], p[k + 1]), isStroked: true, isSmoothJoin: true);
    }

    private void AddFill(StreamGeometryContext ctx, VectorFill f)
    {
        var r = f.Rects;
        for (var k = 0; k + 3 < r.Length; k += 4)
        {
            Point a = ToContent(r[k], r[k + 1]), b = ToContent(r[k + 2], r[k + 3]);
            ctx.BeginFigure(a, isFilled: true, isClosed: true);
            ctx.LineTo(new Point(b.X, a.Y), false, false);
            ctx.LineTo(b, false, false);
            ctx.LineTo(new Point(a.X, b.Y), false, false);
        }
        var p = f.Polygon;
        if (p.Length < 6) return;
        ctx.BeginFigure(ToContent(p[0], p[1]), isFilled: true, isClosed: true);
        for (var k = 2; k + 1 < p.Length; k += 2) ctx.LineTo(ToContent(p[k], p[k + 1]), false, false);
    }

    /// <summary>Нарисовать под уже заданным преобразованием «мм снимка → экран»; <paramref name="scale"/> — px на мм.</summary>
    public void Draw(DrawingContext dc, double scale)
    {
        if (scale <= 0) return;
        var pens = new Dictionary<(Brush, double), Pen>();
        Pen PenOf(Brush brush, double screenWidth)
        {
            if (pens.TryGetValue((brush, screenWidth), out var pen)) return pen;
            pen = new Pen(brush, screenWidth / scale) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
            pen.Freeze();
            return pens[(brush, screenWidth)] = pen;
        }
        foreach (var b in _batches)
        {
            switch (b)
            {
                case LineBatch l: dc.DrawGeometry(null, PenOf(l.Brush, l.ScreenWidth), l.Geometry); break;
                case FillBatch f: dc.DrawGeometry(f.Brush, null, f.Geometry); break;
                case TextBatch t:
                    // Мелкий текст: штрихи знака тоньше пикселя — обводим, чтобы надпись читалась и в «вписать».
                    dc.DrawGeometry(t.Brush, t.MinEmMm * scale < ThinTextEmPx ? PenOf(t.Brush, 0.4) : null, t.Geometry);
                    break;
            }
        }
    }

    /// <summary>Контуры знаков: шрифт по <see cref="VectorFont"/> с заменой отсутствующего, кэш знаков на кегле 100.</summary>
    private sealed class GlyphSource
    {
        private sealed record Face(Typeface Typeface, FontMetrics? Metrics, bool SymbolFallback);

        private readonly Dictionary<(string, bool, int), Face> _faces = [];
        private readonly Dictionary<(Face, string), (Geometry Geometry, double Baseline)> _glyphs = [];

        public Geometry? Glyphs(VectorText t, Point origin, out double emMm)
        {
            var face = FaceOf(t.Font);
            var m = face.Metrics;
            emMm = t.Font.HeightMm < 0 ? -t.Font.HeightMm
                : t.Font.HeightMm * (m is { CellHeight: > 0 } ? m.UnitsPerEm / m.CellHeight : 0.8);
            if (emMm <= 0) return null;
            var text = face.SymbolFallback ? FromSymbol(t.Text) : t.Text;
            if (!_glyphs.TryGetValue((face, text), out var glyph))
            {
                var ft = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, face.Typeface, GlyphEm, Brushes.Black, 1.0);
                var g = ft.BuildGeometry(new Point(0, 0));
                g.Freeze();
                _glyphs[(face, text)] = glyph = (g, ft.Baseline);
            }
            if (glyph.Geometry.IsEmpty()) return null;

            var narrow = t.Font.AvgWidthMm > 0 && m is { AvgCharWidth: > 0 } ? t.Font.AvgWidthMm / (m.AvgCharWidth / m.UnitsPerEm * emMm) : 1;
            var k = emMm / GlyphEm;
            // Привязка: базовая линия либо верх ячейки (подъём шрифта над базовой линией)
            var up = t.Baseline ? glyph.Baseline : glyph.Baseline - (m is null ? glyph.Baseline : m.Ascent / m.UnitsPerEm * GlyphEm);
            var matrix = Matrix.Identity;
            matrix.Translate(0, -up);
            matrix.Scale(k * narrow, k);
            if (t.Font.EscapementDeg != 0) matrix.Rotate(-t.Font.EscapementDeg);
            matrix.Append(new Matrix(t.M11, t.M12, t.M21, t.M22, 0, 0));
            matrix.Translate(origin.X, origin.Y);
            var placed = new GeometryGroup { FillRule = FillRule.Nonzero, Transform = new MatrixTransform(matrix) };
            placed.Children.Add(glyph.Geometry);
            return placed;
        }

        private Face FaceOf(VectorFont font)
        {
            var key = (font.Face, font.Italic, font.Weight);
            if (_faces.TryGetValue(key, out var face)) return face;
            var family = SketchFonts.Resolve(font.Face, out var exact);
            var typeface = new Typeface(new FontFamily(family), font.Italic ? FontStyles.Italic : FontStyles.Normal,
                FontWeight.FromOpenTypeWeight(Math.Clamp(font.Weight <= 0 ? 400 : font.Weight, 1, 999)), FontStretches.Normal);
            FontMetrics? metrics = null;
            if (typeface.TryGetGlyphTypeface(out var glyphs)) metrics = FontMetrics.TryRead(glyphs);
            var symbol = !exact && font.Face.StartsWith("Symbol", StringComparison.OrdinalIgnoreCase);
            return _faces[key] = new Face(typeface, metrics, symbol);
        }

        /// <summary>Знаки шрифта «Symbol type A» (область U+F0xx), когда самого шрифта нет: Ø и то, что под тем же кодом в Latin-1.</summary>
        private static string FromSymbol(string s) => string.Create(s.Length, s, static (span, src) =>
        {
            for (var i = 0; i < src.Length; i++)
                span[i] = src[i] switch
                {
                    '' => 'Ø',
                    >= '' and <= '' => (char)(src[i] - 0xF000),
                    _ => src[i],
                };
        });
    }
}

/// <summary>Шрифты надписей снимка: установленный — как есть, иначе замена (GOST type A → GOST type B → Arial).</summary>
internal static class SketchFonts
{
    private static readonly string[] Fallback = ["GOST type A", "GOST type B", "Arial"];
    private static HashSet<string>? _installed;

    private static HashSet<string> Installed => _installed ??=
        Fonts.SystemFontFamilies.Select(f => f.Source).ToHashSet(StringComparer.OrdinalIgnoreCase);

    /// <summary>Семейство для рисования; <paramref name="exact"/> — это именно запрошенный шрифт.</summary>
    public static string Resolve(string face, out bool exact)
    {
        exact = Installed.Contains(face);
        if (exact) return face;
        return Fallback.FirstOrDefault(Installed.Contains) ?? "Arial";
    }
}

/// <summary>Метрики шрифта из таблиц <c>head</c> и <c>OS/2</c> — те, по которым GDI считает высоту ячейки и сужение.</summary>
internal sealed record FontMetrics(double UnitsPerEm, double AvgCharWidth, double Ascent, double Descent)
{
    private static readonly Dictionary<string, FontMetrics?> Cache = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Высота ячейки (верх + низ) в единицах шрифта.</summary>
    public double CellHeight => Ascent + Descent;

    public static FontMetrics? TryRead(GlyphTypeface glyphs)
    {
        var key = glyphs.FontUri?.ToString() ?? "";
        lock (Cache)
        {
            if (Cache.TryGetValue(key, out var cached)) return cached;
            FontMetrics? m = null;
            try
            {
                using var s = glyphs.GetFontStream();
                m = Read(s);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException or InvalidOperationException) { }
            return Cache[key] = m;
        }
    }

    private static FontMetrics? Read(Stream s)
    {
        using var r = new BinaryReader(s);
        static int U16(BinaryReader r) => (r.ReadByte() << 8) | r.ReadByte();
        static long U32(BinaryReader r) => ((long)U16(r) << 16) | (uint)U16(r);
        var version = U32(r);
        if (version is not (0x00010000 or 0x4F54544F or 0x74727565)) return null;   // коллекции .ttc не разбираем
        var tables = U16(r);
        s.Seek(6, SeekOrigin.Current);
        long head = -1, os2 = -1;
        for (var i = 0; i < tables; i++)
        {
            var tag = U32(r);
            U32(r);
            var offset = U32(r);
            U32(r);
            if (tag == 0x68656164) head = offset;
            else if (tag == 0x4F532F32) os2 = offset;
        }
        if (head < 0 || os2 < 0) return null;
        s.Seek(head + 18, SeekOrigin.Begin);
        double upm = U16(r);
        s.Seek(os2 + 2, SeekOrigin.Begin);
        double avg = (short)U16(r);
        s.Seek(os2 + 74, SeekOrigin.Begin);
        double ascent = U16(r), descent = U16(r);
        return upm > 0 ? new FontMetrics(upm, avg, ascent, descent) : null;
    }
}
