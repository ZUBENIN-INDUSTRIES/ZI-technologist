using System.Globalization;
using System.Runtime.InteropServices;
using ZiTech.Core.Drawings;

namespace ZiTech.Kompas;

/// <summary>
/// Размеры чертежа КОМПАС (API7, позднее связывание): все виды, все коллекции размеров, габариты надписей.
/// Рецепты и ловушки — <c>docs/research/kompas-dimensions.md</c>. Вызывать только из STA-потока моста.
/// </summary>
internal static class KompasDrawings
{
    private static readonly Guid IidDocument = new("5c6e318d-bd6e-4afa-8a13-977eaa0845ef");
    private static readonly Guid IidDocument1 = new("58890fe8-e671-4561-994a-600dd29032e4");
    private static readonly Guid IidDocument2D = new("096e62b3-7184-4998-9925-74bb710d8d8e");
    private static readonly Guid IidDocument2D1 = new("fb57f1c4-44fe-4c73-9b15-87241e8735b5");
    private static readonly Guid IidViewsManager = new("a4737593-578b-4187-8cad-e1056eb5404b");
    private static readonly Guid IidViews = new("9cd1b5e6-c1a2-4910-8d0c-97080b14aa3d");
    private static readonly Guid IidView = new("21a7ba87-1c8b-41b4-8247-cdd593546f37");
    private static readonly Guid IidSymbols = new("f46b0086-17f2-4489-a5a7-0aa677610afd");
    private static readonly Guid IidDimensionText = new("e0197ba7-c3fb-44a3-9c13-49115a150ed2");
    private static readonly Guid IidDrawingObject = new("07ef021f-11c1-4015-8d87-4dc94a2a71b0");
    private static readonly Guid IidDrawingObject1 = new("649f0eb2-ebc0-449b-8b61-dc3cf1953bf9");
    private static readonly Guid IidDimension2D = new("d025b2c1-1b75-4266-9f73-8bcfa17ca552");
    private static readonly Guid IidLineDimension = new("a3767bda-e605-4fc1-988d-81809deb36f4");
    private static readonly Guid IidAngleDimension = new("0f2ce9ec-5d2a-4b21-b96a-46201c120ed1");
    private static readonly Guid IidDiametralDimension = new("2b4ce92f-438d-4d3e-8f8d-4d14e5d0e214");
    private static readonly Guid IidRadialDimension = new("712a9437-d772-4eae-af83-abc9c22eb281");
    private static readonly Guid IidDrawingGroup = new("2c96acb2-4877-45d9-b62d-78bbad704458");
    private static readonly Guid IidSelection = new("e6df688c-5b23-436b-a027-a96bfd5484cc");
    private static readonly Guid IidTextLine = new("aab72fe2-dea3-4fb6-b0dd-b926249ef67c");
    private static readonly Guid IidDrawingDocument = new("c2214318-5c89-40f8-a25c-c87d08b490f4");
    private static readonly Guid IidTechnicalDemand = new("18c80ae5-bf92-482a-9c56-3d1638f5e5f5");
    private static readonly Guid IidSpecRough = new("d723aac1-0315-4aed-99bf-88a7e55b6e6d");

    private const int DecomposeTexts = 0;      // ksDOLSegmentsArcsTextsPoints
    private const int DecomposeAllParam = -1;  // ksAllParam
    private const int DrawText = 4;            // ksDrDrawText
    private const int PointBase = 1;           // ksDimensionBasePoint

