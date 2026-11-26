namespace ZiTech.Core.Drawings;

/// <summary>Состояние ссылки после последней сверки с чертежом.</summary>
public enum DrawingLinkStatus
{
    /// <summary>Значение в технологии совпадает с чертежом.</summary>
    Ok,
    /// <summary>Сверка обновила значение — пометка для технолога, снимается <see cref="DimensionSync.Acknowledge"/>.</summary>
    Changed,
    /// <summary>Размер в чертеже не найден; в технологии осталось последнее значение.</summary>
    Lost,
}

/// <summary>
/// Ссылка размера в тексте (<see cref="Text.DimensionObj.Link"/>) на размер чертежа КОМПАС.
/// Сам размер хранит последний снимок значения; здесь — только «откуда он».
/// </summary>
public sealed class DrawingLink
{
    /// <summary>Эскиз, на котором размер указали щелчком; null — взят из выделения в КОМПАС.</summary>
    public Guid? SketchId { get; set; }
    /// <summary>Путь к чертежу <c>.cdw</c>.</summary>
    public string CdwPath { get; set; } = "";
    /// <summary><c>IDrawingObject1.Id</c> — устойчив внутри файла.</summary>
    public long ObjectId { get; set; }
    /// <summary>Номер вида — для запасного сопоставления.</summary>
    public int ViewNumber { get; set; }
    public DrawingDimensionKind Kind { get; set; }
    /// <summary>Отпечаток геометрии привязки (<see cref="DrawingDimension.Anchor"/>) — для запасного сопоставления.</summary>
    public string Anchor { get; set; } = "";
    public DrawingLinkStatus Status { get; set; }
    /// <summary>
    /// Когда сверка последний раз меняла ссылку (создание, обновление значения, потеря, перепривязка).
    /// Сверка без расхождений время не трогает — иначе таймер делал бы документ «изменённым».
    /// </summary>
    public DateTime? CheckedAtUtc { get; set; }
}

/// <summary>Надпись размера на картинке эскиза: Id размера чертежа и габарит надписи в мм листа.</summary>
public readonly record struct SketchDimensionRect(long Id, RectMm Rect);

/// <summary>
/// Откуда снята картинка эскиза (<see cref="Model.Sketch.Source"/>): всё, что нужно, чтобы щелчок по картинке
/// нашёл размер без запущенного КОМПАС. Картинка и прямоугольники снимаются в одном заходе в документ.
/// </summary>
public sealed class SketchDrawingSource
{
    /// <summary>Путь к чертежу <c>.cdw</c>.</summary>
    public string CdwPath { get; set; } = "";
    /// <summary>Разрешение экспорта PNG.</summary>
    public double Dpi { get; set; }
    /// <summary>Габарит документа на момент снимка — его покрывает PNG.</summary>
    public RectMm DocumentGabarit { get; set; }
    /// <summary>Надписи размеров на момент снимка картинки.</summary>
    public List<SketchDimensionRect> Dimensions { get; set; } = [];
    /// <summary>
    /// Сами размеры на момент снимка — из них щелчок по эскизу делает ссылку без запущенного КОМПАС.
    /// null — файл старой версии (тогда размер читается из КОМПАС).
    /// </summary>
    public List<DrawingDimension>? Details { get; set; }
    /// <summary>Когда прочитаны <see cref="Details"/>; null — неизвестно.</summary>
    public DateTime? ReadAtUtc { get; set; }
    /// <summary>
    /// Разрешение векторного снимка листа (<see cref="Model.Sketch.VectorFileName"/>, EMF): его координаты — пиксели
    /// этого разрешения. 0 — векторного снимка нет.
    /// </summary>
    public double VectorDpi { get; set; }
    /// <summary>
    /// Снят «Без рамки» (лента «КОМПАС → Эскиз»): пересъёмка («Обновить из КОМПАС») снимает так же.
    /// Нет в старом файле — false.
    /// </summary>
    public bool NoFrame { get; set; }
    /// <summary>
    /// Что покрывает картинка, если она вырезана из листа («Без рамки»), мм листа; null — весь
    /// <see cref="DocumentGabarit"/>. Векторный снимок хранится целиком и режется при чтении (<see cref="ReadVector"/>).
    /// </summary>
    public RectMm? Crop { get; set; }
    /// <summary>
    /// «Без рамки»: оформление листа, выброшенное из картинки, и перенесённый знак «в остальном» — так же режется
    /// векторный снимок при чтении. null — старый файл или лист не распознан (тогда только <see cref="Crop"/>).
    /// </summary>
    public SheetFrame? Frame { get; set; }
    /// <summary>
    /// Каким способом снят «Без рамки»: 0 — до 0.2.4 (рамку искали только на одном листе без видов за его краем —
    /// такой эскиз «Обновить из КОМПАС» и «Переснять» снимают заново), <see cref="CurrentVersion"/> — нынешний.
    /// </summary>
    public int Version { get; set; }
    /// <summary>Нынешний способ съёмки «Без рамки».</summary>
    public const int CurrentVersion = 2;
    /// <summary>Снят «Без рамки» прежним способом — переснять.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsOutdated => NoFrame && Version < CurrentVersion;

    /// <summary>Источник по снимку чертежа: берутся размеры, у которых мост прочитал габарит надписи.</summary>
    public static SketchDrawingSource From(DrawingSnapshot snapshot, double dpi) => new()
    {
        CdwPath = snapshot.Path,
        Dpi = dpi,
        DocumentGabarit = snapshot.DocumentGabarit,
        Dimensions = snapshot.Dimensions.Where(d => d.TextRect is not null)
            .Select(d => new SketchDimensionRect(d.Id, d.TextRect!.Value)).ToList(),
        Details = snapshot.Dimensions.ToList(),
        ReadAtUtc = snapshot.ReadAtUtc,
    };

    /// <summary>Сохранённый размер по Id; null — нет такого или файл старой версии.</summary>
    public DrawingDimension? Find(long id) => Details?.FirstOrDefault(d => d.Id == id);

    /// <summary>Карта «мм листа ↔ пиксели» для картинки эскиза фактического размера.</summary>
    public SheetPixelMap CreateMap(int pixelWidth, int pixelHeight) => new(Crop ?? DocumentGabarit, Dpi, pixelWidth, pixelHeight);

    /// <summary>
    /// Векторный снимок листа (EMF с разрешением <see cref="VectorDpi"/>): без оформления (<see cref="Frame"/>) и
    /// вырезанный по <see cref="Crop"/>, если они заданы.
    /// </summary>
    public SheetVector ReadVector(byte[] emf)
    {
        var v = EmfSheetReader.Read(emf, DocumentGabarit, VectorDpi);
        if (Frame is { } f) v = v.WithoutFrame(f, Dimensions.Select(d => d.Rect));
        return Crop is { } c ? v.CropTo(c) : v;
    }
}
