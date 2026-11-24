using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using ZiTech.App.Shell;
using ZiTech.App.ViewModels;
using ZiTech.App.Views.Sketches;
using ZiTech.App.Views.StepText;
using ZiTech.Core.Drawings;
using ZiTech.Core.Editing;
using ZiTech.Core.Model;
using ZiTech.Core.Text;
using ZiTech.Kompas;

namespace ZiTech.App.Views.Kompas;

/// <summary>
/// Картинка листа, (если мост прочитал размеры) источник для щелчков по ней и (если мост умеет) векторный снимок
/// листа <paramref name="Vector"/> — EMF с разрешением <c>Source.VectorDpi</c>.
/// </summary>
public sealed record SketchCapture(byte[] Png, SketchDrawingSource? Source, DrawingSnapshot? Snapshot, double Dpi, byte[]? Vector = null);

/// <summary>Чем кончилось «Обновить из КОМПАС».</summary>
/// <param name="Plan">План сверки (последний — после пересъёмки эскизов).</param>
/// <param name="Applied">Правка выполнена (один шаг отмены).</param>
/// <param name="Sketches">Сколько эскизов переснято.</param>
public sealed record SyncOutcome(SyncPlan Plan, bool Applied, int Updated, int Relinked, int Lost, int Unavailable, int Sketches);

/// <summary>Ожидающая перепривязка: размер <paramref name="DimensionId"/> в тексте узла <paramref name="NodeId"/>.</summary>
public sealed record RelinkRequest(DocumentViewModel Document, Guid NodeId, Guid DimensionId, bool WasPickMode);

/// <summary>
/// Размеры чертежа КОМПАС как ссылки в тексте: щелчок по размеру на эскизе (режим «Размеры чертежа»), «Размер из КОМПАС»
/// (выделенный в КОМПАС), «Обновить из КОМПАС» (сверка <see cref="DimensionSync"/> + пересъёмка эскизов одной правкой),
/// перепривязка и «Принять изменения». Обращения к КОМПАС — по одному (<see cref="IsBusy"/>): таймер и кнопки не
/// идут параллельно, «выделенный размер» не спрашивается, пока мост держит скрытый документ.
/// </summary>
public sealed partial class DrawingLinks : ObservableObject, IDimensionLinkActions
{
    /// <summary>Разрешение снимка листа для эскиза.</summary>
    public const int Dpi = 200;
    /// <summary>Разрешение векторного снимка листа: шаг координат 0,02 мм, дуги разбиты мелко.</summary>
    public const int VectorDpi = 1200;
    public const string Caption = "Размеры из КОМПАС";
    public const string NoTargetText = "Выберите переход: размер вставляется в текст текущего перехода.";
    public const string AngularText = "Угловые размеры ссылкой не вставляются — вставьте угол вручную (Alt+A).";
    public const string OtherKindText = "Этот вид размера ссылкой не вставляется: ссылкой бывают линейные, диаметральные и радиальные размеры.";
    public const string BusyText = "КОМПАС: подождите, идёт обмен с КОМПАС.";

    /// <summary>Снимок для щелчка годится столько, сколько прошло с чтения (повторные щелчки — без похода в КОМПАС).</summary>
    public static readonly TimeSpan FreshSnapshot = TimeSpan.FromSeconds(30);

    private readonly IKompasBridge _bridge;
    private readonly IShell _shell;
    private readonly TextInsertService _text;
    private readonly ZiTech.Storage.AppSettings? _settings;
    private bool _noFrame;
    private readonly Dictionary<string, DrawingSnapshot> _cache = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<Guid, string> _notes = [];
    private int _busy;
    private bool _quietFailureShown;

    public DrawingLinks(IKompasBridge bridge, IShell shell, TextInsertService text, ZiTech.Storage.AppSettings? settings = null)
    {
        _bridge = bridge;
        _shell = shell;
        _text = text;
        _settings = settings;
    }