    /// <summary>Коллекция <c>ISymbols2DContainer</c>, свойство-элемент, код <c>DrawingObjectType</c>, вид.</summary>
    private static readonly (string Collection, string Item, int Code, DrawingDimensionKind Kind)[] Collections =
    [
        ("LineDimensions", "LineDimension", 9, DrawingDimensionKind.Linear),
        ("AngleDimensions", "AngleDimension", 10, DrawingDimensionKind.Angular),
        ("DiametralDimensions", "DiametralDimension", 13, DrawingDimensionKind.Diametral),
        ("RadialDimensions", "RadialDimension", 14, DrawingDimensionKind.Radial),
        ("BreakRadialDimensions", "BreakRadialDimension", 15, DrawingDimensionKind.Radial),
        ("BreakLineDimensions", "BreakLineDimension", 38, DrawingDimensionKind.Linear),
        ("HeightDimensions", "HeightDimension", 40, DrawingDimensionKind.Other),
        ("ArcDimensions", "ArcDimension", 43, DrawingDimensionKind.Other),
    ];

    /// <summary>Код <c>DrawingObjectType</c> → вид размера; null — не размер.</summary>
    public static DrawingDimensionKind? KindOf(int code)
    {
        foreach (var c in Collections) if (c.Code == code) return c.Kind;
        return null;
    }

    /// <summary>Документ — 2D (чертёж или фрагмент).</summary>
    public static bool Is2D(object doc)
    {
        var t = Convert.ToInt32(ComLate.CallAs(doc, IidDocument, "DocumentType", true));
        return t is 1 or 2; // ksDocumentDrawing, ksDocumentFragment
    }

    /// <summary>Все размеры всех видов и габарит документа.</summary>
    public static DrawingSnapshot ReadSnapshot(object doc, string path, bool withTextRects)
    {
        using var bag = new ComBag();
        var d21 = doc;
        var views = bag.Add(ComLate.CallAs(bag.Add(ComLate.CallAs(doc, IidDocument2D, "ViewsAndLayersManager", true))!, IidViewsManager, "Views", true))
                    ?? throw new KompasException("В чертеже нет видов.");
        var list = new List<DrawingDimension>();
        var count = Convert.ToInt32(ComLate.CallAs(views, IidViews, "Count", true));
        for (var vi = 0; vi < count; vi++)
        {
            var view = bag.Add(ComLate.CallAs(views, IidViews, "View", true, vi));
            if (view is null) continue;
            var number = Convert.ToInt32(ComLate.CallAs(view, IidView, "Number", true));
            foreach (var c in Collections)
            {
                var coll = bag.Add(ComLate.CallAs(view, IidSymbols, c.Collection, true));
                if (coll is null) continue;
                var n = Convert.ToInt32(ComLate.Get(coll, "Count"));
                for (var i = 0; i < n; i++)
                {
                    var dim = ComLate.Get(coll, c.Item, i);
                    if (dim is null) continue;
                    try { list.Add(ReadDimension(d21, dim, number, c.Kind, withTextRects)); }
                    finally { ComLate.Release(dim); }
                }
            }
        }
        var gabarit = DocumentGabarit(doc);
        var (content, keep, rough) = ContentGabarit(doc, views, bag);
        var frame = Frame(doc, gabarit);
        frame?.Keep.AddRange(keep);
        return new DrawingSnapshot(path, gabarit, list, DateTime.UtcNow, content, frame, rough);
    }

