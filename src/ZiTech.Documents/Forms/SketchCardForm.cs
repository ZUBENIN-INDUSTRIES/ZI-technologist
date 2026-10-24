using System.Buffers.Binary;
using ZiTech.Core.Model;
using ZiTech.Documents.Layout;

namespace ZiTech.Documents.Forms;

/// <summary>
/// КЭ — карта эскизов, ГОСТ 3.1105-84 ф.7/7а: лист на каждый эскиз операции, по умолчанию ф.7а (продолжение ОК).
/// Первому листу эскизов операции приложен вариант на ф.7 (<see cref="Page.FirstSheetVariant"/>); выбирает его
/// <see cref="DocumentSetBuilder"/>, если лист оказался первым в своём документе.
/// </summary>
internal sealed class SketchCardForm : GostForm
{
    public override string FormId => FormIds.SketchCard;
    public override string Title => "КЭ (ГОСТ 3.1105-84 ф.7/7а)";
    public override bool PerOperation => true;

    /// <summary>Поле эскиза с отступом от линий (как у образца), координаты формы.</summary>
    private static readonly (double X1, double Y1, double X2, double Y2) NextField = (6.35, 49.89, 290.34, 196.65);
    private static readonly (double X1, double Y1, double X2, double Y2) FirstField = (6.35, 54.0, 290.34, 200.5);

    private static readonly Dictionary<string, string> FirstOverrides = new()
    {
        ["ОК"] = "КЭ",
        ["Операционная карта"] = "Карта эскизов",
    };

    public override IEnumerable<Page> Layout(TechProcess p, CardDef card, DocContext ctx)
    {
        var next = FormGrid.Load("KE_3.1105-84_f7a");
        var first = FormGrid.Load("OK_3.1404-86_f3");
        var any = false;
        foreach (var op in Ops(p, card))
        {
            var index = 0;
            foreach (var sketch in op.Sketches)
            {
                byte[]? data = null;
                try { data = ctx.Asset?.Invoke(sketch.FileName); }
                catch (KeyNotFoundException) { }
                if (data == null || data.Length == 0)
                {
                    ctx.Log?.Report($"КЭ, операция {op.Number}: нет файла эскиза «{sketch.Title}».");
                    continue;
                }
                any = true;
                var w = Sheet(next, ctx, "ГОСТ 3.1105-84   Форма 7а", captionPt: 10.2);
                CardData.NextSheetStamp(w, next, p, card, op);
                PlaceImage(w, data, NextField);
                var page = w.Build("KE_3.1105-84_f7a", op.Id, "КЭ");
                if (index++ == 0)
                {
                    // Ф.7: штамп первого листа (как у ОК ф.3) и поле эскиза от 52.75.
                    var f = Sheet(first, ctx, "ГОСТ 3.1105-84   Форма 7", StampOnly(first, 52.75),
                        l => l.Baseline <= 52.75 || l.Baseline >= 201.5, FirstOverrides, 10.2);
                    CardData.FirstSheetStamp(f, first, p, card, op, ctx);
                    PlaceImage(f, data, FirstField);
                    page = page with { FirstSheetVariant = f.Build("KE_3.1105-84_f7", op.Id, "КЭ") };
                }
                yield return page;
            }
        }
        if (!any) ctx.Log?.Report("Эскизы не обнаружены — карта эскизов не сформирована.");
    }

    /// <summary>Вписать картинку в поле с сохранением пропорций, по центру.</summary>
    private static void PlaceImage(SheetWriter w, byte[] data, (double X1, double Y1, double X2, double Y2) f)
    {
        double fw = f.X2 - f.X1, fh = f.Y2 - f.Y1;
        double iw = fw, ih = fh;
        if (TryGetSize(data, out var px, out var py) && px > 0 && py > 0)
        {
            var k = Math.Min(fw / px, fh / py);
            iw = px * k;
            ih = py * k;
        }
        w.Image(f.X1 + (fw - iw) / 2, f.Y1 + (fh - ih) / 2, iw, ih, data);
    }

    /// <summary>Размер картинки в пикселях по заголовку PNG, JPEG или BMP.</summary>
    internal static bool TryGetSize(byte[] d, out int w, out int h)
    {
        w = h = 0;
        if (d.Length > 24 && d[0] == 0x89 && d[1] == 0x50 && d[2] == 0x4E && d[3] == 0x47)
        {
            w = BinaryPrimitives.ReadInt32BigEndian(d.AsSpan(16));
            h = BinaryPrimitives.ReadInt32BigEndian(d.AsSpan(20));
            return true;
        }
        if (d.Length > 26 && d[0] == (byte)'B' && d[1] == (byte)'M')
        {
            w = BinaryPrimitives.ReadInt32LittleEndian(d.AsSpan(18));
            h = Math.Abs(BinaryPrimitives.ReadInt32LittleEndian(d.AsSpan(22)));
            return true;
        }
        if (d.Length > 4 && d[0] == 0xFF && d[1] == 0xD8)
        {
            var i = 2;
            while (i + 9 < d.Length)
            {
                if (d[i] != 0xFF) { i++; continue; }
                var marker = d[i + 1];
                if (marker is >= 0xC0 and <= 0xCF && marker is not (0xC4 or 0xC8 or 0xCC))
                {
                    h = BinaryPrimitives.ReadUInt16BigEndian(d.AsSpan(i + 5));
                    w = BinaryPrimitives.ReadUInt16BigEndian(d.AsSpan(i + 7));
                    return true;
                }
                if (marker is 0xD8 or 0x01 || marker is >= 0xD0 and <= 0xD7) { i += 2; continue; }
                i += 2 + BinaryPrimitives.ReadUInt16BigEndian(d.AsSpan(i + 2));
            }
        }
        return false;
    }
}