    /// <summary>
    /// «Без рамки» (<see cref="ZiTech.Storage.AppSettings.KompasNoFrame"/>): новый эскиз из КОМПАС — только чертёж,
    /// без рамки и основной надписи. Пересъёмка берёт режим самого эскиза (<see cref="SketchDrawingSource.NoFrame"/>).
    /// </summary>
    public bool NoFrame
    {
        get => _settings?.KompasNoFrame ?? _noFrame;
        set { if (_settings is not null) _settings.KompasNoFrame = value; else _noFrame = value; }
    }

    public IKompasBridge Bridge => _bridge;

    /// <summary>Идёт обмен с КОМПАС (чтение, экспорт листа, выделенный размер).</summary>
    public bool IsBusy => _busy > 0;

    /// <summary>
    /// Режим «Размеры чертежа» на эскизах: подсветка надписей, щелчок — размер в текст перехода. Включён сразу:
    /// приложил чертёж — можно ссылаться на размеры; значок на эскизе его выключает.
    /// </summary>
    [ObservableProperty] private bool _pickMode = true;

    /// <summary>Ждём щелчка по размеру для перепривязки; null — нет.</summary>
    public RelinkRequest? PendingRelink { get; private set; }

    partial void OnPickModeChanged(bool value)
    {
        if (value || PendingRelink is null) return;
        PendingRelink = null;
        OnPropertyChanged(nameof(PendingRelink));
    }

    /// <summary>Часы (тесты подменяют).</summary>
    public Func<DateTime> UtcNow { get; set; } = () => DateTime.UtcNow;

    // ── Снимок листа для эскиза ──

    /// <summary>
    /// Лист чертежа в PNG, размеры с прямоугольниками надписей и векторный снимок листа (по заходу в документ на каждое).
    /// Мост без нового экспорта (старый или подставной) — картинка без источника. null — КОМПАС не выдал лист.
    /// </summary>
    /// <param name="noFrame">
    /// «Без рамки»: картинка вырезается по чертежу (<see cref="DrawingSnapshot.Content"/> + <see cref="SheetCrop.MarginMm"/>),
    /// <see cref="SketchDrawingSource.Crop"/> — что она покрывает; векторный снимок хранится целиком и режется при чтении.
    /// Мост не прочитал чертёж — лист целиком.
    /// </param>
    public static async Task<SketchCapture?> CaptureAsync(IKompasBridge bridge, string cdwPath, int dpi = Dpi, bool noFrame = false)
    {
        if (await bridge.ExportSheetAsync(cdwPath, dpi) is { Png.Length: > 0 } export)
        {
            var snapshot = await bridge.ReadDrawingAsync(cdwPath, true);
            SketchDrawingSource? source = null;
            var png = export.Png;
            if (snapshot is not null)
            {
                source = SketchDrawingSource.From(snapshot, export.Dpi);
                source.DocumentGabarit = export.Gabarit;      // картинка покрывает габарит экспорта
                source.NoFrame = noFrame;
                if (noFrame && snapshot.Content is { } content && SheetCrop.Around(content, export.Gabarit) is { } crop
                    && SheetImageCrop.Crop(png, export.Gabarit, export.Dpi, crop) is { } cut)
                    (png, source.Crop) = cut;
            }
            // Векторный снимок годится, только если снят с того же габарита, что и картинка с надписями
            byte[]? vector = null;
            if (source is not null && await bridge.ExportSheetVectorAsync(cdwPath, VectorDpi) is { Emf.Length: > 0 } v
                && v.Gabarit == export.Gabarit && EmfSheetReader.IsEmf(v.Emf))
            {
                vector = v.Emf;
                source.VectorDpi = v.Dpi;
            }
            return new SketchCapture(png, source, snapshot, export.Dpi, vector);
        }
        var sheet = await bridge.ExportSheetPngAsync(cdwPath, dpi);
        return sheet is { Length: > 0 } ? new SketchCapture(sheet, null, null, dpi) : null;
    }

