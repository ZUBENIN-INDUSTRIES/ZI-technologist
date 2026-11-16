using System.Runtime.InteropServices;
using ZiTech.Core.Drawings;

namespace ZiTech.Kompas;

/// <summary>
/// КОМПАС-3D через COM с поздним связыванием (API7, запуск — через API5), в собственном STA-потоке.
/// Подключается к запущенному пользователем КОМПАС (его не закрывает и его документы не трогает) или запускает
/// скрытый экземпляр, который закрывается в <see cref="Dispose"/>. Ошибки → null/false и <see cref="LastError"/>.
/// Если в настройках задан путь к КОМПАС (<see cref="ExecutablePath"/>), запускается и открывает файлы именно он
/// (видимым окном — его не закрываем).
/// </summary>
public sealed class KompasBridge : IKompasBridge, IDisposable
{
    public const string ProgId7 = "KOMPAS.Application.7";
    public const string ProgId5 = "Kompas.Application.5";

    // Константы КОМПАС (Kompas6Constants)
    private const int DocDrawing = 1, DocPart = 4, DocAssembly = 5;
    private const int CloseDoNotSave = 0;
    private const int HideMessageNo = 2;
    private const int ObjectRasterConvertParameters = 10130;
    private const int RasterPng = 3, RasterEmf = 17, ColorBpp24 = 24, ColorObject = 3;
    private const int MultiPageOneImage = 2; // ksMultiPageOn2 — все листы одной картинкой по габариту документа
    private static readonly Guid IidKompasDocument1 = new("58890fe8-e671-4561-994a-600dd29032e4");

    // Графы основной надписи (ГОСТ 2.104): 1 — наименование, 2 — обозначение, 3 — материал, 5 — масса
    private const int CellName = 1, CellDesignation = 2, CellMaterial = 3, CellMass = 5;

    private static readonly TimeSpan StartTimeout = TimeSpan.FromSeconds(120);
    private static readonly TimeSpan CallTimeout = TimeSpan.FromSeconds(90);

    private readonly object _gate = new();
    private StaWorker? _worker;
    private object? _app7;          // IApplication (API7)
    private object? _app5;          // KompasObject (API5) — только у запущенного нами
    private bool _startedByUs;
    private string? _version;
    private string? _lastError;
    private bool _disposed;
    private readonly Func<string?> _kompasPath;
    private readonly bool _registered;

    /// <param name="kompasPath">Путь к исполняемому файлу КОМПАС из настроек (читается при каждом обращении); пусто — не задан.</param>
    public KompasBridge(Func<string?>? kompasPath = null)
    {
        _kompasPath = kompasPath ?? (() => null);
        _registered = Type.GetTypeFromProgID(ProgId7) is not null;
        IsAvailable = _registered || ExecutablePath is not null;
    }

    public bool IsAvailable { get; }

    /// <summary>Путь к КОМПАС из настроек, если он задан и файл существует; иначе null (КОМПАС ищется по реестру).</summary>
    public string? ExecutablePath
    {
        get
        {
            var path = (_kompasPath() ?? "").Trim().Trim('"');
            if (path.Length == 0) return null;
            try { return File.Exists(path) ? Path.GetFullPath(path) : null; }
            catch (Exception e) when (e is ArgumentException or NotSupportedException or IOException) { return null; }
        }
    }
    public bool IsConnected => _app7 is not null;
    public string? LastError => _lastError;

    public string StatusText =>
        !IsAvailable ? "КОМПАС: не найден"
        : IsConnected ? $"КОМПАС: подключён{(_version is null ? "" : " " + _version)}"
        : "КОМПАС: не подключён";

    public event EventHandler? StateChanged;

    // ── Публичные операции ──

    public Task<bool> ConnectAsync(bool startIfNotRunning) =>
        Run(() => EnsureConnected(startIfNotRunning), false, StartTimeout);

    public Task<KompasDocInfo?> ReadActiveAsync() => Run<KompasDocInfo?>(() =>
    {
        if (!EnsureConnected(false)) throw new KompasException("КОМПАС не запущен — откройте деталь или чертёж в КОМПАС-3D.");
        var doc = ComLate.Get(_app7!, "ActiveDocument") ?? throw new KompasException("В КОМПАС нет активного документа.");
        try { return ReadDocument(doc); }
        finally { ComLate.Release(doc); }
    }, null, CallTimeout);