    /// <summary>
    /// Чертёж без оформления листа: объединённый габарит всех видов (<c>GetObjectsGabarit(вид)</c>; пустой системный
    /// вид не даёт габарита), технических требований (<c>ITechnicalDemand.BlocksGabarits</c>) и знака неуказанной
    /// шероховатости. Рамка и основная надпись — оформление листа, не объекты видов. null — не прочитался.
    /// </summary>
    private static (RectMm? Content, List<RectMm> Keep, RectMm? Rough) ContentGabarit(object doc, object views, ComBag bag)
    {
        var keep = new List<RectMm>();
        RectMm? roughRect = null;
        double x1 = double.MaxValue, y1 = double.MaxValue, x2 = double.MinValue, y2 = double.MinValue;
        void Add(double ax, double ay, double bx, double by)
        {
            if (!double.IsFinite(ax) || !double.IsFinite(ay) || !double.IsFinite(bx) || !double.IsFinite(by)) return;
            if (Math.Abs(bx - ax) < 1e-6 && Math.Abs(by - ay) < 1e-6) return;
            x1 = Math.Min(x1, Math.Min(ax, bx)); x2 = Math.Max(x2, Math.Max(ax, bx));
            y1 = Math.Min(y1, Math.Min(ay, by)); y2 = Math.Max(y2, Math.Max(ay, by));
        }
        RectMm? Gabarit(object obj)
        {
            var o = new double[4];
            try
            {
                if (ComLate.CallAsOut(doc, IidDocument2D1, "GetObjectsGabarit", o, obj) is false) return null;
            }
            catch (Exception e) when (e is COMException or InvalidCastException or System.Reflection.TargetInvocationException) { return null; }
            Add(o[0], o[1], o[2], o[3]);
            return Math.Abs(o[2] - o[0]) > 1e-6 || Math.Abs(o[3] - o[1]) > 1e-6 ? new RectMm(o[0], o[1], o[2], o[3]) : null;
        }
        try
        {
            var count = Convert.ToInt32(ComLate.CallAs(views, IidViews, "Count", true));
            for (var vi = 0; vi < count; vi++)
                if (bag.Add(ComLate.CallAs(views, IidViews, "View", true, vi)) is { } view) Gabarit(view);
        }
        catch (Exception e) when (e is COMException or InvalidCastException) { return (null, keep, null); }
        // ТТ — не рамка: остаются в вырезке
        try
        {
            if (bag.Add(ComLate.CallAs(doc, IidDrawingDocument, "TechnicalDemand", true)) is { } tt
                && Convert.ToBoolean(ComLate.CallAs(tt, IidTechnicalDemand, "IsCreated", true))
                && ComLate.CallAs(tt, IidTechnicalDemand, "BlocksGabarits", true) is Array blocks)
            {
                var v = blocks.Cast<object>().Select(Convert.ToDouble).ToArray();
                for (var i = 0; i + 3 < v.Length; i += 4)
                {
                    Add(v[i], v[i + 1], v[i + 2], v[i + 3]);
                    keep.Add(new RectMm(v[i], v[i + 1], v[i + 2], v[i + 3]));
                }
            }
        }
        catch (Exception e) when (e is COMException or InvalidCastException or FormatException) { /* ТТ нет */ }
        try
        {
            if (bag.Add(ComLate.CallAs(doc, IidDrawingDocument, "SpecRough", true)) is { } rough
                && Convert.ToBoolean(ComLate.CallAs(rough, IidSpecRough, "IsCreated", true)))
            {
                roughRect = Gabarit(rough);
                if (roughRect is null)
                {
                    var x = Convert.ToDouble(ComLate.CallAs(rough, IidSpecRough, "X", true));
                    var y = Convert.ToDouble(ComLate.CallAs(rough, IidSpecRough, "Y", true));
                    // Знак «√ Ra 12,5 (√)» (v23): ≈ X−6…X+55 × Y…Y+14 — точка привязки у нижнего края; с запасом
                    roughRect = new RectMm(x - 10, y - 2, x + 62, y + 17);
                    Add(x - 10, y - 2, x + 62, y + 17);
                }
                keep.Add(roughRect.Value);
            }
        }
        catch (Exception e) when (e is COMException or InvalidCastException) { /* знака нет */ }
        return (x2 > x1 && y2 > y1 ? new RectMm(x1, y1, x2, y2) : null, keep, roughRect);
    }

