using System.IO;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ZiTech.App.UI.Effects;
using ZiTech.Documents;

namespace ZiTech.App.Views.Documents;

/// <summary>
/// Рисует <see cref="Page"/> теми же примитивами, что идут в PDF и XLSX (линии, текст в рамках, картинки), в миллиметрах.
/// Строки, чей <see cref="RowInfo.SourceId"/> входит в <see cref="HighlightIds"/>, закрашиваются.
/// </summary>
public sealed class PageVisual : FrameworkElement
{
    public const double DipPerMm = 96.0 / 25.4;
    private static readonly System.Text.RegularExpressions.Regex RowNumber = new(@"^\p{L}?\d{2}$", System.Text.RegularExpressions.RegexOptions.Compiled);

    private Page? _page;
    private IReadOnlySet<Guid> _highlight = new HashSet<Guid>();
    private double _zoom = 1;
    private Typeface _typeface = new(new FontFamily("Arial"), FontStyles.Italic, FontWeights.Normal, FontStretches.Normal);
    private string _fontFamily = "";
    private readonly Dictionary<byte[], BitmapSource?> _images = new(ReferenceEqualityComparer.Instance as IEqualityComparer<byte[]>);

    public PageVisual()
    {
        // Подсветка строк рисуется цветом темы — перерисовать лист при её смене; подписка живёт, пока лист на экране.
        Loaded += (_, _) => { Theme.Changed -= OnThemeChanged; Theme.Changed += OnThemeChanged; };
        Unloaded += (_, _) => Theme.Changed -= OnThemeChanged;
    }

    private void OnThemeChanged(object? sender, EventArgs e) => InvalidateVisual();

    /// <summary>Семейство шрифта карт (по настройке «Шрифт карт»).</summary>
    public string FontFamilyName { get; set; } = ZiTech.Documents.CardFonts.Choose(null).Family;

    public Page? Page
    {
        get => _page;
        set { _page = value; InvalidateMeasure(); InvalidateVisual(); }
    }

    public IReadOnlySet<Guid> HighlightIds
    {
        get => _highlight;
        set { _highlight = value; InvalidateVisual(); }
    }

    /// <summary>Масштаб: 1 — 100% (96 dpi, 1 мм = 3.78 DIP).</summary>
    public double Zoom
    {
        get => _zoom;
        set { _zoom = value; InvalidateMeasure(); InvalidateVisual(); }
    }

    /// <summary>Размер листа без масштаба, DIP.</summary>
    public static Size SizeOf(Page p) => new(p.WidthMm * DipPerMm, p.HeightMm * DipPerMm);

    protected override Size MeasureOverride(Size availableSize) =>
        _page is null ? new Size(0, 0) : new Size(_page.WidthMm * DipPerMm * _zoom, _page.HeightMm * DipPerMm * _zoom);

    private static readonly Dictionary<string, FontFamily> Families = [];

    private static FontFamily FontFamilyOf(string name)
    {
        if (!Families.TryGetValue(name, out var f)) Families[name] = f = new FontFamily(name);
        return f;
    }

    private Typeface TypefaceFor(string family)
    {
        if (family != _fontFamily)
        {
            _fontFamily = family;
            _typeface = new Typeface(new FontFamily(family), FontStyles.Italic, FontWeights.Normal, FontStretches.Normal);
        }
        return _typeface;
    }

