using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using ZiTech.App.ViewModels;
using ZiTech.Core.Model;
using ZiTech.Documents;
using ZiTech.Storage;

namespace ZiTech.App.Views.Documents;

/// <summary>Как подбирается масштаб листа.</summary>
public enum ZoomFit { Manual, Width, Page }

/// <summary>
/// Живой предпросмотр карт (история 24.3): после каждой правки (<see cref="DocumentViewModel.Changed"/>) через
/// <see cref="Debounce"/> пересобирает комплект тем же <see cref="DocumentSetBuilder"/>, что и «Сформировать».
/// Снимок модели берётся в потоке UI, построение идёт в пуле потоков; устаревшая сборка отбрасывается.
/// Выбранная в навигаторе операция/переход подсвечиваются по <see cref="RowInfo.SourceId"/>.
/// </summary>
public sealed class PreviewViewModel : ObservableObject, IDisposable
{
    /// <summary>Пауза после последней правки до начала построения (вместе с построением — не более секунды).</summary>
    public static readonly TimeSpan DefaultDebounce = TimeSpan.FromMilliseconds(250);

    private readonly DocumentViewModel _doc;

    /// <summary>Документ, листы которого показывает предпросмотр.</summary>
    public DocumentViewModel Document => _doc;

    private readonly AppSettings _settings;
    private readonly SynchronizationContext? _ui;
    private CancellationTokenSource? _cts;
    private IReadOnlyList<Page> _pages = [];
    private int _pageIndex;
    private double _zoom = 1;
    private ZoomFit _fit = ZoomFit.Width;
    private bool _highlight = true;
    private string _status = "";
    private HashSet<Guid> _highlightIds = [];
    private bool _disposed;

    public PreviewViewModel(DocumentViewModel doc, AppSettings settings, TimeSpan? debounce = null, SynchronizationContext? ui = null)
    {
        _doc = doc;
        _settings = settings;
        Debounce = debounce ?? DefaultDebounce;
        _ui = ui ?? SynchronizationContext.Current;
        _doc.Changed += OnDocChanged;
        _doc.PropertyChanged += OnDocPropertyChanged;
        UpdateHighlightIds();
        Refresh();
    }

    public TimeSpan Debounce { get; }

    /// <summary>Последняя запущенная сборка (для тестов и ожидания).</summary>
    public Task LastBuild { get; private set; } = Task.CompletedTask;

    /// <summary>Листы изменились (вызывается в потоке UI).</summary>
    public event EventHandler? PagesChanged;

    /// <summary>Изменилась подсветка или текущий лист (нужна перерисовка).</summary>
    public event EventHandler? ViewChanged;

    public IReadOnlyList<Page> Pages => _pages;