    /// <summary>
    /// Оформление всех листов (<c>LayoutSheets</c>): формат каждого из <c>ISheetFormat</c> (ширина и высота — уже в его
    /// ориентации и кратности), основная надпись по стилю оформления (<c>LayoutStyleNumber</c> 2 в GRAPHIC.LYT — последующие
    /// листы, форма 2а высотой 15 мм; иначе форма 1, 55 мм). Листы лежат в габарите слева направо вплотную, низом на y = 0
    /// (<see cref="SheetFrame.Row"/>); вне листов могут быть виды — габарит тогда больше. null — листов нет или они не легли в
    /// габарит (тогда рамку ищет <see cref="SheetFrameDetector"/> по векторному снимку).
    /// </summary>
    private static SheetFrame? Frame(object doc, RectMm gabarit)
    {
        object? sheets = null;
        try
        {
            sheets = ComLate.Get(doc, "LayoutSheets");
            var count = sheets is null ? 0 : Convert.ToInt32(ComLate.Get(sheets, "Count"));
            if (count == 0) return null;
            var sizes = new List<(double, double, double)>();
            for (var i = 0; i < count; i++)
            {
                object? sheet = null, format = null;
                try
                {
                    sheet = ComLate.Get(sheets!, "Item", i);
                    format = sheet is null ? null : ComLate.Get(sheet, "Format");
                    if (format is null) return null;
                    var w = Convert.ToDouble(ComLate.Get(format, "FormatWidth"));
                    var h = Convert.ToDouble(ComLate.Get(format, "FormatHeight"));
                    var style = Convert.ToInt32(ComLate.Get(sheet!, "LayoutStyleNumber"));
                    var lib = ComLate.Str(ComLate.Get(sheet!, "LayoutLibraryFileName"));
                    var form2 = style == 2 && lib.EndsWith("GRAPHIC.LYT", StringComparison.OrdinalIgnoreCase);
                    sizes.Add((w, h, form2 ? 15 : 55));
                }
                finally
                {
                    ComLate.Release(format);
                    ComLate.Release(sheet);
                }
            }
            return SheetFrame.ForPages(SheetFrame.Row(sizes)) is { } frame && frame.FitsIn(gabarit) ? frame : null;
        }
        catch (Exception e) when (e is COMException or InvalidCastException or FormatException or System.Reflection.TargetInvocationException)
        {
            return null;
        }
        finally
        {
            ComLate.Release(sheets);
        }
    }

    /// <summary>Габарит документа в мм листа (<c>IKompasDocument1.GetDocumentGabarit</c>) — его покрывает PNG экспорта.</summary>
    public static RectMm DocumentGabarit(object doc)
    {
        var o = new double[4];
        var ok = ComLate.CallAsOut(doc, IidDocument1, "GetDocumentGabarit", o);
        if (ok is false) throw new KompasException("КОМПАС не отдал габарит чертежа.");
        return new RectMm(o[0], o[1], o[2], o[3]);
    }

    /// <summary>Первый выделенный размер документа и его номер вида; null — размеров в выделении нет.</summary>
    public static DrawingDimension? ReadSelected(object doc, bool withTextRect)
    {
        using var bag = new ComBag();
        // Ловушка: пока не обратились к Views, поиск по Id в свежем документе ничего не находит
        bag.Add(ComLate.CallAs(bag.Add(ComLate.CallAs(doc, IidDocument2D, "ViewsAndLayersManager", true))!, IidViewsManager, "Views", true));
        var sm = bag.Add(ComLate.CallAs(doc, IidDocument2D1, "SelectionManager", true));
        if (sm is null) return null;
        foreach (var o in ComLate.Items(ComLate.CallAs(sm, IidSelection, "SelectedObjects", true)))
        {
            bag.Add(o);
            var code = Convert.ToInt32(ComLate.CallAs(o, IidDrawingObject, "DrawingObjectType", true));
            if (KindOf(code) is not { } kind) continue;
            return ReadDimension(doc, o, ViewNumberOf(doc, o, bag), kind, withTextRect);
        }
        return null;
    }