    /// <summary><see cref="CaptureAsync(IKompasBridge, string, int)"/> по очереди с остальными обращениями к КОМПАС.</summary>
    public async Task<SketchCapture?> CaptureAsync(string cdwPath)
    {
        var noFrame = NoFrame;
        var capture = await Exclusive(() => CaptureAsync(_bridge, cdwPath, Dpi, noFrame));
        if (capture?.Snapshot is { } s) _cache[cdwPath] = s;
        return capture;
    }

    // ── Щелчок по размеру на эскизе ──

    /// <summary>
    /// Щелчок по надписи размера <paramref name="dimensionId"/> на эскизе: размер-ссылка в текст выбранного перехода
    /// (в позицию курсора, иначе в конец) или, если ждём перепривязки, — новая цель ссылки. Один шаг отмены.
    /// </summary>
    public async Task<bool> PickAsync(DocumentViewModel doc, Sketch sketch, long dimensionId)
    {
        if (sketch.Source is not { } source) return false;
        if (IsBusy) { _shell.Log(BusyText, MessageSeverity.Warning); return false; }
        var relink = PendingRelink is { } r && r.Document == doc ? r : null;
        var node = relink is null ? TargetNode(doc) : null;
        if (relink is null && node is null) { _shell.Dialogs.Info(NoTargetText, Caption); return false; }

        // Размер берётся из снимка, сохранённого вместе с эскизом, — КОМПАС для щелчка не нужен (он нужен «Обновить»).
        // В файле старой версии снимка размеров нет — тогда, как раньше, читаем чертёж.
        DrawingDimension? dim;
        DateTime readAt;
        if (source.Details is not null)
        {
            dim = source.Find(dimensionId);
            readAt = source.ReadAtUtc ?? UtcNow();
        }
        else
        {
            var snapshot = await SnapshotForPick(source.CdwPath);
            if (snapshot is null)
            {
                _shell.Dialogs.Error($"Не удалось прочитать размеры чертежа «{Path.GetFileName(source.CdwPath)}»: {_bridge.LastError ?? "КОМПАС не отвечает"}. " +
                                     "Эскиз снят прежней версией программы — переснимите его: «Обновить из КОМПАС».", Caption);
                return false;
            }
            dim = snapshot.Dimensions.FirstOrDefault(d => d.Id == dimensionId);
            readAt = snapshot.ReadAtUtc;
        }
        if (dim is null)
        {
            _shell.Dialogs.Info("Этого размера в чертеже уже нет. Обновите эскиз: «Обновить из КОМПАС».", Caption);
            return false;
        }
        if (!CheckKind(dim)) return false;
        return relink is not null
            ? DoRelink(relink, dim, readAt, source.CdwPath, sketch.Id)
            : Insert(doc, node!, LinkedDimensionFactory.Create(dim, source.CdwPath, sketch.Id, readAt)!);
    }

    private async Task<DrawingSnapshot?> SnapshotForPick(string path)
    {
        if (_cache.TryGetValue(path, out var cached) && UtcNow() - cached.ReadAtUtc < FreshSnapshot) return cached;
        if (_bridge.IsAvailable && await Exclusive(() => _bridge.ReadDrawingAsync(path, false)) is { } fresh)
            return _cache[path] = fresh;
        return cached;
    }

    // ── (Б) выделенный в КОМПАС размер ──

    /// <summary>«Размер из КОМПАС»: первый выделенный размер активного чертежа КОМПАС — в текст выбранного перехода.</summary>
    public async Task<bool> InsertSelectedAsync()
    {
        if (_shell.ActiveDocument is not { } doc) return false;
        if (!_bridge.IsAvailable) { _shell.Dialogs.Info(NullKompasBridge.NotFound + ".", Caption); return false; }
        if (IsBusy) { _shell.Log(BusyText, MessageSeverity.Warning); return false; }
        var relink = PendingRelink is { } r && r.Document == doc ? r : null;
        var node = relink is null ? TargetNode(doc) : null;
        if (relink is null && node is null) { _shell.Dialogs.Info(NoTargetText, Caption); return false; }

        var selected = await Exclusive(() => _bridge.ReadSelectedDimensionAsync());
        if (selected is not { } picked)
        {
            _shell.Dialogs.Info(_bridge.LastError ?? "Выделите размер в чертеже КОМПАС.", Caption);
            return false;
        }
        var (path, dim) = picked;
        if (!CheckKind(dim)) return false;
        var nodeForSketch = node ?? doc.Process.Find(relink!.NodeId);
        var sketchId = FindSketch(doc.Process, path, nodeForSketch)?.Id;
        return relink is not null
            ? DoRelink(relink, dim, UtcNow(), path, sketchId)
            : Insert(doc, node!, LinkedDimensionFactory.Create(dim, path, sketchId, UtcNow())!);
    }