    protected override void OnRender(DrawingContext dc)
    {
        if (_page is not { } page) return;
        var k = DipPerMm * _zoom;
        dc.PushTransform(new ScaleTransform(k, k));
        dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, page.WidthMm, page.HeightMm));
        DrawHighlight(dc, page);
        var pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip * k;
        var family = FontFamilyName;
        var pens = new Dictionary<double, Pen>();
        foreach (var item in page.Items)
        {
            switch (item)
            {
                case PLine l:
                    if (!pens.TryGetValue(l.WidthMm, out var pen))
                        pens[l.WidthMm] = pen = new Pen(Brushes.Black, Math.Max(l.WidthMm, 0.1)) { StartLineCap = PenLineCap.Flat, EndLineCap = PenLineCap.Flat };
                    dc.DrawLine(pen, new Point(l.X1, l.Y1), new Point(l.X2, l.Y2));
                    break;
                case PText t:
                    DrawText(dc, t, family, pixelsPerDip);
                    break;
                case PImage im:
                    DrawImage(dc, im);
                    break;
            }
        }
        dc.Pop();
    }

    private void DrawText(DrawingContext dc, PText t, string family, double pixelsPerDip)
    {
        if (string.IsNullOrEmpty(t.Text)) return;
        var emMm = t.SizePt * 25.4 / 72.0;
        var typeface = t.Italic ? TypefaceFor(family) : new Typeface(new FontFamily(family), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
        // Куски: обычный текст и отклонения столбиком (верхний/нижний индекс), как в PDF.
        var parts = new List<(FormattedText Ft, double Dx, double Dy)>();
        double width = 0;
        foreach (var piece in ZiTech.Core.Text.StackedText.Split(t.Text))
        {
            if (!piece.IsStack)
            {
                var ft = Formatted(piece.Text, typeface, family, emMm, pixelsPerDip);
                parts.Add((ft, width, 0));
                width += ft.WidthIncludingTrailingWhitespace;
                continue;
            }
            var small = emMm * ZiTech.Documents.CardFonts.StackScale;
            var up = Formatted(piece.Upper ?? "", typeface, family, small, pixelsPerDip);
            var low = Formatted(piece.Lower ?? "", typeface, family, small, pixelsPerDip);
            parts.Add((up, width, -ZiTech.Documents.CardFonts.StackRise * emMm));
            parts.Add((low, width, ZiTech.Documents.CardFonts.StackDrop * emMm));
            width += Math.Max(up.WidthIncludingTrailingWhitespace, low.WidthIncludingTrailingWhitespace);
        }
        var scaled = width * t.Condense;
        var x = t.Align switch
        {
            HAlign.Center => t.X + (t.W - scaled) / 2,
            HAlign.Right => t.X + t.W - scaled,
            _ => t.X,
        };
        var pushed = 0;
        if (Math.Abs(t.Rotation) > 0.01)
        {
            dc.PushTransform(new RotateTransform(-t.Rotation, t.X, t.Y + t.H));
            pushed++;
        }
        if (Math.Abs(t.Condense - 1) > 1e-6)
        {
            dc.PushTransform(new ScaleTransform(t.Condense, 1, x, 0));
            pushed++;
        }
        foreach (var (ft, dx, dy) in parts)
            dc.DrawText(ft, new Point(x + dx, t.Baseline + dy - ft.Baseline));
        for (var i = 0; i < pushed; i++) dc.Pop();
    }

    private static FormattedText Formatted(string text, Typeface typeface, string family, double emMm, double pixelsPerDip)
    {
        var ft = new FormattedText(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, typeface, emMm, Brushes.Black, pixelsPerDip);
        // Знаки, которых нет в шрифте карт («×», «Ø» у шрифтов GOST type A/B), — запасным шрифтом, как в PDF.
        var at = 0;
        foreach (var (run, fam) in ZiTech.Documents.CardFonts.Runs(text, family))
        {
            if (fam != family) ft.SetFontFamily(FontFamilyOf(fam), at, run.Length);
            at += run.Length;
        }
        return ft;
    }

    private void DrawImage(DrawingContext dc, PImage im)
    {
        if (!_images.TryGetValue(im.Png, out var bmp))
        {
            try
            {
                var b = new BitmapImage();
                b.BeginInit();
                b.CacheOption = BitmapCacheOption.OnLoad;
                b.StreamSource = new MemoryStream(im.Png);
                b.EndInit();
                b.Freeze();
                bmp = b;
            }
            catch (Exception)
            {
                bmp = null;   // испорченная картинка — пустая рамка, как и в PDF не должна ронять просмотр
            }
            _images[im.Png] = bmp;
        }
        if (bmp is null) return;
        // Вписать с сохранением пропорций, по центру рамки.
        var s = Math.Min(im.W / bmp.Width, im.H / bmp.Height);
        var w = bmp.Width * s;
        var h = bmp.Height * s;
        dc.DrawImage(bmp, new Rect(im.X + (im.W - w) / 2, im.Y + (im.H - h) / 2, w, h));
    }

    private void DrawHighlight(DrawingContext dc, Page page)
    {
        if (_highlight.Count == 0) return;
        var brush = new SolidColorBrush(Color.FromArgb(0x55, Palette.Current.Accent.R, Palette.Current.Accent.G, Palette.Current.Accent.B));
        brush.Freeze();
        foreach (var rect in HighlightRects(page, _highlight))
            dc.DrawRectangle(brush, null, rect);
    }

    /// <summary>
    /// Рамки подсвеченных строк в мм. У <see cref="RowInfo"/> нет координат, поэтому строка ищется по ячейке с её номером
    /// («А01», «Т05», «03»): X и высота — от ячейки, правый край — по самому правому тексту в той же полосе.
    /// </summary>
    public static IReadOnlyList<Rect> HighlightRects(Page page, IReadOnlySet<Guid> ids)
    {
        var result = new List<Rect>();
        if (ids.Count == 0) return result;
        var cells = page.Items.OfType<PText>()
            .Where(t => Math.Abs(t.Rotation) < 0.01 && RowNumber.IsMatch(t.Text) && t.W is > 10 and < 16)
            .ToList();
        var used = new HashSet<PText>();
        foreach (var row in page.Rows.Where(r => r.SourceId is { } s && ids.Contains(s)))
        {
            var label = row.Symbol + row.Number.ToString("00", CultureInfo.InvariantCulture);
            var cell = cells.FirstOrDefault(c => c.Text == label && !used.Contains(c));
            if (cell is null) continue;
            used.Add(cell);
            var right = page.Items.OfType<PText>()
                .Where(t => t.Y >= cell.Y - 0.01 && t.Y + t.H <= cell.Y + cell.H + 0.01 && t.X >= cell.X)
                .Select(t => t.X + t.W).DefaultIfEmpty(cell.X + cell.W).Max();
            result.Add(new Rect(cell.X, cell.Y, Math.Max(right - cell.X, cell.W), cell.H));
        }
        return result;
    }
}
