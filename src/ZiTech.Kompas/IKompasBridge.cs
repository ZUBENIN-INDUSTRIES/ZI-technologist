using ZiTech.Core.Drawings;

namespace ZiTech.Kompas;

/// <summary>
/// Связь с КОМПАС-3D. Все методы безопасны для UI: ошибки КОМПАС не бросаются наружу —
/// возвращается null/false, а текст ошибки остаётся в <see cref="LastError"/>.
/// </summary>
public interface IKompasBridge
{
    /// <summary>КОМПАС-3D установлен (зарегистрирован его COM-сервер).</summary>
    bool IsAvailable { get; }

    /// <summary>Есть подключение к экземпляру КОМПАС.</summary>
    bool IsConnected { get; }

    /// <summary>Текст для строки состояния: «КОМПАС: подключён v23», «КОМПАС: не найден»…</summary>
    string StatusText { get; }

    /// <summary>Последняя ошибка (по-русски) или null.</summary>
    string? LastError { get; }

    /// <summary>Сменилось подключение (событие приходит из рабочего потока КОМПАС).</summary>
    event EventHandler? StateChanged;

    /// <summary>Подключиться к запущенному КОМПАС; нет запущенного и <paramref name="startIfNotRunning"/> — запустить скрытый.</summary>
    Task<bool> ConnectAsync(bool startIfNotRunning);

    /// <summary>Данные активного документа КОМПАС (деталь или чертёж); null — нет документа или ошибка.</summary>
    Task<KompasDocInfo?> ReadActiveAsync();

    /// <summary>Данные файла <c>.m3d</c>/<c>.cdw</c> (открывается только для чтения и закрывается без сохранения).</summary>
    Task<KompasDocInfo?> ReadFileAsync(string path);

    /// <summary>Чертёж в PNG (все листы одной картинкой); null — ошибка. То же, что <see cref="ExportSheetAsync"/>, без габарита.</summary>
    Task<byte[]?> ExportSheetPngAsync(string cdwPath, int dpi = 200);

    // У новых методов есть умолчания «нет данных» — для подставных мостов в тестах.
    /// <summary>
    /// Чертёж в PNG (все листы одной картинкой) и всё для карты «лист → пиксель»: габарит документа в мм листа
    /// (его и покрывает картинка, плюс поле ≈0,5 мм) и разрешение. null — ошибка.
    /// </summary>
    Task<(byte[] Png, RectMm Gabarit, double Dpi)?> ExportSheetAsync(string cdwPath, int dpi = 200) =>
        Task.FromResult<(byte[] Png, RectMm Gabarit, double Dpi)?>(null);

    /// <summary>
    /// Лист чертежа векторным снимком EMF (все листы одним снимком по габариту документа) — для показа эскиза на экране
    /// линиями постоянной толщины. Координаты EMF — пиксели при <c>Dpi</c>, разбор — <see cref="EmfSheetReader"/>.
    /// null — ошибка или мост этого не умеет.
    /// </summary>
    Task<(byte[] Emf, RectMm Gabarit, double Dpi)?> ExportSheetVectorAsync(string cdwPath, int dpi = 1200) =>
        Task.FromResult<(byte[] Emf, RectMm Gabarit, double Dpi)?>(null);

    /// <summary>
    /// Все размеры всех видов чертежа. Открытый у пользователя в КОМПАС файл читается живым (с несохранёнными правками)
    /// и не закрывается; иначе открывается скрыто, только для чтения, и закрывается. <paramref name="withTextRects"/> —
    /// снять и габариты надписей (≈25 мс на размер). null — ошибка (текст — <see cref="LastError"/>).
    /// </summary>
    Task<DrawingSnapshot?> ReadDrawingAsync(string cdwPath, bool withTextRects) => Task.FromResult<DrawingSnapshot?>(null);

    /// <summary>
    /// Первый выделенный размер в активном 2D-документе КОМПАС пользователя и путь этого документа. КОМПАС не запускает.
    /// null — КОМПАС не запущен, документ не 2D или не сохранён, размер не выделен (причина — <see cref="LastError"/>).
    /// </summary>
    Task<(string Path, DrawingDimension Dimension)?> ReadSelectedDimensionAsync() =>
        Task.FromResult<(string Path, DrawingDimension Dimension)?>(null);

    /// <summary>Открыть файл в окне КОМПАС (КОМПАС становится видимым и дальше принадлежит пользователю).</summary>
    Task OpenInKompasAsync(string path);
}

/// <summary>Что взято из документа КОМПАС.</summary>
/// <param name="Path">Полный путь к файлу (пусто — документ не сохранён).</param>
/// <param name="Designation">Обозначение.</param>
/// <param name="Name">Наименование.</param>
/// <param name="Material">Материал — как в КОМПАС (может быть дробью «сортамент / материал»).</param>
/// <param name="MassKg">Масса, кг.</param>
public sealed record KompasDocInfo(string Path, string Designation, string Name, string Material, double? MassKg);

/// <summary>КОМПАС не установлен: всё недоступно, ошибок нет.</summary>
public sealed class NullKompasBridge : IKompasBridge
{
    public const string NotFound = "КОМПАС-3D не найден";

    public bool IsAvailable => false;
    public bool IsConnected => false;
    public string StatusText => "КОМПАС: не найден";
    public string? LastError => NotFound;

    public event EventHandler? StateChanged { add { } remove { } }

    public Task<bool> ConnectAsync(bool startIfNotRunning) => Task.FromResult(false);
    public Task<KompasDocInfo?> ReadActiveAsync() => Task.FromResult<KompasDocInfo?>(null);
    public Task<KompasDocInfo?> ReadFileAsync(string path) => Task.FromResult<KompasDocInfo?>(null);
    public Task<byte[]?> ExportSheetPngAsync(string cdwPath, int dpi = 200) => Task.FromResult<byte[]?>(null);
    public Task<(byte[] Png, RectMm Gabarit, double Dpi)?> ExportSheetAsync(string cdwPath, int dpi = 200) =>
        Task.FromResult<(byte[] Png, RectMm Gabarit, double Dpi)?>(null);
    public Task<DrawingSnapshot?> ReadDrawingAsync(string cdwPath, bool withTextRects) => Task.FromResult<DrawingSnapshot?>(null);
    public Task<(string Path, DrawingDimension Dimension)?> ReadSelectedDimensionAsync() =>
        Task.FromResult<(string Path, DrawingDimension Dimension)?>(null);
    public Task OpenInKompasAsync(string path) => Task.CompletedTask;
}