    /// <summary>Эскиз с тем же чертежом: сначала в операции узла, потом в любой.</summary>
    public static Sketch? FindSketch(TechProcess process, string cdwPath, ProcessNode? node)
    {
        bool Same(Sketch s) => s.Source is { } src && string.Equals(src.CdwPath, cdwPath, StringComparison.OrdinalIgnoreCase);
        var own = node is null ? null : process.Operations().FirstOrDefault(o => o == node || Contains(o.Children, node));
        return own?.Sketches.FirstOrDefault(Same) ?? process.Operations().SelectMany(o => o.Sketches).FirstOrDefault(Same);
    }

    private static bool Contains(IEnumerable<ProcessNode> nodes, ProcessNode target) =>
        nodes.Any(n => n == target || Contains(n.GetChildren(), target));

    // ── Вставка и перепривязка ──

    private static ProcessNode? TargetNode(DocumentViewModel doc) =>
        doc.SelectedObject is ProcessNode n && NodeTextSession.HasText(n) ? n : null;

    private bool CheckKind(DrawingDimension dim)
    {
        if (LinkedDimensionFactory.CanLink(dim)) return true;
        _shell.Dialogs.Info(dim.Kind == DrawingDimensionKind.Angular ? AngularText : OtherKindText, Caption);
        return false;
    }

    private bool Insert(DocumentViewModel doc, ProcessNode node, DimensionObj obj)
    {
        if (!_text.InsertObject(doc, node, obj)) return false;
        _shell.Log($"КОМПАС: размер {DimensionSync.Display(obj)} вставлен — {Where(node)}.");
        return true;
    }

    private static string Where(ProcessNode node) => node switch
    {
        Step s => $"переход {s.Number}".Trim(),
        Comment => "комментарий",
        TechInstruction => "технологическая инструкция",
        _ => "текст",
    };

    private static RichText? TextOf(ProcessNode? node) => node switch
    {
        Step s => s.Text,
        Comment c => c.Text,
        TechInstruction t => t.Text,
        _ => null,
    };

    /// <summary>Перепривязать: включить «Размеры чертежа» и ждать щелчка по размеру на эскизе (или «Размер из КОМПАС»).</summary>
    public void BeginRelink(DocumentViewModel doc, ProcessNode node, Guid dimensionId)
    {
        if (doc.IsReadOnly) { doc.Execute(new DimensionSyncNoOp()); return; }
        var wasPick = PendingRelink?.WasPickMode ?? PickMode;
        PendingRelink = new RelinkRequest(doc, node.Id, dimensionId, wasPick);
        OnPropertyChanged(nameof(PendingRelink));
        PickMode = true;
        _shell.ShowRightPanel(SketchPanelProvider.PanelId);
        var hasSketch = doc.Process.Operations().SelectMany(o => o.Sketches).Any(s => s.Source is not null);
        var dim = TextOf(node)?.Objects.OfType<DimensionObj>().FirstOrDefault(d => d.Id == dimensionId);
        var what = dim is null ? "размер" : DimensionSync.Display(dim);
        _shell.Log(hasSketch
            ? $"КОМПАС: щёлкните размер на эскизе — к нему перепривяжется {what}. Отмена — выключить «Размеры чертежа»."
            : $"КОМПАС: выделите размер в КОМПАС и нажмите «Размер из КОМПАС» — к нему перепривяжется {what}.");
    }

