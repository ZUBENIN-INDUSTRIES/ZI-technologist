using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ZiTech.Core.Drawings;
using ZiTech.Core.Model;

namespace ZiTech.App.Views.Sketches;

/// <summary>
/// Просмотр эскиза — один на вкладку «Эскизы» и на вкладку «Эскиз» правой панели.
/// <list type="bullet">
/// <item>Лист из КОМПАС с векторным снимком (<see cref="Sketch.VectorFileName"/>) рисуется линиями: толщина каждой —
/// постоянное число пикселей при любом масштабе. Нет снимка — картинка эскиза со сглаживанием.</item>
/// <item>Колесо — масштаб вокруг курсора; перетаскивание левой или средней кнопкой — сдвиг; двойной щелчок по пустому
/// месту — вписать лист. Масштаб и сдвиг живут только здесь, в документ не пишутся.</item>
/// <item>Слой «Размеры чертежа» (<see cref="IsActive"/>): надписи размеров обведены, под курсором — подсвечены;
/// щелчок без сдвига — <see cref="Picked"/> с Id размера чертежа.</item>
/// </list>
/// </summary>
public sealed class SketchViewer : FrameworkElement
{
    /// <summary>Запас вокруг надписи при подсветке и попадании, мм листа.</summary>
    public const double PadMm = 0.8;
    /// <summary>Шаг масштаба на одно деление колеса.</summary>
    public const double WheelStep = 1.2;
    private const double MmPerInch = 25.4, Dip = 96;