    public Task<KompasDocInfo?> ReadFileAsync(string path) => Run<KompasDocInfo?>(() =>
        WithDocument(path, ReadDocument), null, StartTimeout);

    public async Task<byte[]?> ExportSheetPngAsync(string cdwPath, int dpi = 200) =>
        (await ExportSheetAsync(cdwPath, dpi).ConfigureAwait(false))?.Png;

    public Task<(byte[] Png, RectMm Gabarit, double Dpi)?> ExportSheetAsync(string cdwPath, int dpi = 200) =>
        Run<(byte[] Png, RectMm Gabarit, double Dpi)?>(() => WithDocument(cdwPath, doc =>
        {
            dpi = Math.Clamp(dpi, 50, 600);
            var png = ExportRaster(doc, dpi, RasterPng, "png");
            // PNG и габарит — в одном заходе в документ, иначе картинка и прямоугольники могут разойтись
            return (png, KompasDrawings.DocumentGabarit(doc), (double)dpi);
        }), null, StartTimeout);

    public Task<(byte[] Emf, RectMm Gabarit, double Dpi)?> ExportSheetVectorAsync(string cdwPath, int dpi = 1200) =>
        Run<(byte[] Emf, RectMm Gabarit, double Dpi)?>(() => WithDocument(cdwPath, doc =>
        {
            dpi = Math.Clamp(dpi, 100, 2400);
            var emf = ExportRaster(doc, dpi, RasterEmf, "emf");
            if (!EmfSheetReader.IsEmf(emf)) throw new KompasException("КОМПАС не сохранил чертёж в EMF.");
            return (emf, KompasDrawings.DocumentGabarit(doc), (double)dpi);
        }), null, StartTimeout);

    public Task<DrawingSnapshot?> ReadDrawingAsync(string cdwPath, bool withTextRects) => Run<DrawingSnapshot?>(() =>
        WithDocument(cdwPath, doc =>
        {
            if (Convert.ToInt32(ComLate.Get(doc, "DocumentType")) != DocDrawing)
                throw new KompasException($"{Path.GetFileName(cdwPath)} — не чертёж КОМПАС.");
            try { return KompasDrawings.ReadSnapshot(doc, Path.GetFullPath(cdwPath), withTextRects); }
            catch (COMException e) { throw new KompasException($"КОМПАС не отдал размеры чертежа {Path.GetFileName(cdwPath)}: {e.Message}"); }
        }), null, StartTimeout);

    public Task<(string Path, DrawingDimension Dimension)?> ReadSelectedDimensionAsync() => Run<(string Path, DrawingDimension Dimension)?>(() =>
    {
        // КОМПАС не запускаем: выделить размер можно только в открытом окне пользователя
        if (!EnsureConnected(false)) throw new KompasException("КОМПАС не запущен — откройте чертёж и выделите размер.");
        var doc = ComLate.Get(_app7!, "ActiveDocument") ?? throw new KompasException("В КОМПАС нет активного документа.");
        try
        {
            // Пока открыт скрытый документ, активным становится он — выделения пользователя в нём нет
            if (ComLate.Get(doc, "Visible") is false) throw new KompasException("КОМПАС занят — повторите через секунду.");
            if (!KompasDrawings.Is2D(doc)) throw new KompasException("Активный документ КОМПАС — не чертёж.");
            var path = ComLate.Str(ComLate.Get(doc, "PathName"));
            if (path.Length == 0) throw new KompasException("Чертёж в КОМПАС не сохранён — сохраните его, чтобы сослаться на размер.");
            DrawingDimension? dim;
            try { dim = KompasDrawings.ReadSelected(doc, true); }
            catch (COMException e) { throw new KompasException($"КОМПАС не отдал выделенный размер: {e.Message}"); }
            if (dim is null) throw new KompasException("В КОМПАС не выделен размер.");
            return (path, dim);
        }
        finally { ComLate.Release(doc); }
    }, null, CallTimeout);