    private bool DoRelink(RelinkRequest request, DrawingDimension target, DateTime checkedAtUtc, string cdwPath, Guid? sketchId)
    {
        _text.FlushActive();
        var doc = request.Document;
        var dim = TextOf(doc.Process.Find(request.NodeId))?.Objects.OfType<DimensionObj>()
            .FirstOrDefault(d => d.Id == request.DimensionId && d.Link is not null);
        EndRelink(request);
        if (dim is null)
        {
            _shell.Dialogs.Info("Размер для перепривязки не найден в тексте — его могли удалить.", Caption);
            return false;
        }
        var old = DimensionSync.Display(dim);
        if (DimensionSync.Relink(dim, target, checkedAtUtc, cdwPath, sketchId) is not { } cmd || !doc.Execute(cmd)) return false;
        _notes.Remove(dim.Id);
        var now = DimensionSync.Display(dim);
        _shell.Log(old == now ? $"КОМПАС: размер {now} перепривязан." : $"КОМПАС: размер перепривязан: {old} → {now}.");
        return true;
    }

    private void EndRelink(RelinkRequest request)
    {
        PendingRelink = null;
        OnPropertyChanged(nameof(PendingRelink));
        PickMode = request.WasPickMode;
    }

    // ── «Принять изменения» ──

    public bool Acknowledge(DocumentViewModel doc)
    {
        _text.FlushActive();
        var count = DimensionSync.FindLinks(doc.Process).Count(l => l.Dimension.Link!.Status == DrawingLinkStatus.Changed);
        if (DimensionSync.Acknowledge(doc.Process) is not { } cmd || !doc.Execute(cmd)) return false;
        _notes.Clear();
        _shell.Log($"КОМПАС: пометки изменённых размеров сняты ({count}).");
        return true;
    }

    public string? ChangeNote(Guid dimensionId) => _notes.GetValueOrDefault(dimensionId);

    // ── «Обновить из КОМПАС» ──