    public static readonly DependencyProperty AccentBrushProperty = DependencyProperty.Register(
        nameof(AccentBrush), typeof(Brush), typeof(SketchViewer), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty SelectionBrushProperty = DependencyProperty.Register(
        nameof(SelectionBrush), typeof(Brush), typeof(SketchViewer), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    private readonly SheetViewport _view = new();
    private Sketch? _sketch;
    private BitmapSource? _bitmap;
    private SheetVector? _vector;
    private SheetVectorDrawing? _drawing;
    private SheetPixelMap? _map;
    private bool _active;
    private long? _hover;
    private Point? _pressed;
    private Point _last;
    private bool _dragging;
    private int _shown;

    public SketchViewer()
    {
        ClipToBounds = true;
        Focusable = false;
        SnapsToDevicePixels = true;
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
        SetResourceReference(AccentBrushProperty, "Zs.Accent");
        SetResourceReference(SelectionBrushProperty, "Zs.AccentSelection");
    }

    /// <summary>Обводка надписей размеров (ресурс <c>Zs.Accent</c>).</summary>
    public Brush? AccentBrush { get => (Brush?)GetValue(AccentBrushProperty); set => SetValue(AccentBrushProperty, value); }
    /// <summary>Заливка надписи под курсором (ресурс <c>Zs.AccentSelection</c>).</summary>
    public Brush? SelectionBrush { get => (Brush?)GetValue(SelectionBrushProperty); set => SetValue(SelectionBrushProperty, value); }

    /// <summary>Щелчок по надписи размера: эскиз и Id размера чертежа.</summary>
    public event Action<Sketch, long>? Picked;

    /// <summary>Сменился масштаб или сдвиг.</summary>
    public event EventHandler? ViewChanged;

    /// <summary>Показанный эскиз.</summary>
    public Sketch? Sketch => _sketch;
    /// <summary>Картинка эскиза (запасной вид и эскизы не из КОМПАС).</summary>
    public BitmapSource? Bitmap => _bitmap;
    /// <summary>Лист рисуется векторным снимком, а не картинкой.</summary>
    public bool IsVector => _drawing is not null;
    /// <summary>Подготовленный векторный снимок (для тестов).</summary>
    internal SheetVectorDrawing? Drawing => _drawing;
    /// <summary>Масштаб и сдвиг.</summary>
    public SheetViewport View => _view;

    /// <summary>Показать эскиз: картинка и (если есть) векторный снимок листа. Тот же эскиз того же размера — вид сохраняется.</summary>
    public void Show(Sketch? sketch, BitmapSource? bitmap, SheetVector? vector)
    {
        var sameSketch = ReferenceEquals(sketch, _sketch);
        if (sameSketch && ReferenceEquals(bitmap, _bitmap) && ReferenceEquals(vector, _vector)) { RefreshMap(); InvalidateVisual(); return; }
        var (w0, h0, kind0) = (_view.ContentWidth, _view.ContentHeight, IsVector);
        _sketch = sketch;
        _bitmap = bitmap;
        if (!ReferenceEquals(vector, _vector))
        {
            _vector = vector;
            _drawing = null;
            if (vector is not null)
            {
                try { _drawing = SheetVectorDrawing.Build(vector); }
                catch (Exception e) when (e is ArgumentException or InvalidOperationException or NotSupportedException) { _drawing = null; }
            }
        }
        RefreshMap();
        var (w, h) = _drawing is { } d ? (d.Width, d.Height)
            : bitmap is { PixelWidth: > 0, PixelHeight: > 0 } ? (bitmap.PixelWidth, (double)bitmap.PixelHeight) : (0, 0);
        if (!sameSketch || kind0 != IsVector || Math.Abs(w - w0) > 1e-6 || Math.Abs(h - h0) > 1e-6) _view.SetContent(w, h);
        _hover = null;
        Changed();
    }

    private void RefreshMap() =>
        _map = _drawing is null && _sketch?.Source is { Dpi: > 0 } src && _bitmap is { PixelWidth: > 0, PixelHeight: > 0 } bmp
            ? src.CreateMap(bmp.PixelWidth, bmp.PixelHeight) : null;

    /// <summary>Режим «Размеры чертежа» включён.</summary>
    public bool IsActive
    {
        get => _active;
        set { if (_active == value) return; _active = value; _hover = null; Cursor = null; InvalidateVisual(); }
    }

    /// <summary>Размер под курсором (Id размера чертежа); null — нет.</summary>
    public long? Hovered => _hover;

    /// <summary>Сколько надписей обведено (для тестов).</summary>
    public int ShownRects => Rects() is { } r ? r.Count : 0;

    /// <summary>Сколько надписей обведено при последней отрисовке.</summary>
    internal int DrawnRects => _shown;

    // ── Масштаб и сдвиг ──

    /// <summary>Лист показан целиком («вписать»).</summary>
    public bool IsFit => _view.IsFit;

    /// <summary>Пикселей экрана на единицу содержимого при 100 %: мм — как на бумаге (96 dpi), картинка — пиксель в пиксель.</summary>
    public double NaturalScale => IsVector ? Dip / MmPerInch : 1;

    /// <summary>Масштаб относительно 100 % (1 — настоящий размер).</summary>
    public double Zoom => _view.Scale / NaturalScale;

    /// <summary>Показать весь лист.</summary>
    public void Fit()
    {
        _view.Fit();
        Changed();
    }

    /// <summary>Масштаб в <paramref name="factor"/> раз вокруг точки экрана (координаты этого элемента).</summary>
    public void ZoomAt(Point screen, double factor)
    {
        _view.ZoomAt(screen.X, screen.Y, factor);
        Changed();
    }

    /// <summary>Масштаб в <paramref name="factor"/> раз вокруг центра окна.</summary>
    public void ZoomBy(double factor) => ZoomAt(new Point(_view.ViewWidth / 2, _view.ViewHeight / 2), factor);

    /// <summary>Задать масштаб относительно 100 % вокруг центра окна.</summary>
    public void SetZoom(double zoom)
    {
        _view.SetScale(zoom * NaturalScale);
        Changed();
    }

    /// <summary>Сдвинуть лист на экране.</summary>
    public void PanBy(Vector delta)
    {
        _view.Pan(delta.X, delta.Y);
        Changed();
    }

    /// <summary>Поставить точку листа (мм, Y вверх) в центр окна; false — у эскиза нет привязки к листу.</summary>
    public bool CenterOnSheet(double xMm, double yMm)
    {
        if (SheetToContent(xMm, yMm) is not { } c) return false;
        _view.CenterOn(c.X, c.Y);
        Changed();
        return true;
    }

    private void Changed()
    {
        InvalidateVisual();
        ViewChanged?.Invoke(this, EventArgs.Empty);
    }

    protected override Size MeasureOverride(Size availableSize) => new(0, 0);

    protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
    {
        base.OnRenderSizeChanged(sizeInfo);
        _view.SetView(sizeInfo.NewSize.Width, sizeInfo.NewSize.Height);
        Changed();
    }

    // ── Лист ↔ экран ──

    private Point? SheetToContent(double x, double y)
    {
        if (_drawing is { } d) return d.ToContent(x, y);
        if (_map is { } m) { var (px, py) = m.ToPixel(x, y); return new Point(px, py); }
        return null;
    }

    /// <summary>Точка листа (мм, Y вверх) → точка этого элемента; null — у эскиза нет привязки к листу.</summary>
    public Point? SheetToScreen(double xMm, double yMm)
    {
        if (SheetToContent(xMm, yMm) is not { } c) return null;
        var (sx, sy) = _view.ToScreen(c.X, c.Y);
        return new Point(sx, sy);
    }

    /// <summary>Точка этого элемента → точка листа (мм, Y вверх); null — у эскиза нет привязки к листу.</summary>
    public (double X, double Y)? ScreenToSheet(Point p)
    {
        if (_view.IsEmpty) return null;
        var (cx, cy) = _view.ToContent(p.X, p.Y);
        if (_drawing is { } d) return d.ToSheet(cx, cy);
        return _map?.ToMm(cx, cy);
    }

    private List<SketchDimensionRect>? Rects() =>
        _active && !_view.IsEmpty && _sketch?.Source is { Dimensions.Count: > 0 } src && (_drawing is not null || _map is not null) ? src.Dimensions : null;

    /// <summary>Размер под точкой (координаты этого элемента); null — мимо или режим выключен.</summary>
    public long? HitAt(Point p)
    {
        if (Rects() is not { } rects || ScreenToSheet(p) is not { } mm) return null;
        return DimensionHit.Find(mm.X, mm.Y, rects, PadMm);
    }

    /// <summary>Центр надписи размера в координатах этого элемента (для тестов и снимков); null — нет такой надписи.</summary>
    public Point? CenterOf(long id)
    {
        if (Rects() is not { } rects) return null;
        foreach (var (rid, r) in rects)
            if (rid == id) return SheetToScreen((r.X1 + r.X2) / 2, (r.Y1 + r.Y2) / 2);
        return null;
    }

    /// <summary>Навести курсор (координаты этого элемента; null — ушёл).</summary>
    public void Hover(Point? p)
    {
        var id = p is { } pt ? HitAt(pt) : null;
        if (!_dragging) Cursor = id is null ? null : Cursors.Hand;
        if (id == _hover) return;
        _hover = id;
        InvalidateVisual();
    }

    // ── Мышь ──

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        if (_view.IsEmpty) return;
        ZoomAt(e.GetPosition(this), e.Delta > 0 ? WheelStep : 1 / WheelStep);
        Hover(e.GetPosition(this));
        e.Handled = true;
    }

    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        if (e.ChangedButton is not (MouseButton.Left or MouseButton.Middle) || _view.IsEmpty) return;
        var p = e.GetPosition(this);
        if (e.ChangedButton == MouseButton.Left && e.ClickCount == 2)
        {
            // Двойной щелчок по размеру — это два щелчка по нему, а не «вписать»
            if (HitAt(p) is null) Fit();
            e.Handled = true;
            return;
        }
        _pressed = _last = p;
        _dragging = false;
        CaptureMouse();
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        var p = e.GetPosition(this);
        if (_pressed is { } start && IsMouseCaptured)
        {
            if (!_dragging && (Math.Abs(p.X - start.X) > SystemParameters.MinimumHorizontalDragDistance
                               || Math.Abs(p.Y - start.Y) > SystemParameters.MinimumVerticalDragDistance))
            {
                _dragging = true;
                Cursor = Cursors.SizeAll;
            }
            if (_dragging)
            {
                PanBy(p - _last);
                _last = p;
            }
            return;
        }
        Hover(p);
    }

