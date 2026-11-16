using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using ZiTech.Core.Drawings;
using ZiTech.Core.Model;
using Image = System.Windows.Controls.Image;

namespace ZiTech.App.Views.Sketches;

/// <summary>
/// Картинка эскиза со слоем «Размеры чертежа»: в режиме (<see cref="IsActive"/>) у эскиза из КОМПАС
/// (<see cref="Sketch.Source"/>) надписи размеров обведены, под курсором — подсвечены, курсор — рука;
/// щелчок — <see cref="Picked"/> с Id размера чертежа. Сетка по размеру картинки: слой совпадает с ней при любом масштабе.
/// </summary>
public sealed class DimensionPickLayer : Grid
{
    /// <summary>Запас вокруг надписи при подсветке и попадании, мм листа.</summary>
    public const double PadMm = 0.8;

    private readonly Canvas _canvas = new() { IsHitTestVisible = false };
    private Sketch? _sketch;
    private bool _active;
    private long? _hover;

    public DimensionPickLayer(Image image)
    {
        Image = image;
        HorizontalAlignment = HorizontalAlignment.Center;
        VerticalAlignment = VerticalAlignment.Center;
        Children.Add(image);
        Children.Add(_canvas);
        MouseMove += (_, e) => Hover(e.GetPosition(Image));
        MouseLeave += (_, _) => Hover(null);
        MouseLeftButtonUp += (_, e) =>
        {
            if (!_active) return;
            if (HitAt(e.GetPosition(Image)) is { } id && _sketch is { } s)
            {
                e.Handled = true;
                Picked?.Invoke(s, id);
            }
        };
        SizeChanged += (_, _) => Redraw();
        image.SizeChanged += (_, _) => Redraw();
    }

    public Image Image { get; }

    /// <summary>Щелчок по надписи размера: эскиз и Id размера чертежа.</summary>
    public event Action<Sketch, long>? Picked;

    /// <summary>Показанный эскиз (картинка — <see cref="Image"/>.Source).</summary>
    public Sketch? Sketch
    {
        get => _sketch;
        set { _sketch = value; _hover = null; Redraw(); }
    }

    /// <summary>Режим «Размеры чертежа» включён.</summary>
    public bool IsActive
    {
        get => _active;
        set { _active = value; _hover = null; Redraw(); }
    }

    /// <summary>Размер под курсором (Id размера чертежа); null — нет.</summary>
    public long? Hovered => _hover;

    /// <summary>Сколько надписей обведено (для тестов).</summary>
    public int ShownRects => _canvas.Children.Count;

    /// <summary>Картинка эскиза в пикселях; null — нет.</summary>
    private BitmapSource? Bitmap => Image.Source as BitmapSource;

    private (SketchDrawingSource Source, SheetPixelMap Map, double Sx, double Sy)? Geometry()
    {
        if (!_active || _sketch?.Source is not { Dpi: > 0 } src || Bitmap is not { PixelWidth: > 0, PixelHeight: > 0 } bmp) return null;
        if (Image.ActualWidth <= 0 || Image.ActualHeight <= 0) return null;
        return (src, src.CreateMap(bmp.PixelWidth, bmp.PixelHeight), Image.ActualWidth / bmp.PixelWidth, Image.ActualHeight / bmp.PixelHeight);
    }

    /// <summary>Размер под точкой картинки (координаты показа, как <c>e.GetPosition(Image)</c>); null — мимо или режим выключен.</summary>
    public long? HitAt(Point p)
    {
        if (Geometry() is not { } g) return null;
        return g.Map.HitTest(p.X / g.Sx, p.Y / g.Sy, g.Source.Dimensions, PadMm);
    }

    /// <summary>Центр надписи размера в координатах показа (для тестов и снимков); null — нет такой надписи.</summary>
    public Point? CenterOf(long id)
    {
        if (Geometry() is not { } g) return null;
        var found = g.Source.Dimensions.Where(d => d.Id == id).ToList();
        if (found.Count == 0) return null;
        var r = g.Map.ToPixelRect(found[0].Rect);
        return new Point((r.Left + r.Right) / 2 * g.Sx, (r.Top + r.Bottom) / 2 * g.Sy);
    }

    /// <summary>Навести курсор (координаты показа; null — ушёл).</summary>
    public void Hover(Point? p)
    {
        var id = p is { } pt ? HitAt(pt) : null;
        Cursor = id is null ? null : Cursors.Hand;
        if (id == _hover) return;
        _hover = id;
        Redraw();
    }

    private void Redraw()
    {
        _canvas.Children.Clear();
        if (Geometry() is not { } g) { Cursor = null; return; }
        foreach (var (id, rect) in g.Source.Dimensions)
        {
            var r = g.Map.ToPixelRect(rect, PadMm / 2);
            var hot = id == _hover;
            var shape = new Rectangle
            {
                Width = Math.Max(2, r.Width * g.Sx),
                Height = Math.Max(2, r.Height * g.Sy),
                StrokeThickness = hot ? 2 : 1,
                RadiusX = 2,
                RadiusY = 2,
                Opacity = hot ? 1 : 0.55,
                Tag = id,
            };
            shape.SetResourceReference(Shape.StrokeProperty, "Zs.Accent");
            if (hot) shape.SetResourceReference(Shape.FillProperty, "Zs.AccentSelection");
            Canvas.SetLeft(shape, r.Left * g.Sx);
            Canvas.SetTop(shape, r.Top * g.Sy);
            _canvas.Children.Add(shape);
        }
    }
}

/// <summary>Пустая строка — свёрнуто, иначе — видно.</summary>
internal sealed class EmptyToCollapsed : System.Windows.Data.IValueConverter
{
    public static readonly EmptyToCollapsed Instance = new();

    public object Convert(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture) =>
        string.IsNullOrEmpty(value as string) ? Visibility.Collapsed : Visibility.Visible;

    public object ConvertBack(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture) =>
        throw new NotSupportedException();
}