    /// <summary>Номер вида размера: Id = (viewId &lt;&lt; 32) | objId, но номер вида ≠ viewId — ищем вид, в чьих коллекциях он есть.</summary>
    private static int ViewNumberOf(object doc, object dim, ComBag bag)
    {
        var id = Convert.ToInt64(ComLate.CallAs(dim, IidDrawingObject1, "Id", true));
        // Предок размера — вид (IDrawingObject.Parent не у всех объектов): ищем перебором коллекций
        var views = bag.Add(ComLate.CallAs(bag.Add(ComLate.CallAs(doc, IidDocument2D, "ViewsAndLayersManager", true))!, IidViewsManager, "Views", true))!;
        var count = Convert.ToInt32(ComLate.CallAs(views, IidViews, "Count", true));
        for (var vi = 0; vi < count; vi++)
        {
            var view = bag.Add(ComLate.CallAs(views, IidViews, "View", true, vi));
            if (view is null) continue;
            foreach (var c in Collections)
            {
                var coll = bag.Add(ComLate.CallAs(view, IidSymbols, c.Collection, true));
                if (coll is null) continue;
                var n = Convert.ToInt32(ComLate.Get(coll, "Count"));
                for (var i = 0; i < n; i++)
                {
                    var d = ComLate.Get(coll, c.Item, i);
                    if (d is null) continue;
                    try
                    {
                        if (Convert.ToInt64(ComLate.CallAs(d, IidDrawingObject1, "Id", true)) == id)
                            return Convert.ToInt32(ComLate.CallAs(view, IidView, "Number", true));
                    }
                    finally { ComLate.Release(d); }
                }
            }
        }
        return 0;
    }

    private static DrawingDimension ReadDimension(object doc, object dim, int view, DrawingDimensionKind kind, bool withTextRect)
    {
        var id = Convert.ToInt64(ComLate.CallAs(dim, IidDrawingObject1, "Id", true));
        object T(string name) => ComLate.CallAs(dim, IidDimensionText, name, true)!;
        var sign = Convert.ToInt32(T("Sign"));
        var nominal = Convert.ToDouble(T("NominalValue"));
        var toleranceOn = Convert.ToBoolean(T("ToleranceOn"));
        var deviationOn = Convert.ToBoolean(T("DeviationOn"));
        var tolerance = toleranceOn ? ComLate.Str(T("Tolerance")).Trim() : "";
        double? upper = null, lower = null;
        // С квалитетом КОМПАС сам считает отклонения по ГОСТ 25347 — они верны и при выключенном показе
        if (deviationOn || tolerance.Length > 0)
        {
            var hi = Convert.ToDouble(T("HighDeviationValue"));
            var lo = Convert.ToDouble(T("LowDeviationValue"));
            if (hi != 0 || lo != 0) { upper = Math.Round(hi, 6); lower = Math.Round(lo, 6); }
        }
        var rect = withTextRect ? TextRect(doc, dim) : null;
        return new DrawingDimension(id, view, kind, sign, nominal,
            Line(T("NominalText")), tolerance, upper, lower, Line(T("Prefix")), Line(T("Suffix")),
            Anchor(dim, kind), rect);
    }

    /// <summary>Строка <c>ITextLine</c> со спецзнаками КОМПАС, раскрытыми в Юникод.</summary>
    private static string Line(object? textLine)
    {
        if (textLine is null) return "";
        try { return Expand(ComLate.Str(ComLate.CallAs(textLine, IidTextLine, "Str", true))); }
        finally { ComLate.Release(textLine); }
    }

    /// <summary>Спецзнаки КОМПАС («@1~» — °, «@4~» — ×, Ø из шрифта Symbol): <see cref="KompasSymbols.Expand"/>.</summary>
    internal static string Expand(string s) => KompasSymbols.Expand(s);