    protected override void OnMouseUp(MouseButtonEventArgs e)
    {
        if (_pressed is null) return;
        var wasDrag = _dragging;
        _pressed = null;
        _dragging = false;
        if (IsMouseCaptured) ReleaseMouseCapture();
        var p = e.GetPosition(this);
        Cursor = null;
        Hover(p);
        e.Handled = true;
        if (!wasDrag && e.ChangedButton == MouseButton.Left) Click(p);
    }

    /// <summary>Щелчок без сдвига в точке этого элемента: по надписи размера — <see cref="Picked"/>. true — попал.</summary>
    public bool Click(Point p)
    {
        if (HitAt(p) is not { } id || _sketch is not { } s) return false;
        Picked?.Invoke(s, id);
        return true;
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        _pressed = null;
        _dragging = false;
        Cursor = _hover is null ? null : Cursors.Hand;
        base.OnLostMouseCapture(e);
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        if (_pressed is null) Hover(null);
        base.OnMouseLeave(e);
    }

    // ── Отрисовка ──

    protected override void OnRender(DrawingContext dc)
    {
        // Прозрачный фон: мышь ловится по всей площади, а не только по линиям
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));
        _shown = 0;
        if (_view.IsEmpty) return;
        if (_drawing is { } drawing)
        {
            dc.PushTransform(new MatrixTransform(_view.Scale, 0, 0, _view.Scale, _view.OffsetX, _view.OffsetY));
            drawing.Draw(dc, _view.Scale);
            dc.Pop();
        }
        else if (_bitmap is { } bmp)
            dc.DrawImage(bmp, new Rect(_view.OffsetX, _view.OffsetY, _view.ContentWidth * _view.Scale, _view.ContentHeight * _view.Scale));

        if (Rects() is not { } rects || AccentBrush is not { } accent) return;
        var thin = new Pen(accent, 1);
        var bold = new Pen(accent, 2);
        var pad = PadMm / 2;
        foreach (var (id, r) in rects)
        {
            if (SheetToScreen(Math.Min(r.X1, r.X2) - pad, Math.Max(r.Y1, r.Y2) + pad) is not { } a
                || SheetToScreen(Math.Max(r.X1, r.X2) + pad, Math.Min(r.Y1, r.Y2) - pad) is not { } b) continue;
            var box = new Rect(a, b);
            if (box.Width < 2) box.Width = 2;
            if (box.Height < 2) box.Height = 2;
            _shown++;
            if (id == _hover)
                dc.DrawRoundedRectangle(SelectionBrush, bold, box, 2, 2);
            else
            {
                dc.PushOpacity(0.55);
                dc.DrawRoundedRectangle(null, thin, box, 2, 2);
                dc.Pop();
            }
        }
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new SketchViewerPeer(this);
}

