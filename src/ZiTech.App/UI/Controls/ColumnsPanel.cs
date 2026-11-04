using System.Windows;
using System.Windows.Controls;

namespace ZiTech.App.UI.Controls;

/// <summary>
/// Панель из одной или двух колонок по ширине: пока колонка шире <see cref="MinColumnWidth"/> не помещается дважды —
/// всё в один столбец; на широком экране — два. Карточки тянутся по ширине колонки.
/// <see cref="Balanced"/> = false — следующий элемент идёт в более короткую колонку (карточки разной высоты);
/// true — первая половина элементов слева, вторая справа (строки «подпись — поле» одной высоты).
/// </summary>
public sealed class ColumnsPanel : Panel
{
    public static readonly DependencyProperty MinColumnWidthProperty = DependencyProperty.Register(
        nameof(MinColumnWidth), typeof(double), typeof(ColumnsPanel),
        new FrameworkPropertyMetadata(480.0, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public static readonly DependencyProperty GapProperty = DependencyProperty.Register(
        nameof(Gap), typeof(double), typeof(ColumnsPanel),
        new FrameworkPropertyMetadata(16.0, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public static readonly DependencyProperty BalancedProperty = DependencyProperty.Register(
        nameof(Balanced), typeof(bool), typeof(ColumnsPanel),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public double MinColumnWidth { get => (double)GetValue(MinColumnWidthProperty); set => SetValue(MinColumnWidthProperty, value); }
    public double Gap { get => (double)GetValue(GapProperty); set => SetValue(GapProperty, value); }
    public bool Balanced { get => (bool)GetValue(BalancedProperty); set => SetValue(BalancedProperty, value); }

    private int _columns = 1;
    private int[] _column = [];
    private double[] _top = [];
    private double _colWidth;

    /// <summary>Сколько колонок сейчас (для проверок).</summary>
    public int Columns => _columns;

    protected override Size MeasureOverride(Size available)
    {
        var width = double.IsInfinity(available.Width) ? MinColumnWidth : available.Width;
        _columns = Math.Clamp((int)Math.Floor((width + Gap) / (MinColumnWidth + Gap)), 1, 2);
        _colWidth = (width - Gap * (_columns - 1)) / _columns;

        var items = InternalChildren.Cast<UIElement>().Where(c => c.Visibility != Visibility.Collapsed).ToList();
        _column = new int[InternalChildren.Count];
        _top = new double[InternalChildren.Count];
        var heights = new double[_columns];
        var half = (int)Math.Ceiling(items.Count / (double)_columns);
        for (var i = 0; i < items.Count; i++)
        {
            var item = items[i];
            item.Measure(new Size(_colWidth, double.PositiveInfinity));
            var col = _columns == 1 ? 0
                : Balanced ? Math.Min(i / Math.Max(1, half), _columns - 1)
                : heights[0] <= heights[1] ? 0 : 1;
            var index = InternalChildren.IndexOf(item);
            _column[index] = col;
            _top[index] = heights[col];
            heights[col] += item.DesiredSize.Height;
        }
        return new Size(width, heights.Max());
    }

    protected override Size ArrangeOverride(Size final)
    {
        for (var i = 0; i < InternalChildren.Count; i++)
        {
            var c = InternalChildren[i];
            if (c.Visibility == Visibility.Collapsed) continue;
            c.Arrange(new Rect(_column[i] * (_colWidth + Gap), _top[i], _colWidth, c.DesiredSize.Height));
        }
        return final;
    }
}
