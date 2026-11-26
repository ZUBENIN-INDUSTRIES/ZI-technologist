using ZiTech.Core.Drawings;

namespace ZiTech.Kompas;

/// <summary>
/// Картинка листа, (если мост прочитал размеры) источник для щелчков по ней и (если мост умеет) векторный снимок
/// листа <paramref name="Vector"/> — EMF с разрешением <c>Source.VectorDpi</c>.
/// </summary>
public sealed record SketchCapture(byte[] Png, SketchDrawingSource? Source, DrawingSnapshot? Snapshot, double Dpi, byte[]? Vector = null);

/// <summary>
/// Снимок листа чертежа для эскиза операции — один на программу («КОМПАС → Эскиз», пересъёмка) и помощник агента
/// <c>zitagent pack</c>.
/// </summary>
public static class SketchCaptures
{
    /// <summary>Разрешение снимка листа для эскиза.</summary>
    public const int Dpi = 200;
    /// <summary>Разрешение векторного снимка листа: шаг координат 0,02 мм, дуги разбиты мелко.</summary>
    public const int VectorDpi = 1200;

    /// <summary>
    /// Лист чертежа в PNG, размеры с прямоугольниками надписей и векторный снимок листа (по заходу в документ на каждое).
    /// Мост без нового экспорта (старый или подставной) — картинка без источника. null — КОМПАС не выдал лист.
    /// </summary>
    /// <param name="noFrame">
    /// «Без рамки»: оформление листа (<see cref="DrawingSnapshot.Frame"/>: рамка, всё вне неё, основная надпись, графа 26)
    /// выбрасывается, далёкий знак «в остальном» переносится к чертежу, картинка вырезается по оставшемуся с полем
    /// <see cref="SheetCrop.MarginMm"/>; <see cref="SketchDrawingSource.Crop"/> — что она покрывает,
    /// <see cref="SketchDrawingSource.Frame"/> — что выброшено и сдвинуто (так же режется вектор при чтении).
    /// Листы берутся из КОМПАС (<see cref="DrawingSnapshot.Frame"/>), не легли в габарит — ищутся рамки в векторном снимке
    /// (<see cref="SheetFrameDetector"/>); не нашлись и там — вырезка по <see cref="DrawingSnapshot.Content"/>; мост не прочитал
    /// чертёж — лист целиком.
    /// </param>
    public static async Task<SketchCapture?> CaptureAsync(IKompasBridge bridge, string cdwPath, int dpi = Dpi, bool noFrame = false)
    {
        if (await bridge.ExportSheetAsync(cdwPath, dpi) is { Png.Length: > 0 } export)
        {
            var snapshot = await bridge.ReadDrawingAsync(cdwPath, true);
            SketchDrawingSource? source = null;
            var png = export.Png;
            // Векторный снимок годится, только если снят с того же габарита, что и картинка с надписями
            byte[]? vector = null;
            double vectorDpi = 0;
            if (snapshot is not null && await bridge.ExportSheetVectorAsync(cdwPath, VectorDpi) is { Emf.Length: > 0 } v
                && v.Gabarit == export.Gabarit && EmfSheetReader.IsEmf(v.Emf))
                (vector, vectorDpi) = (v.Emf, v.Dpi);
            if (snapshot is not null)
            {
                source = SketchDrawingSource.From(snapshot, export.Dpi);
                source.VectorDpi = vectorDpi;
                source.DocumentGabarit = export.Gabarit;      // картинка покрывает габарит экспорта
                source.NoFrame = noFrame;
                if (noFrame)
                {
                    source.Version = SketchDrawingSource.CurrentVersion;
                    var frame = snapshot.Frame is { } f && f.FitsIn(export.Gabarit) ? f : null;
                    if (frame is null && vector is not null)
                    {
                        // КОМПАС не назвал листы — рамка из векторного снимка; ТТ и знак шероховатости — те же
                        try { frame = SheetFrameDetector.Detect(EmfSheetReader.Read(vector, export.Gabarit, vectorDpi)); }
                        catch (Exception e) when (e is InvalidDataException or ArgumentException or IndexOutOfRangeException) { frame = null; }
                        if (frame is not null && snapshot.Frame is { } sf) frame.Keep.AddRange(sf.Keep);
                        else if (frame is not null && snapshot.Rough is { } r) frame.Keep.Add(r);
                    }
                    if (frame is not null
                        && SheetImageCrop.WithoutFrame(png, export.Gabarit, export.Dpi, frame, source.Dimensions.Select(d => d.Rect), snapshot.Rough) is { } clean)
                    {
                        (png, source.Crop) = clean;
                        source.Frame = frame;
                    }
                    else if (snapshot.Content is { } content && SheetCrop.Around(content, export.Gabarit) is { } crop
                        && SheetImageCrop.Crop(png, export.Gabarit, export.Dpi, crop) is { } cut)
                        (png, source.Crop) = cut;
                }
            }
            if (source is null) vector = null;
            return new SketchCapture(png, source, snapshot, export.Dpi, vector);
        }
        var sheet = await bridge.ExportSheetPngAsync(cdwPath, dpi);
        return sheet is { Length: > 0 } ? new SketchCapture(sheet, null, null, dpi) : null;
    }
}