    /// <summary>Отпечаток геометрии привязки в координатах вида, округление 0,01 мм: «L:x1;y1;x2;y2;ориентация».</summary>
    private static string Anchor(object dim, DrawingDimensionKind kind)
    {
        double P(Guid iid, string name) => Convert.ToDouble(ComLate.CallAs(dim, iid, name, true));
        try
        {
            switch (kind)
            {
                case DrawingDimensionKind.Linear when Probe(dim, IidLineDimension):
                    return Fingerprint("L", P(IidLineDimension, "X1"), P(IidLineDimension, "Y1"), P(IidLineDimension, "X2"),
                        P(IidLineDimension, "Y2"), P(IidLineDimension, "Orientation"));
                case DrawingDimensionKind.Angular when Probe(dim, IidAngleDimension):
                    return Fingerprint("A", P(IidAngleDimension, "Xc"), P(IidAngleDimension, "Yc"),
                        P(IidAngleDimension, "Angle1"), P(IidAngleDimension, "Angle2"));
                case DrawingDimensionKind.Diametral when Probe(dim, IidDiametralDimension):
                    return Fingerprint("D", P(IidDiametralDimension, "Xc"), P(IidDiametralDimension, "Yc"), P(IidDiametralDimension, "Radius"));
                case DrawingDimensionKind.Radial when Probe(dim, IidRadialDimension):
                    return Fingerprint("R", P(IidRadialDimension, "Xc"), P(IidRadialDimension, "Yc"), P(IidRadialDimension, "Radius"));
            }
            var o = new double[2];
            var ok = ComLate.CallAsOut(dim, IidDimension2D, "GetDimensionPoint", o, PointBase, 0);
            return ok is false ? "" : Fingerprint("P", o[0], o[1]);
        }
        catch (Exception e) when (e is COMException or InvalidCastException) { return ""; }
    }

    private static bool Probe(object obj, Guid iid)
    {
        var unk = Marshal.GetIUnknownForObject(obj);
        try
        {
            if (Marshal.QueryInterface(unk, ref iid, out var itf) < 0) return false;
            Marshal.Release(itf);
            return true;
        }
        finally { Marshal.Release(unk); }
    }

    internal static string Fingerprint(string tag, params double[] values) =>
        tag + ":" + string.Join(";", values.Select(v =>
        {
            var r = Math.Round(v, 2, MidpointRounding.AwayFromZero);
            return (r == 0 ? 0 : r).ToString("0.00", CultureInfo.InvariantCulture);
        }));

    /// <summary>
    /// Габарит надписи размера в мм листа: размер разбирается на временные примитивы (<c>DecomposeObject</c>),
    /// берутся только тексты (знак, номинал, отклонения), их габариты объединяются. Документ не меняется.
    /// </summary>
    private static RectMm? TextRect(object doc, object dim)
    {
        var group = ComLate.CallAs(doc, IidDocument2D1, "DecomposeObject", false, dim, DecomposeTexts, 0.5, DecomposeAllParam);
        if (group is null) return null;
        try
        {
            double x1 = double.MaxValue, y1 = double.MaxValue, x2 = double.MinValue, y2 = double.MinValue;
            var any = false;
            foreach (var t in ComLate.Items(ComLate.CallAs(group, IidDrawingGroup, "Objects", true, DrawText)))
            {
                try
                {
                    var o = new double[4];
                    if (ComLate.CallAsOut(doc, IidDocument2D1, "GetObjectsGabarit", o, t) is false) continue;
                    x1 = Math.Min(x1, Math.Min(o[0], o[2])); x2 = Math.Max(x2, Math.Max(o[0], o[2]));
                    y1 = Math.Min(y1, Math.Min(o[1], o[3])); y2 = Math.Max(y2, Math.Max(o[1], o[3]));
                    any = true;
                }
                finally { ComLate.Release(t); }
            }
            return any ? new RectMm(x1, y1, x2, y2) : null;
        }
        finally
        {
            try
            {
                ComLate.CallAs(group, IidDrawingGroup, "Clear", false, true);
                ComLate.CallAs(group, IidDrawingGroup, "Delete", false);
            }
            catch (COMException) { /* временная группа */ }
            ComLate.Release(group);
        }
    }

    /// <summary>Освобождает собранные COM-объекты в конце чтения.</summary>
    private sealed class ComBag : IDisposable
    {
        private readonly List<object> _items = [];
        public object? Add(object? o) { if (o is not null) _items.Add(o); return o; }
        public void Dispose() { for (var i = _items.Count - 1; i >= 0; i--) ComLate.Release(_items[i]); }
    }
}