    /// <summary>
    /// Сверить размеры-ссылки ТП с чертежами: чертежи читаются заранее (по одному на путь), план —
    /// <see cref="DimensionSync.Plan"/>; если что-то изменилось — пересъёмка эскизов с этими чертежами, и всё вместе одной
    /// правкой (один шаг отмены). Отчёт — в «Сообщения». <paramref name="quiet"/> (таймер): без изменений — ни слова,
    /// недоступный КОМПАС — одно предупреждение на серию неудач. null — сверка не запускалась.
    /// </summary>
    public async Task<SyncOutcome?> SyncAsync(DocumentViewModel doc, bool quiet = false)
    {
        var links = DimensionSync.FindLinks(doc.Process);
        if (links.Count == 0)
        {
            if (!quiet) _shell.Dialogs.Info("В ТП нет размеров из КОМПАС. Вставьте их щелчком по эскизу («Размеры чертежа») или кнопкой «Размер из КОМПАС».", Caption);
            return null;
        }
        if (!_bridge.IsAvailable)
        {
            if (!quiet)
            {
                _shell.Log("КОМПАС: КОМПАС-3D не найден — размеры не обновлены.", MessageSeverity.Warning);
                _shell.Dialogs.Info(NullKompasBridge.NotFound + " — размеры не обновлены.", Caption);
            }
            return null;
        }
        if (IsBusy) { if (!quiet) _shell.Log(BusyText, MessageSeverity.Warning); return null; }
        if (doc.IsReadOnly)
        {
            if (!quiet) doc.Execute(new DimensionSyncNoOp());
            return null;
        }

        _busy++;
        OnPropertyChanged(nameof(IsBusy));
        try
        {
            if (!quiet) _shell.Log("КОМПАС: сверка размеров с чертежами…");
            var snaps = new Dictionary<string, DrawingSnapshot?>(StringComparer.OrdinalIgnoreCase);
            var errors = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var path in links.Select(l => l.Dimension.Link!.CdwPath).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                var s = await _bridge.ReadDrawingAsync(path, false);
                snaps[path] = s;
                if (s is not null) _cache[path] = s;
                else errors[path] = _bridge.LastError ?? "КОМПАС не отвечает";
            }

            if (errors.Count > 0 && (!quiet || !_quietFailureShown))
                foreach (var (path, error) in errors)
                    _shell.Log($"КОМПАС: чертёж «{Path.GetFileName(path)}» не прочитан ({error}) — его размеры не проверены.", MessageSeverity.Warning);
            if (quiet) _quietFailureShown = errors.Count > 0;

            _text.FlushActive();
            var plan = DimensionSync.Plan(doc.Process, p => snaps.GetValueOrDefault(p));
            if (!plan.HasChanges) return Report(plan, applied: false, 0, quiet);

            // Изменилось — переснять эскизы с этими чертежами (картинка и надписи — свежие).
            var changedPaths = plan.Changes.Where(c => c.Status is SyncStatus.Changed or SyncStatus.Relinked or SyncStatus.Lost)
                .Select(c => c.Place.Dimension.Link!.CdwPath).ToHashSet(StringComparer.OrdinalIgnoreCase);
            // Эскиз переснимается с тем режимом, с каким снят («Без рамки» или лист целиком)
            var sketchPaths = doc.Process.Operations().SelectMany(o => o.Sketches)
                .Where(s => s.Source is { } src && changedPaths.Contains(src.CdwPath))
                .Select(s => (Path: s.Source!.CdwPath.ToUpperInvariant(), s.Source.CdwPath, s.Source.NoFrame))
                .DistinctBy(s => (s.Path, s.NoFrame)).ToList();
            var captures = new Dictionary<(string, bool), SketchCapture>();
            foreach (var (key, path, noFrame) in sketchPaths)
            {
                if (await CaptureAsync(_bridge, path, Dpi, noFrame) is { Source: not null } cap)
                {
                    captures[(key, noFrame)] = cap;
                    if (cap.Snapshot is { } s) snaps[path] = _cache[path] = s;
                }
                else _shell.Log($"КОМПАС: эскиз чертежа «{Path.GetFileName(path)}» не переснят ({_bridge.LastError ?? "нет листа"}).", MessageSeverity.Warning);
            }

            // Пока снимали листы, текст могли править — план заново, по тем же снимкам.
            _text.FlushActive();
            plan = DimensionSync.Plan(doc.Process, p => snaps.GetValueOrDefault(p));
            if (!plan.HasChanges) return Report(plan, applied: false, 0, quiet);

            var commands = new List<IEditCommand> { plan.Command! };
            var storage = new AssetsSketchStorage(doc.Assets);
            var sketches = 0;
            foreach (var sketch in doc.Process.Operations().SelectMany(o => o.Sketches).ToList())
            {
                if (sketch.Source is not { } src || !captures.TryGetValue((src.CdwPath.ToUpperInvariant(), src.NoFrame), out var cap)) continue;
                var fresh = SketchDrawingSource.From(cap.Snapshot!, cap.Dpi);
                fresh.DocumentGabarit = cap.Source!.DocumentGabarit;
                fresh.NoFrame = cap.Source.NoFrame;
                fresh.Crop = cap.Source.Crop;
                fresh.CdwPath = src.CdwPath;
                fresh.VectorDpi = cap.Vector is null ? 0 : cap.Source.VectorDpi;
                commands.Add(SketchOps.ReplaceData(sketch, cap.Png, storage, cap.Vector));
                commands.Add(ProcessOps.SetProperty(sketch, nameof(Sketch.Source), fresh));
                sketches++;
            }
            var wasLost = DimensionSync.FindLinks(doc.Process).Where(l => l.Dimension.Link!.Status == DrawingLinkStatus.Lost)
                .Select(l => l.Dimension.Id).ToHashSet();
            // «было → стало» — до правки: редактор перерисуется во время неё и возьмёт подсказку отсюда.
            var notes = plan.Changes.Where(c => c.Status == SyncStatus.Changed)
                .Select(c => (c.Place.Dimension.Id, Text: $"было {c.OldText} → стало {c.NewText}")).ToList();
            var previous = notes.Select(n => (n.Id, Old: _notes.GetValueOrDefault(n.Id))).ToList();
            foreach (var (id, text) in notes) _notes[id] = text;
            var applied = doc.Execute(commands.Count == 1 ? plan.Command! : ProcessOps.Composite("Обновить размеры из КОМПАС", [.. commands]));
            if (!applied)
                foreach (var (id, old) in previous)
                    if (old is null) _notes.Remove(id); else _notes[id] = old;
            return Report(plan, applied, applied ? sketches : 0, quiet, wasLost);
        }
        finally
        {
            _busy--;
            OnPropertyChanged(nameof(IsBusy));
        }
    }

    private SyncOutcome Report(SyncPlan plan, bool applied, int sketches, bool quiet, HashSet<Guid>? wasLost = null)
    {
        var changes = plan.Changes;
        var updated = changes.Count(c => c.Status == SyncStatus.Changed);
        var relinked = changes.Count(c => c.Status == SyncStatus.Relinked);
        var lostAll = changes.Count(c => c.Status == SyncStatus.Lost);
        var lostNew = wasLost is null ? 0 : changes.Count(c => c.Status == SyncStatus.Lost && !wasLost.Contains(c.Place.Dimension.Id));
        var unavailable = changes.Count(c => c.Status == SyncStatus.FileUnavailable);
        var outcome = new SyncOutcome(plan, applied, updated, relinked, lostAll, unavailable, sketches);

        if (!applied)
        {
            if (quiet) return outcome;
            var ok = changes.Count - unavailable;
            if (ok > 0)
                _shell.Log(lostAll > 0
                    ? $"КОМПАС: размеры совпадают с чертежами ({ok - lostAll}); потеряно {lostAll} — перепривяжите их."
                    : $"КОМПАС: размеры совпадают с чертежами ({ok}).", lostAll > 0 ? MessageSeverity.Warning : MessageSeverity.Info);
            return outcome;
        }

        foreach (var c in changes)
        {
            switch (c.Status)
            {
                case SyncStatus.Changed:
                    _shell.Log($"КОМПАС: {c.Place.Where}: {c.OldText} → {c.NewText}.");
                    break;
                case SyncStatus.Relinked:
                    _shell.Log(c.OldText == c.NewText
                        ? $"КОМПАС: {c.Place.Where}: {c.NewText} — ссылка восстановлена."
                        : $"КОМПАС: {c.Place.Where}: {c.OldText} → {c.NewText} — ссылка восстановлена.");
                    break;
                case SyncStatus.Lost when !wasLost!.Contains(c.Place.Dimension.Id):
                    _shell.Log($"КОМПАС: {c.Place.Where}: {c.OldText} — размера нет в чертеже, ссылка потеряна.", MessageSeverity.Warning);
                    break;
            }
        }
        var summary = $"КОМПАС: размеры обновлены — изменено {updated}, перепривязано {relinked}, потеряно {lostNew}"
            + (sketches > 0 ? $", эскизов переснято {sketches}." : ".");
        _shell.Log(summary, lostNew > 0 ? MessageSeverity.Warning : MessageSeverity.Info);
        return outcome;
    }

    private async Task<T> Exclusive<T>(Func<Task<T>> work)
    {
        _busy++;
        OnPropertyChanged(nameof(IsBusy));
        try { return await work(); }
        finally
        {
            _busy--;
            OnPropertyChanged(nameof(IsBusy));
        }
    }

    /// <summary>Пустая правка — чтобы документ «только для чтения» показал своё сообщение.</summary>
    private sealed class DimensionSyncNoOp : IEditCommand
    {
        public string Title => "";
        public void Do(TechProcess p) { }
        public void Undo(TechProcess p) { }
    }
}
