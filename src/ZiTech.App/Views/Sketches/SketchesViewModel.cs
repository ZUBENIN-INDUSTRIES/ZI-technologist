using System.Collections.ObjectModel;
using System.IO;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using ZiTech.App.Shell;
using ZiTech.App.ViewModels;
using ZiTech.App.Views.Editors;
using ZiTech.App.Views.Kompas;
using ZiTech.Core.Editing;
using ZiTech.Core.Model;
using ZiTech.Kompas;

namespace ZiTech.App.Views.Sketches;

/// <summary>Строка списка листов.</summary>
public sealed class SketchItem(Sketch sketch, int number)
{
    public Sketch Sketch { get; } = sketch;
    public string Title => Sketch.Title;
    public int Number { get; } = number;
}

/// <summary>Эскиз другой операции — пункт меню «Из другой операции».</summary>
public sealed record OtherSketch(Operation Operation, Sketch Sketch)
{
    public string Header => OperationLabel(Operation) + " — " + Sketch.Title;
    internal static string OperationLabel(Operation op) => (op.Number + " " + op.Name).Trim() is { Length: > 0 } s ? s : "Операция";
}

/// <summary>
/// Вкладка «Эскизы» операции: листы «Эскиз 1…N», добавление (файл, буфер обмена, другая операция, КОМПАС),
/// просмотр с масштабом, правка во внешней программе, сохранение на диск, удаление и порядок.
/// Все изменения модели — командами <see cref="SketchOps"/> через историю документа.
/// </summary>
public sealed partial class SketchesViewModel : EditorViewModelBase
{
    private readonly IDialogService _dialogs;
    private readonly ISketchPlatform _platform;
    private readonly IKompasBridge _kompas;
    private readonly Action<string, MessageSeverity> _log;
    private readonly ISketchStorage _storage;
    private readonly Dictionary<Guid, SketchEditSession> _sessions = [];
    private readonly Action<Action> _post;

    /// <param name="links">Размеры чертежа как ссылки (режим «Размеры чертежа»); null — режима нет.</param>
    public SketchesViewModel(DocumentViewModel doc, Operation operation, IDialogService dialogs, ISketchPlatform platform,
        IKompasBridge kompas, Action<string, MessageSeverity>? log = null, Action<Action>? post = null, DrawingLinks? links = null)
        : base(doc)
    {
        Links = links;
        if (links is not null) links.PropertyChanged += OnLinksChanged;
        Operation = operation;
        _dialogs = dialogs;
        _platform = platform;
        _kompas = kompas;
        _log = log ?? ((_, _) => { });
        _storage = new AssetsSketchStorage(doc.Assets);
        var dispatcher = Dispatcher.CurrentDispatcher;
        _post = post ?? (a => dispatcher.BeginInvoke(a));
        _kompas.StateChanged += OnKompasState;

        AddFileCommand = new ShellCommand(AddFromFileDialog, () => IsEditable);
        AddClipboardCommand = new ShellCommand(() => AddFromClipboard(), () => IsEditable);
        AddKompasCommand = new ShellCommand(() => Forget(AddFromKompasDialogAsync()), () => IsEditable && KompasAvailable);
        RecaptureCommand = new ShellCommand(() => Forget(RecaptureSelectedAsync()),
            () => IsEditable && KompasAvailable && Links is not null && Selected?.Sketch.Source is not null);
        EditCommand = new ShellCommand(() => EditExternally(), () => IsEditable && Selected != null);
        SaveAsCommand = new ShellCommand(SaveSelectedAs, () => Selected != null);
        RemoveCommand = new ShellCommand(RemoveSelected, () => IsEditable && Selected != null);
        MoveUpCommand = new ShellCommand(() => MoveSelected(-1), () => IsEditable && CanMove(-1));
        MoveDownCommand = new ShellCommand(() => MoveSelected(1), () => IsEditable && CanMove(1));
        ZoomInCommand = new ShellCommand(() => ZoomBy(1.25));
        ZoomOutCommand = new ShellCommand(() => ZoomBy(0.8));
        ZoomActualCommand = new ShellCommand(() => { FitToWindow = false; Zoom = 1; });
        FitCommand = new ShellCommand(() => FitToWindow = true);
        Reload();
    }

    public Operation Operation { get; }

