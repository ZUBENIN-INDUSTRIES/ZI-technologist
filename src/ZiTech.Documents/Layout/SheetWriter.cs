using ZiTech.Documents.Forms;

namespace ZiTech.Documents.Layout;

/// <summary>
/// Собирает один лист: линии сетки, подписи граф, данные, строки таблицы, графы номеров листа.
/// Все методы принимают координаты формы (как в docs/forms/*.json); лист целиком сдвигается вверх на
/// <see cref="ShiftUpMm"/>: рамка центрируется, поля сверху и снизу по 3 мм (у Timeline рамка доходит до нижнего края и обрезается принтером).
/// </summary>
internal sealed class SheetWriter
{
    /// <summary>
    /// Сдвиг формы вверх, мм: рамка формы A4 (y 6…210 по образцу) центрируется на листе — поля сверху и снизу по 3 мм.
    /// </summary>
    public const double ShiftUpMm = 3.0;
    /// <summary>Верх рамки формы по образцу, мм (до сдвига).</summary>
    public const double FrameTop = 6.0;
    /// <summary>Начало подписи «ГОСТ … Форма …» — как в образце, над правым блоком граф изменений.</summary>
    public const double CaptionX = 240.65;
    /// <summary>Базовая линия подписи формы (координаты листа): над верхней линией рамки (y = 3), в верхнем поле.</summary>
    public const double CaptionBaseline = 2.8;
    /// <summary>Высота строки подписи/текста по сетке, мм.</summary>
    public const double LineH = 4.25;
    /// <summary>Длина «тика» в теле таблицы, мм.</summary>
    public const double TickLen = 2.0;
    /// <summary>Кегль номера строки и подписей граф.</summary>
    public const double CaptionPt = 10.8;
    /// <summary>Кегль даты в штампе.</summary>
    public const double DatePt = 6.6;

    private readonly DocContext _ctx;
    private readonly double _w, _h;
    private readonly List<PagePrimitive> _items = [];
    private readonly List<SheetSlot> _slots = [];
    private readonly List<RowInfo> _rows = [];
    private readonly List<GridLine> _grid = [];

    public SheetWriter(double widthMm, double heightMm, DocContext ctx)
    {
        _w = widthMm;
        _h = heightMm;
        _ctx = ctx;
    }

    public DocContext Context => _ctx;

    private static double Y(double y) => y - ShiftUpMm;

    // ── Линии ──

    public void Line(double x1, double y1, double x2, double y2, double w) =>
        _items.Add(new PLine(x1, Y(y1), x2, Y(y2), w));

    public void Lines(IEnumerable<GridLine> lines)
    {
        foreach (var src in lines)
        {
            // Метка середины листа (x 148.5, y 5…9.25 у образца) выступает над рамкой — укорачиваем до верха рамки,
            // чтобы верхнее поле осталось 3 мм.
            var l = src.MinY < FrameTop ? src with { Y1 = Math.Max(src.Y1, FrameTop), Y2 = Math.Max(src.Y2, FrameTop) } : src;
            _grid.Add(l);
            Line(l.X1, l.Y1, l.X2, l.Y2, l.W);
        }
    }

    // ── Текст ──

    /// <summary>Сжатие, при котором строка помещается в ширину; null — не помещается даже при сжатии до 60 %.</summary>
    public double? FitCondense(string text, double availMm, double pt)
    {
        var w = CardText.WidthMm(text, _ctx.FontFamily, pt, _ctx.Condense);
        if (w <= availMm + 0.01) return _ctx.Condense;
        var c = _ctx.Condense * availMm / w;
        return c >= _ctx.Condense * 0.6 ? c : null;
    }

    /// <summary>
    /// Однострочный текст в рамке; не помещается — сжимается по горизонтали (не обрезается).
    /// <paramref name="pad"/> — отступ от линий графы.
    /// </summary>
    public void Text(double x, double y, double w, double h, string? text, double pt, HAlign align, double pad = 0.5, bool italic = true)
    {
        text = CardText.Normalize(text);
        if (string.IsNullOrWhiteSpace(text)) return;
        var avail = Math.Max(1, w - 2 * pad);
        var condense = FitCondense(text, avail, pt) ?? _ctx.Condense * 0.6;
        _items.Add(new PText(x + pad, Y(y), avail, h, text, pt, align, italic, condense));
    }

    /// <summary>Текст графы данных: в одну строку (со сжатием), а если не помещается и графа высокая — в несколько строк.</summary>
    public void Field(GridField f, string? text, double? pt = null, double pad = 1.0)
    {
        text = CardText.Normalize(text);
        if (string.IsNullOrWhiteSpace(text)) return;
        var size = pt ?? f.Pt;
        var align = f.Align == "center" ? HAlign.Center : f.Align == "right" ? HAlign.Right : HAlign.Left;
        var avail = f.W - 2 * pad;
        var maxLines = (int)Math.Floor((f.H + 0.01) / LineH);
        if (FitCondense(text, avail, size) is { } c && (c >= _ctx.Condense * 0.85 || maxLines < 2))
        {
            // Одна строка — по центру графы по высоте (как в образцах), в строке 4.25 — у низа.
            Text(f.X1, f.Y1 + (f.H - LineH) / 2, f.W, LineH, text, size, align, pad);
            return;
        }
        var small = size * 0.9;
        var lines = CardText.Wrap(text, avail, _ctx.FontFamily, small, _ctx.Condense);
        if (lines.Count > maxLines)
        {
            // Хвост не теряем: последние строки сливаем в одну и сжимаем.
            lines = [.. lines.Take(maxLines - 1), string.Join(" ", lines.Skip(maxLines - 1))];
        }
        var top = f.Y1 + (f.H - lines.Count * LineH) / 2;
        for (var i = 0; i < lines.Count; i++)
            Text(f.X1, top + i * LineH, f.W, LineH, lines[i], small, align, pad);
    }