    public Task OpenInKompasAsync(string path) => Run(() =>
    {
        if (!File.Exists(path)) throw new KompasException($"Файл не найден: {path}");
        // Нет КОМПАС пользователя — запускаем его обычным путём (по ассоциации файла), а не через COM:
        // экземпляр, запущенный через COM, закрывается вместе с нашей программой.
        if (!EnsureConnected(false) || _startedByUs)
        {
            // Свой скрытый экземпляр закрываем, иначе файл по ассоциации откроется в нём — невидимо.
            if (_startedByUs && _app7 is not null)
            {
                try { ComLate.Call(_app7, "Quit"); } catch { /* уже закрыт */ }
                Drop();
                Thread.Sleep(1500);
            }
            if (ExecutablePath is { } exe)
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe) { ArgumentList = { path }, UseShellExecute = false });
            else
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true });
            return true;
        }
        var app = _app7!;
        var existing = FindOpen(path);
        if (existing is not null)
        {
            ComLate.Set(existing, "Active", true);
            ComLate.Release(existing);
        }
        else
        {
            var docs = ComLate.Get(app, "Documents")!;
            try { ComLate.Release(ComLate.Call(docs, "Open", path, true, false)); }
            finally { ComLate.Release(docs); }
        }
        return true;
    }, false, StartTimeout);

    // ── Подключение ──

    private bool EnsureConnected(bool start)
    {
        if (_app7 is not null)
        {
            try { _ = ComLate.Get(_app7, "Visible"); return true; }
            catch (Exception ex) when (IsDisconnected(ex)) { Drop(); }
        }
        if (!IsAvailable) throw new KompasException(NullKompasBridge.NotFound);

        var running = ComLate.GetActive(ProgId7);
        if (running is not null)
        {
            _app7 = running;
            _startedByUs = false;
        }
        else
        {
            if (!start) return false;
            if (ExecutablePath is { } exe) return LaunchAndAttach(exe);
            var t = Type.GetTypeFromProgID(ProgId5) ?? throw new KompasException(NullKompasBridge.NotFound);
            var k5 = Activator.CreateInstance(t) ?? throw new KompasException("КОМПАС-3D не запустился.");
            ComLate.Set(k5, "Visible", false);
            _app5 = k5;
            _app7 = ComLate.Call(k5, "ksGetApplication7") ?? throw new KompasException("КОМПАС-3D не отдал API7.");
            _startedByUs = true;
        }
        try { _version = ReadVersion(_app7); } catch { _version = null; }
        RaiseChanged();
        return true;
    }

    /// <summary>Запустить КОМПАС из настроек (обычным окном) и дождаться, пока он зарегистрируется в системе.</summary>
    private bool LaunchAndAttach(string exe)
    {
        if (!_registered)
            throw new KompasException($"КОМПАС-3D ({exe}) не зарегистрирован в системе как COM-сервер — данные из него взять нельзя. Переустановите КОМПАС.");
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe) { UseShellExecute = false });
        var deadline = DateTime.UtcNow + StartTimeout - TimeSpan.FromSeconds(5);
        while (DateTime.UtcNow < deadline)
        {
            Thread.Sleep(500);
            if (ComLate.GetActive(ProgId7) is not { } app) continue;
            _app7 = app;
            _startedByUs = false;   // видимое окно пользователя — при выходе не закрываем
            try { _version = ReadVersion(_app7); } catch { _version = null; }
            RaiseChanged();
            return true;
        }
        throw new KompasException($"КОМПАС-3D ({exe}) не запустился.");
    }

    private static string? ReadVersion(object app)
    {
        var name = ComLate.Str(ComLate.Get(app, "ApplicationName", true));
        var m = System.Text.RegularExpressions.Regex.Match(name, @"v\d+");
        return m.Success ? m.Value : null;
    }

    private static bool IsDisconnected(Exception ex)
    {
        var e = ex is System.Reflection.TargetInvocationException { InnerException: { } inner } ? inner : ex;
        return e is COMException or InvalidComObjectException;
    }

    private void Drop()
    {
        ComLate.Release(_app7);
        ComLate.Release(_app5);
        _app7 = _app5 = null;
        _startedByUs = false;
        _version = null;
        RaiseChanged();
    }

    // ── Документы ──

    /// <summary>Уже открытый в КОМПАС документ с этим путём (его не закрываем).</summary>
    private object? FindOpen(string path)
    {
        var docs = ComLate.Get(_app7!, "Documents")!;
        try
        {
            var count = Convert.ToInt32(ComLate.Get(docs, "Count"));
            for (var i = 0; i < count; i++)
            {
                var d = ComLate.Get(docs, "Item", i);
                if (d is null) continue;
                if (KompasText.SamePath(ComLate.Str(ComLate.Get(d, "PathName")), path)) return d;
                ComLate.Release(d);
            }
            return null;
        }
        finally { ComLate.Release(docs); }
    }

    /// <summary>Открыть файл скрыто и только для чтения, выполнить, закрыть без сохранения. Открытый пользователем — не закрывать.</summary>
    private T WithDocument<T>(string path, Func<object, T> work)
    {
        if (!File.Exists(path)) throw new KompasException($"Файл не найден: {path}");
        EnsureConnected(true);
        var app = _app7!;
        var doc = FindOpen(path);
        var ours = doc is null;
        var hide = ComLate.Get(app, "HideMessage");
        try
        {
            ComLate.Set(app, "HideMessage", HideMessageNo);
            if (doc is null)
            {
                var docs = ComLate.Get(app, "Documents")!;
                try { doc = ComLate.Call(docs, "Open", path, false, true); }
                finally { ComLate.Release(docs); }
                if (doc is null) throw new KompasException($"КОМПАС не открыл файл {Path.GetFileName(path)} (возможно, он из более новой версии).");
            }
            return work(doc);
        }
        finally
        {
            if (doc is not null)
            {
                if (ours) try { ComLate.Call(doc, "Close", CloseDoNotSave); } catch { /* уже закрыт */ }
                ComLate.Release(doc);
            }
            try { ComLate.Set(app, "HideMessage", hide); } catch { /* КОМПАС закрыт */ }
        }
    }

    private static KompasDocInfo ReadDocument(object doc)
    {
        var path = ComLate.Str(ComLate.Get(doc, "PathName"));
        var type = Convert.ToInt32(ComLate.Get(doc, "DocumentType"));
        return type switch
        {
            DocPart or DocAssembly => ReadModel(doc, path),
            DocDrawing => ReadDrawing(doc, path),
            _ => throw new KompasException("Нужна деталь (.m3d) или чертёж (.cdw)."),
        };
    }

    private static KompasDocInfo ReadModel(object doc, string path)
    {
        var part = ComLate.Get(doc, "TopPart") ?? throw new KompasException("В модели нет детали.");
        try
        {
            var designation = KompasText.Clean(ComLate.Str(ComLate.Get(part, "Marking")));
            var name = KompasText.Clean(ComLate.Str(ComLate.Get(part, "Name")));
            var material = ComLate.Str(ComLate.Get(part, "Material"));
            // IPart7.Mass — в граммах
            double? mass = null;
            try
            {
                var g = Convert.ToDouble(ComLate.Get(part, "Mass"));
                if (g > 0) mass = g / 1000.0;
            }
            catch (Exception ex) when (ex is not KompasException) { /* массы нет */ }
            return new KompasDocInfo(path, designation, name, material, mass);
        }
        finally { ComLate.Release(part); }
    }

    private static KompasDocInfo ReadDrawing(object doc, string path)
    {
        var sheets = ComLate.Get(doc, "LayoutSheets") ?? throw new KompasException("В чертеже нет листов.");
        object? sheet = null, stamp = null;
        try
        {
            sheet = ComLate.Get(sheets, "Item", 0) ?? throw new KompasException("В чертеже нет листов.");
            stamp = ComLate.Get(sheet, "Stamp") ?? throw new KompasException("На листе нет основной надписи.");
            string Cell(int n)
            {
                var t = ComLate.Get(stamp, "Text", n);
                try { return t is null ? "" : ComLate.Str(ComLate.Get(t, "Str")); }
                finally { ComLate.Release(t); }
            }
            var material = Cell(CellMaterial);
            return new KompasDocInfo(path, KompasText.Clean(Cell(CellDesignation)), KompasText.Clean(Cell(CellName)),
                material, KompasText.ParseMass(Cell(CellMass)));
        }
        finally
        {
            ComLate.Release(stamp);
            ComLate.Release(sheet);
            ComLate.Release(sheets);
        }
    }

    /// <summary>
    /// Лист в файл через <c>SaveAsToRasterFormat</c>: PNG (3) или EMF (17 — вектор: перья, отрезки, знаки текста;
    /// координаты — пиксели при <paramref name="dpi"/>). <c>SaveAs</c>/<c>SaveAsEx</c> с расширением .svg/.dxf/.pdf
    /// формат не меняют — пишут тот же .cdw.
    /// </summary>
    private static byte[] ExportRaster(object doc, int dpi, int format, string ext)
    {
        if (Convert.ToInt32(ComLate.Get(doc, "DocumentType")) != DocDrawing)
            throw new KompasException("В картинку выводится только чертёж (.cdw).");
        var rp = ComLate.CallAs(doc, IidKompasDocument1, "GetInterface", false, ObjectRasterConvertParameters)
                 ?? throw new KompasException("КОМПАС не дал параметры растра.");
        var file = Path.Combine(Path.GetTempPath(), $"zitech-kompas-{Guid.NewGuid():N}.{ext}");
        try
        {
            ComLate.Set(rp, "RasterFormat", format);
            ComLate.Set(rp, "ColorBPP", ColorBpp24);
            ComLate.Set(rp, "ColorType", ColorObject);
            ComLate.Set(rp, "Resolution", dpi);
            ComLate.Set(rp, "Scale", 1.0);
            ComLate.Set(rp, "GreyScale", false);
            ComLate.Set(rp, "OnlyThinLine", false);
            // Не 0: тогда у многолистового чертежа КОМПАС пишет «имя(1).png», «имя(2).png»… вместо «имя.png»
            ComLate.Set(rp, "MultiPageOutput", MultiPageOneImage);
            var ok = ComLate.CallAs(doc, IidKompasDocument1, "SaveAsToRasterFormat", false, file, rp);
            var written = File.Exists(file) ? file : Path.ChangeExtension(file, null) + "(1)." + ext;
            if (ok is false || !File.Exists(written)) throw new KompasException($"КОМПАС не сохранил чертёж в {ext.ToUpperInvariant()}.");
            return File.ReadAllBytes(written);
        }
        finally
        {
            ComLate.Release(rp);
            foreach (var f in Directory.EnumerateFiles(Path.GetDirectoryName(file)!, Path.GetFileNameWithoutExtension(file) + "*." + ext))
                try { File.Delete(f); } catch (IOException) { /* временный файл */ }
        }
    }

    // ── Поток и ошибки ──

    private async Task<T> Run<T>(Func<T> work, T onError, TimeSpan timeout)
    {
        if (_disposed) return onError;
        if (!IsAvailable)
        {
            _lastError = NullKompasBridge.NotFound;
            return onError;
        }
        StaWorker worker;
        lock (_gate)
        {
            if (_worker is null || _worker.IsHung)
            {
                // Зависший поток бросаем вместе с его COM-объектами — они принадлежат ему
                _worker?.Dispose();
                if (_worker is not null) { _app7 = _app5 = null; _startedByUs = false; }
                _worker = new StaWorker("КОМПАС COM");
            }
            worker = _worker;
        }
        try
        {
            var result = await worker.Run(work, timeout).ConfigureAwait(false);
            _lastError = null;
            return result;
        }
        catch (Exception ex)
        {
            _lastError = Describe(ex);
            if (worker.IsHung) RaiseChanged();
            return onError;
        }
    }

    private static string Describe(Exception ex)
    {
        while (ex is System.Reflection.TargetInvocationException { InnerException: { } inner }) ex = inner;
        return ex switch
        {
            KompasException => ex.Message,
            TimeoutException => ex.Message,
            COMException c => $"Ошибка КОМПАС: {c.Message} (0x{c.HResult:X8})",
            _ => $"Ошибка КОМПАС: {ex.Message}",
        };
    }

    private void RaiseChanged()
    {
        try { StateChanged?.Invoke(this, EventArgs.Empty); } catch { /* подписчик не должен ронять КОМПАС */ }
    }

    /// <summary>Закрыть запущенный нами КОМПАС; запущенный пользователем — только отпустить.</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        var worker = _worker;
        if (worker is null || worker.IsHung) return;
        worker.RunSync(() =>
        {
            if (_startedByUs && _app7 is not null)
                try { ComLate.Call(_app7, "Quit"); } catch { /* уже закрыт */ }
            ComLate.Release(_app7);
            ComLate.Release(_app5);
            _app7 = _app5 = null;
        }, TimeSpan.FromSeconds(20));
        worker.Dispose();
    }
}

/// <summary>Ожидаемая ошибка КОМПАС с текстом для пользователя.</summary>
public sealed class KompasException(string message) : Exception(message);