    /// <summary>Размеры чертежа как ссылки; null — режима «Размеры чертежа» нет.</summary>
    public DrawingLinks? Links { get; }

    /// <summary>У выбранного эскиза есть чертёж КОМПАС с надписями размеров — режим «Размеры чертежа» доступен.</summary>
    public bool HasDrawingSource => Links is not null && Selected?.Sketch.Source is { Dimensions.Count: > 0 };

    /// <summary>Режим «Размеры чертежа» (общий для вкладки «Эскизы» и правой панели).</summary>
    public bool PickDimensions
    {
        get => Links?.PickMode == true;
        set { if (Links is not null) Links.PickMode = value; }
    }

    /// <summary>Подсказка под эскизом в режиме «Размеры чертежа».</summary>
    public string PickHint => !PickDimensions || !HasDrawingSource ? ""
        : Links!.PendingRelink is not null ? "Щёлкните размер — к нему перепривяжется ссылка."
        : "Щёлкните размер — он встанет в текст перехода ссылкой на чертёж.";

    /// <summary>Щелчок по надписи размера <paramref name="dimensionId"/> на эскизе <paramref name="sketch"/>.</summary>
    public Task<bool> PickAsync(Sketch sketch, long dimensionId) =>
        Links is null ? Task.FromResult(false) : Links.PickAsync(Doc, sketch, dimensionId);