    /// <summary>Графа номера листа: заполнит <see cref="DocumentSetBuilder"/>.</summary>
    public void Slot(SheetSlotKind kind, GridField f) =>
        _slots.Add(new SheetSlot(kind, f.X1, Y(f.Y1), f.W, f.H, f.Pt));

    /// <summary>
    /// Подписи граф формы. Подпись, стоящая в образце с отступом ~1 мм от левой линии графы, остаётся слева;
    /// остальные центрируются в своей графе (ширина текста своего шрифта отличается от Tahoma у Timeline).
    /// Подпись «ГОСТ … Форма …» ставится через <see cref="Caption"/>.
    /// </summary>
    public void Labels(IEnumerable<GridLabel> labels, IReadOnlyDictionary<string, string>? overrides = null)
    {
        foreach (var l in labels)
        {
            if (l.Text.StartsWith("ГОСТ", StringComparison.Ordinal)) continue;
            var text = overrides != null && overrides.TryGetValue(l.Text, out var o) ? o : l.Text;
            var y = l.Baseline + PText.BaselineOffsetMm - LineH;
            var probe = l.Baseline - 1.5;
            var verticals = _grid.Where(g => g.IsVertical && g.MinY <= probe && g.MaxY >= probe).Select(g => g.X1).ToList();
            var left = verticals.Where(x => x <= l.X + 0.3).DefaultIfEmpty(double.NaN).Max();
            var right = verticals.Where(x => x >= l.X + 1.5).DefaultIfEmpty(double.NaN).Min();
            // Центрируем, только если подпись и в образце стояла по центру графы (иначе графа без вертикалей, как «s n v» в шапке ОК).
            var own = CardText.WidthMm(text, _ctx.FontFamily, l.Pt, _ctx.Condense);
            var centered = !double.IsNaN(left) && !double.IsNaN(right) && Math.Abs(l.X + own / 2 - (left + right) / 2) < 3.0;
            if (!centered && !double.IsNaN(left) && !double.IsNaN(right) && Math.Abs(l.X - left - 1.0) >= 0.45)
            {
                // Стоит в середине широкой графы — оставляем на месте образца.
                Text(l.X, y, own + 1.0, LineH, text, l.Pt, HAlign.Left, pad: 0);
                continue;
            }
            if (!centered)
            {
                var x0 = double.IsNaN(left) ? l.X - 1.0 : left;
                var x1 = double.IsNaN(right) ? _w - 5.5 : right;
                Text(x0, y, x1 - x0, LineH, text, l.Pt, HAlign.Left, pad: l.X - x0);
            }
            else
                Text(left, y, right - left, LineH, text, l.Pt, HAlign.Center, pad: 0.3);
        }
    }

    /// <summary>Подпись формы «ГОСТ 3.1118-82   Форма 2» над рамкой.</summary>
    public void Caption(string text, double pt = CaptionPt)
    {
        var w = CardText.WidthMm(text, _ctx.FontFamily, pt, _ctx.Condense);
        var x = CaptionX;
        // Рамка подписи — от верхнего края листа до базовой линии + 0.76 (вся в верхнем поле).
        _items.Add(new PText(x, 0, w + 0.01, CaptionBaseline + PText.BaselineOffsetMm, text, pt, HAlign.Left, true, _ctx.Condense));
    }

    public void Image(double x, double y, double w, double h, byte[] data) => _items.Add(new PImage(x, Y(y), w, h, data));

    // ── Таблица ──

    /// <summary>
    /// Табличная часть: <paramref name="count"/> строк от <paramref name="top"/>; номер строки — символ и две цифры («А01», «Т05»),
    /// у пустой строки — только цифры. Тики строки — по её типу, у пустой — <paramref name="emptyTicks"/>.
    /// </summary>
    public void Body(double top, double rowH, int count, IReadOnlyList<CardRow> rows, double pt, IReadOnlyList<double> emptyTicks)
    {
        for (var i = 0; i < count; i++)
        {
            var rowTop = top + i * rowH;
            var row = i < rows.Count ? rows[i] : null;
            var symbol = row?.Symbol ?? "";
            Text(5.5, rowTop, 13.0, rowH, symbol + (i + 1).ToString("00"), pt, HAlign.Center, pad: 0.3);
            foreach (var x in row?.Ticks ?? emptyTicks)
                Line(x, rowTop, x, rowTop + TickLen, 0.2);
            if (row == null) continue;
            foreach (var c in row.Cells)
                Text(c.X1, rowTop, c.X2 - c.X1, rowH, c.Text, pt, c.Align, pad: 0.5);
            _rows.Add(new RowInfo(i + 1, symbol, ZiTech.Core.Text.StackedText.Flatten(string.Join(" ", row.Cells.Select(c => c.Text).Where(t => t.Length > 0))), row.SourceId));
        }
    }

    public Page Build(string formId, Guid? operationId, string docCode) =>
        new(_w, _h, _items.ToList(), formId, operationId)
        {
            DocCode = docCode,
            Slots = _slots.ToList(),
            Rows = _rows.ToList(),
        };
}