    public int PageIndex
    {
        get => _pageIndex;
        set
        {
            var v = _pages.Count == 0 ? 0 : Math.Clamp(value, 0, _pages.Count - 1);
            if (v == _pageIndex) return;
            _pageIndex = v;
            OnPropertyChanged(string.Empty);
            ViewChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public Page? CurrentPage => _pageIndex < _pages.Count ? _pages[_pageIndex] : null;
    public string PageText => _pages.Count == 0 ? "—" : $"{_pageIndex + 1} / {_pages.Count}";
    public bool CanPrev => _pageIndex > 0;
    public bool CanNext => _pageIndex < _pages.Count - 1;

    /// <summary>Масштаб: 1 — 100% (96 dpi).</summary>
    public double Zoom
    {
        get => _zoom;
        set
        {
            var v = Math.Clamp(value, 0.1, 5);
            if (Math.Abs(v - _zoom) < 1e-6) return;
            _zoom = v;
            OnPropertyChanged(nameof(Zoom));
            OnPropertyChanged(nameof(ZoomText));
            ViewChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public ZoomFit Fit
    {
        get => _fit;
        set { _fit = value; OnPropertyChanged(); }
    }

    public string ZoomText => $"{_zoom * 100:0}%";

    /// <summary>Подсвечивать строки выбранной операции/перехода.</summary>
    public bool Highlight
    {
        get => _highlight;
        set
        {
            if (_highlight == value) return;
            _highlight = value;
            OnPropertyChanged();
            ViewChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Id узлов (выбранный и его потомки), строки которых подсвечены.</summary>
    public IReadOnlySet<Guid> HighlightIds => _highlight ? _highlightIds : new HashSet<Guid>();

    public string Status
    {
        get => _status;
        private set { _status = value; OnPropertyChanged(); }
    }

    // ── Обновление ──

    private void OnDocChanged(object? sender, EventArgs e)
    {
        UpdateHighlightIds();
        Refresh();
    }

    private void OnDocPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(DocumentViewModel.SelectedObject)) return;
        UpdateHighlightIds();
        ShowSelection();
        ViewChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Пересобрать комплект (с паузой <see cref="Debounce"/>; несколько вызовов подряд — одна сборка).</summary>
    public void Refresh(bool immediately = false)
    {
        if (_disposed) return;
        _cts?.Cancel();
        var cts = _cts = new CancellationTokenSource();
        Status = "Обновление…";
        LastBuild = RunAsync(immediately ? TimeSpan.Zero : Debounce, cts.Token);
    }

    private async Task RunAsync(TimeSpan delay, CancellationToken ct)
    {
        try
        {
            if (delay > TimeSpan.Zero) await Task.Delay(delay, ct).ConfigureAwait(false);
            var (process, assets) = await OnUi(() => (DocumentExporter.Snapshot(_doc.Process), DocumentExporter.Snapshot(_doc.Assets))).ConfigureAwait(false);
            ct.ThrowIfCancellationRequested();
            var pages = await Task.Run(() => DocumentExporter.BuildPages(process, assets, _settings), ct).ConfigureAwait(false);
            ct.ThrowIfCancellationRequested();
            await OnUi<object?>(() => { Apply(pages); return null; }).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex) when (!_disposed)
        {
            // Предпросмотр не должен ронять программу: оставляем прежние листы и пишем причину в строку состояния.
            await OnUi<object?>(() => { Status = $"Не удалось построить: {ex.Message}"; return null; }).ConfigureAwait(false);
        }
    }

    private Task<T> OnUi<T>(Func<T> work)
    {
        if (_ui is null || ReferenceEquals(SynchronizationContext.Current, _ui)) return Task.FromResult(work());
        var tcs = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        _ui.Post(_ =>
        {
            try { tcs.SetResult(_disposed ? throw new OperationCanceledException() : work()); }
            catch (Exception ex) { tcs.SetException(ex); }
        }, null);
        return tcs.Task;
    }

    private void Apply(IReadOnlyList<Page> pages)
    {
        var keepKey = CurrentPage is { } cur ? (cur.DocumentKey, cur.SheetNo) : default;
        _pages = pages;
        var same = pages.ToList().FindIndex(p => keepKey != default && (p.DocumentKey, p.SheetNo) == keepKey);
        _pageIndex = same >= 0 ? same : Math.Min(_pageIndex, Math.Max(0, pages.Count - 1));
        Status = pages.Count == 0 ? "Комплект пуст" : $"Листов: {pages.Count}";
        OnPropertyChanged(string.Empty);
        PagesChanged?.Invoke(this, EventArgs.Empty);
    }

    // ── Подсветка ──

    private void UpdateHighlightIds()
    {
        _highlightIds = HighlightFor(_doc.Process, _doc.SelectedObject);
    }

    /// <summary>Выбранный узел и все его потомки (строки карт ссылаются на Id узла).</summary>
    public static HashSet<Guid> HighlightFor(TechProcess process, object selected)
    {
        var ids = new HashSet<Guid>();
        // Ресурс (станок, профессия, оснастка) — строки его операции или перехода.
        if (selected is Equipment or Worker or Tooling && Shell.ObjectPath.OwnerOf(process, selected) is { } owner) selected = owner;
        if (selected is not ProcessNode node) return ids;
        void Walk(ProcessNode n)
        {
            ids.Add(n.Id);
            foreach (var c in n.GetChildren()) Walk(c);
        }
        Walk(node);
        return ids;
    }

    /// <summary>Лист, на котором выбранный узел встречается первым (по строкам, затем по операции листа).</summary>
    public int FindPageFor(IReadOnlySet<Guid> ids)
    {
        if (ids.Count == 0) return -1;
        var i = _pages.ToList().FindIndex(p => p.Rows.Any(r => r.SourceId is { } s && ids.Contains(s)));
        if (i >= 0) return i;
        return _pages.ToList().FindIndex(p => p.OperationId is { } op && ids.Contains(op));
    }

    /// <summary>Перейти к листу выбранной операции/перехода (F5 и выбор в навигаторе).</summary>
    public void ShowSelection()
    {
        var i = FindPageFor(_highlightIds);
        if (i >= 0) PageIndex = i;
    }

    public void Next() => PageIndex = _pageIndex + 1;
    public void Prev() => PageIndex = _pageIndex - 1;

    public void Dispose()
    {
        _disposed = true;
        _doc.Changed -= OnDocChanged;
        _doc.PropertyChanged -= OnDocPropertyChanged;
        _cts?.Cancel();
    }
}