    private void OnLinksChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(DrawingLinks.PickMode) or nameof(DrawingLinks.PendingRelink))
        {
            OnPropertyChanged(nameof(PickDimensions));
            OnPropertyChanged(nameof(PickHint));
        }
    }
    public ObservableCollection<SketchItem> Items { get; } = [];

    /// <summary>Пауза между последним сохранением во внешней программе и обновлением эскиза.</summary>
    public TimeSpan EditDebounce { get; set; } = TimeSpan.FromMilliseconds(400);

    [ObservableProperty] private SketchItem? _selected;
    [ObservableProperty] private BitmapSource? _preview;
    /// <summary>Векторный снимок листа выбранного эскиза; null — эскиз показывается картинкой <see cref="Preview"/>.</summary>
    [ObservableProperty] private ZiTech.Core.Drawings.SheetVector? _vector;
    private byte[]? _previewBytes, _vectorBytes;
    [ObservableProperty] private double _zoom = 1;
    [ObservableProperty] private bool _fitToWindow = true;

    public ICommand AddFileCommand { get; }
    public ICommand AddClipboardCommand { get; }
    public ICommand AddKompasCommand { get; }
    /// <summary>«Переснять»: выбранный эскиз заново с его чертежа КОМПАС (в том же режиме «Без рамки»).</summary>
    public ICommand RecaptureCommand { get; }
    public ICommand EditCommand { get; }
    public ICommand SaveAsCommand { get; }
    public ICommand RemoveCommand { get; }
    public ICommand MoveUpCommand { get; }
    public ICommand MoveDownCommand { get; }
    public ICommand ZoomInCommand { get; }
    public ICommand ZoomOutCommand { get; }
    public ICommand ZoomActualCommand { get; }
    public ICommand FitCommand { get; }

    /// <summary>КОМПАС-3D установлен — кнопка «Из КОМПАС» доступна.</summary>
    public bool KompasAvailable => _kompas.IsAvailable;

    public string KompasToolTip => KompasAvailable
        ? "Взять первый лист чертежа .cdw картинкой"
        : "КОМПАС-3D не найден";

    public string ZoomText => FitToWindow ? "По размеру" : $"{Zoom * 100:0}%";
    public double ImageWidth => Preview is null ? 0 : Preview.PixelWidth * Zoom;
    public double ImageHeight => Preview is null ? 0 : Preview.PixelHeight * Zoom;
    public bool HasSelection => Selected != null;
    public string Hint => Items.Count == 0 ? "Эскизов нет. Добавьте картинку из файла, буфера обмена, другой операции или КОМПАС." : "";

    /// <summary>Название выбранного листа; правка — отменяемая команда.</summary>
    public string SelectedTitle
    {
        get => Selected?.Title ?? "";
        set
        {
            if (Selected is null) return;
            var title = (value ?? "").Trim();
            if (title.Length == 0 || title == Selected.Title) { OnPropertyChanged(); return; }
            Set(Selected.Sketch, nameof(Sketch.Title), title);
        }
    }

    // ── Добавление ──

    private void AddFromFileDialog()
    {
        var path = _dialogs.OpenFile(SketchImages.FileFilter);
        if (path != null) AddFromFile(path);
    }

    /// <summary>Добавить PNG/JPG/BMP из файла. Возвращает false и сообщает пользователю, если файл не картинка.</summary>
    public bool AddFromFile(string path)
    {
        var ext = SketchImages.ExtensionOf(path);
        if (ext is null)
        {
            _dialogs.Error("Поддерживаются картинки PNG, JPG и BMP.");
            return false;
        }
        byte[] data;
        try { data = File.ReadAllBytes(path); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _dialogs.Error($"Не удалось прочитать файл «{Path.GetFileName(path)}»: {ex.Message}");
            return false;
        }
        return AddBytes(data, ext, Path.GetFileName(path));
    }

    public bool AddFromClipboard()
    {
        var png = _platform.ClipboardImagePng();
        if (png is null)
        {
            _dialogs.Info("В буфере обмена нет картинки.");
            return false;
        }
        return AddBytes(png, "png", "буфера обмена");
    }

    /// <summary>Копия эскиза другой операции ТП (байты копируются в новый файл).</summary>
    public bool AddFromOperation(OtherSketch other)
    {
        var data = _storage.TryGet(other.Sketch.FileName);
        if (data is null)
        {
            _dialogs.Error($"В документе нет файла эскиза «{other.Sketch.Title}».");
            return false;
        }
        return AddBytes(data, SketchImages.ExtensionOf(data), other.Sketch.Title);
    }

    /// <summary>Эскизы остальных операций ТП — для меню «Из другой операции».</summary>
    public IReadOnlyList<OtherSketch> OtherSketches() =>
        Doc.Process.Operations().Where(o => o != Operation).SelectMany(o => o.Sketches.Select(s => new OtherSketch(o, s))).ToList();

    /// <summary>Запустить без ожидания; ошибка (COM, диск) — в «Сообщения», а не потеряна и не крах окна.</summary>
    private async void Forget(Task task)
    {
        try { await task; }
        catch (Exception ex) { _log($"КОМПАС: {ex.Message}", MessageSeverity.Error); }
    }

    private async Task AddFromKompasDialogAsync()
    {
        var path = _dialogs.OpenFile("Чертёж КОМПАС-3D (*.cdw)|*.cdw");
        if (path != null) await AddFromKompasAsync(path);
    }

    /// <summary>
    /// Лист чертежа .cdw → картинка PNG и (если мост прочитал размеры) <see cref="Sketch.Source"/> — по нему щелчок по
    /// картинке находит размер чертежа.
    /// </summary>
    public async Task<bool> AddFromKompasAsync(string cdwPath)
    {
        if (!KompasAvailable) return false;
        if (Links?.IsBusy == true) { _log(DrawingLinks.BusyText, MessageSeverity.Warning); return false; }
        _log($"КОМПАС-3D: получаю лист чертежа «{Path.GetFileName(cdwPath)}»…", MessageSeverity.Info);
        var capture = Links is not null ? await Links.CaptureAsync(cdwPath) : await SketchCaptures.CaptureAsync(_kompas, cdwPath);
        if (capture is null)
        {
            _dialogs.Error(_kompas.LastError ?? "КОМПАС-3D не смог выдать лист чертежа.");
            return false;
        }
        if (capture.Source is null && capture.Snapshot is null && _kompas.LastError is { } err && capture.Png.Length > 0)
            _log($"КОМПАС: размеры чертежа не прочитаны ({err}) — эскиз без ссылок.", MessageSeverity.Warning);
        return AddBytes(capture.Png, "png", Path.GetFileName(cdwPath), capture.Source, capture.Source is null ? null : capture.Vector);
    }

    /// <summary>Переснять выбранный эскиз с его чертежа (<see cref="DrawingLinks.RecaptureAsync"/>).</summary>
    public async Task<bool> RecaptureSelectedAsync()
    {
        if (Links is null || Selected?.Sketch is not { Source: not null } sketch) return false;
        var ok = await Links.RecaptureAsync(Doc, sketch);
        if (ok) Select(sketch);
        return ok;
    }

    private bool AddBytes(byte[] data, string ext, string source, ZiTech.Core.Drawings.SketchDrawingSource? drawing = null, byte[]? vector = null)
    {
        if (!IsEditable) return false;
        if (!SketchImages.IsImage(data))
        {
            _dialogs.Error($"«{source}» не удалось прочитать как картинку.");
            return false;
        }
        var cmd = SketchOps.Add(Operation.Id, data, ext, _storage, vector: vector);
        cmd.Sketch.Source = drawing;      // новый эскиз целиком уходит при отмене — источник вместе с ним
        if (!Doc.Execute(cmd)) return false;
        _log($"Эскиз добавлен: {source}.", MessageSeverity.Info);
        Select(cmd.Sketch);
        return true;
    }

    // ── Правка ──

    public void RemoveSelected()
    {
        if (Selected is not { } item) return;
        var index = Items.IndexOf(item);
        if (!_dialogs.Confirm($"Удалить «{item.Title}»?")) return;
        StopSession(item.Sketch);
        Doc.Execute(SketchOps.Remove(Operation.Id, item.Sketch, _storage));
        if (Items.Count > 0) Selected = Items[Math.Min(index, Items.Count - 1)];
    }

    public void MoveSelected(int delta)
    {
        if (Selected is not { } item || !CanMove(delta)) return;
        var sketch = item.Sketch;
        Doc.Execute(SketchOps.Move(Operation.Id, sketch, delta));
        Select(sketch);
    }

    private bool CanMove(int delta) => Selected != null && SketchOps.CanMove(Operation, Selected.Sketch, delta);

    public void SaveSelectedAs()
    {
        if (Selected is not { } item) return;
        var data = _storage.TryGet(item.Sketch.FileName);
        if (data is null) { _dialogs.Error("В документе нет файла этого эскиза."); return; }
        var ext = SketchImages.ExtensionOf(data);
        var path = _dialogs.SaveFile($"Картинка (*.{ext})|*.{ext}", item.Title + "." + ext);
        if (path is null) return;
        try
        {
            File.WriteAllBytes(path, data);
            _log($"Эскиз сохранён: {path}", MessageSeverity.Info);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _dialogs.Error($"Не удалось сохранить файл: {ex.Message}");
        }
    }

    // ── Внешний редактор ──

    /// <summary>Открыть эскиз программой по ассоциации; после сохранения в ней эскиз обновляется. Возвращает путь временного файла.</summary>
    public string? EditExternally()
    {
        if (Selected is not { } item || !IsEditable) return null;
        var sketch = item.Sketch;
        var data = _storage.TryGet(sketch.FileName);
        if (data is null) { _dialogs.Error("В документе нет файла этого эскиза."); return null; }
        if (ExternalFiles.IsBlocked(sketch.FileName)) { _dialogs.Error(ExternalFiles.BlockedMessage(sketch.Title, sketch.FileName)); return null; }

        if (!_sessions.TryGetValue(sketch.Id, out var session))
        {
            // Расширение — из имени ресурса (как его откроет Windows); без расширения — по содержимому.
            var ext = ExternalFiles.ExtensionOf(sketch.FileName).TrimStart('.');
            session = new SketchEditSession(sketch, data, ext.Length > 0 ? ext : SketchImages.ExtensionOf(data), EditDebounce, bytes => _post(() => ApplyExternal(sketch, bytes)));
            _sessions[sketch.Id] = session;
        }
        if (!_platform.Launch(session.FilePath))
            _dialogs.Error("Не найдена программа для правки картинки. Откройте файл вручную: " + session.FilePath);
        else
            _log($"Эскиз «{sketch.Title}» открыт во внешней программе — после сохранения он обновится.", MessageSeverity.Info);
        return session.FilePath;
    }

    private void ApplyExternal(Sketch sketch, byte[] bytes)
    {
        if (!_sessions.ContainsKey(sketch.Id) || !Operation.Sketches.Contains(sketch)) return;
        if (!SketchImages.IsImage(bytes)) { _log("Внешняя программа сохранила не картинку — эскиз не изменён.", MessageSeverity.Warning); return; }
        if (Doc.Execute(SketchOps.ReplaceData(sketch, bytes, _storage)))
            _log($"Эскиз «{sketch.Title}» обновлён.", MessageSeverity.Info);
    }

    private void StopSession(Sketch sketch)
    {
        if (_sessions.Remove(sketch.Id, out var s)) s.Dispose();
    }

    // ── Просмотр ──

    private void ZoomBy(double k)
    {
        FitToWindow = false;
        Zoom = Math.Clamp(Math.Round(Zoom * k, 4), 0.05, 8);
    }

    partial void OnZoomChanged(double value)
    {
        OnPropertyChanged(nameof(ZoomText));
        OnPropertyChanged(nameof(ImageWidth));
        OnPropertyChanged(nameof(ImageHeight));
    }

    partial void OnFitToWindowChanged(bool value) => OnPropertyChanged(nameof(ZoomText));

    partial void OnSelectedChanged(SketchItem? value)
    {
        LoadPreview();
        OnPropertyChanged(nameof(SelectedTitle));
        OnPropertyChanged(nameof(HasSelection));
        OnPropertyChanged(nameof(HasDrawingSource));
        OnPropertyChanged(nameof(PickHint));
        ShellCommand.Refresh();
    }

    private void LoadPreview()
    {
        // Те же байты — та же картинка: правка текста ТП не должна заново разбирать лист (и сбрасывать вид просмотра).
        var data = Selected is { } item ? _storage.TryGet(item.Sketch.FileName) : null;
        if (!ReferenceEquals(data, _previewBytes) || data is null)
        {
            BitmapSource? image = null;
            if (data is not null)
            {
                try { image = SketchImages.Decode(data); }
                catch (Exception ex) when (ex is NotSupportedException or FileFormatException or InvalidOperationException) { }
            }
            _previewBytes = data;
            Preview = image;
        }
        LoadVector();
        OnPropertyChanged(nameof(ImageWidth));
        OnPropertyChanged(nameof(ImageHeight));
    }

    /// <summary>Векторный снимок листа: есть ассет и известно его разрешение — разобрать; не разобрался — эскиз картинкой.</summary>
    private void LoadVector()
    {
        var sketch = Selected?.Sketch;
        var bytes = sketch is { VectorFileName.Length: > 0, Source.VectorDpi: > 0 } ? _storage.TryGet(sketch.VectorFileName) : null;
        if (ReferenceEquals(bytes, _vectorBytes) && bytes is not null) return;
        _vectorBytes = bytes;
        ZiTech.Core.Drawings.SheetVector? vector = null;
        if (bytes is not null)
        {
            try { vector = sketch!.Source!.ReadVector(bytes); }
            catch (Exception ex) when (ex is InvalidDataException or ArgumentException) { }
        }
        Vector = vector;
    }

    private void Select(Sketch sketch) => Selected = Items.FirstOrDefault(i => i.Sketch == sketch) ?? Items.LastOrDefault();

    // ── Синхронизация с моделью ──

    protected override void OnModelChanged()
    {
        Reload();
        base.OnModelChanged();
    }

    private void Reload()
    {
        var keep = Selected?.Sketch;
        Items.Clear();
        for (var i = 0; i < Operation.Sketches.Count; i++) Items.Add(new SketchItem(Operation.Sketches[i], i + 1));
        Selected = Items.FirstOrDefault(i => i.Sketch == keep) ?? Items.FirstOrDefault();
        // Картинку могла подменить отмена или правка снаружи.
        LoadPreview();
        foreach (var gone in _sessions.Keys.Where(id => Operation.Sketches.All(s => s.Id != id)).ToList())
            if (_sessions.Remove(gone, out var s)) s.Dispose();
        OnPropertyChanged(nameof(Hint));
        OnPropertyChanged(nameof(SelectedTitle));
        OnPropertyChanged(nameof(HasDrawingSource));
        OnPropertyChanged(nameof(PickHint));
        ShellCommand.Refresh();
    }

    private void OnKompasState(object? sender, EventArgs e) => _post(() =>
    {
        OnPropertyChanged(nameof(KompasAvailable));
        OnPropertyChanged(nameof(KompasToolTip));
        ShellCommand.Refresh();
    });

    public override void Dispose()
    {
        _kompas.StateChanged -= OnKompasState;
        if (Links is not null) Links.PropertyChanged -= OnLinksChanged;
        foreach (var s in _sessions.Values) s.Dispose();
        _sessions.Clear();
        base.Dispose();
    }
}