/// <summary>
/// Доступность просмотра эскиза: масштаб — значение в процентах от «вписать» (100 — весь лист), положение — прокрутка
/// в процентах (центр окна вдоль листа). Этим же пользуются экранные помощники и автоматизация.
/// </summary>
internal sealed class SketchViewerPeer(SketchViewer owner) : FrameworkElementAutomationPeer(owner), IRangeValueProvider, IScrollProvider
{
    private SheetViewport View => owner.View;

    protected override string GetClassNameCore() => nameof(SketchViewer);
    protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Image;
    protected override bool IsControlElementCore() => true;
    protected override bool IsContentElementCore() => true;

    public override object? GetPattern(PatternInterface patternInterface) =>
        patternInterface is PatternInterface.RangeValue or PatternInterface.Scroll ? this : base.GetPattern(patternInterface);

    // Масштаб
    public double Value => View.IsEmpty ? 100 : View.Scale / View.FitScale * 100;
    public bool IsReadOnly => View.IsEmpty;
    public double Minimum => SheetViewport.MinOverFit * 100;
    public double Maximum => SheetViewport.MaxOverFit * 100;
    public double SmallChange => 20;
    public double LargeChange => 100;

    public void SetValue(double value)
    {
        if (View.IsEmpty) return;
        if (Math.Abs(value - 100) < 1e-9) owner.Fit();
        else owner.SetZoom(View.FitScale * value / 100 / owner.NaturalScale);
    }

    // Положение
    public bool HorizontallyScrollable => !View.IsEmpty && !View.IsFit;
    public bool VerticallyScrollable => HorizontallyScrollable;
    public double HorizontalScrollPercent => Percent(View.ViewWidth / 2, View.OffsetX, View.ContentWidth);
    public double VerticalScrollPercent => Percent(View.ViewHeight / 2, View.OffsetY, View.ContentHeight);
    public double HorizontalViewSize => ViewSize(View.ViewWidth, View.ContentWidth);
    public double VerticalViewSize => ViewSize(View.ViewHeight, View.ContentHeight);

    private double Percent(double center, double offset, double size) =>
        View.IsEmpty ? 0 : Math.Clamp((center - offset) / (size * View.Scale) * 100, 0, 100);

    private double ViewSize(double view, double size) =>
        View.IsEmpty ? 100 : Math.Clamp(view / (size * View.Scale) * 100, 0, 100);

    public void SetScrollPercent(double horizontalPercent, double verticalPercent)
    {
        if (View.IsEmpty) return;
        var h = horizontalPercent < 0 ? HorizontalScrollPercent : horizontalPercent;       // −1 — «не менять»
        var v = verticalPercent < 0 ? VerticalScrollPercent : verticalPercent;
        View.CenterOn(View.ContentWidth * h / 100, View.ContentHeight * v / 100);
        owner.PanBy(default);
    }

    public void Scroll(ScrollAmount horizontalAmount, ScrollAmount verticalAmount)
    {
        static double Step(ScrollAmount a, double page) => a switch
        {
            ScrollAmount.SmallIncrement => -page / 10,
            ScrollAmount.LargeIncrement => -page,
            ScrollAmount.SmallDecrement => page / 10,
            ScrollAmount.LargeDecrement => page,
            _ => 0,
        };
        owner.PanBy(new Vector(Step(horizontalAmount, View.ViewWidth), Step(verticalAmount, View.ViewHeight)));
    }
}
