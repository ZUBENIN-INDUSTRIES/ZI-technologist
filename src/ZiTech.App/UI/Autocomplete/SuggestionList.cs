using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using ZiTech.App.UI.Effects;
using ZiTech.Catalogs;

namespace ZiTech.App.UI.Autocomplete;

/// <summary>
/// Выпадающий список подсказок под полем: строка — текст, код, пояснение (ГОСТ, плотность, пределы станка), метка источника
/// («ТП», «Мои», «Стандарт») и, у совета, «обычно после …». Цвета — ресурсы темы (<c>SetResourceReference</c>), поэтому
/// открытый список перекрашивается при смене темы. Общий для полей ввода и текста перехода.
/// </summary>
public sealed class SuggestionList
{
    private readonly Popup _popup;
    private readonly StackPanel _rows = new();
    private readonly List<Border> _views = [];
    private IReadOnlyList<Suggestion> _items = [];
    private int _selected = -1;

    public SuggestionList(UIElement placementTarget)
    {
        var scroll = new ScrollViewer
        {
            MaxHeight = 260,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = _rows,
            Focusable = false,
        };
        var frame = new Border { Child = scroll, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Padding = new Thickness(2), Focusable = false }
            .Themed(Border.BackgroundProperty, "Zs.Panel").Themed(Border.BorderBrushProperty, "Zs.Border");
        _popup = new Popup
        {
            PlacementTarget = placementTarget,
            Placement = PlacementMode.Bottom,
            StaysOpen = false,
            AllowsTransparency = true,
            Child = frame,
            Focusable = false,
        };
        // Клик по строке не должен отнимать фокус у поля. Полоса прокрутки получает нажатие: ползунок тянется мышью
        // (её части не фокусируемые, фокус остаётся в поле, список не закрывается).
        frame.PreviewMouseLeftButtonDown += (_, e) => e.Handled = !InScrollBar(e.OriginalSource as DependencyObject);
    }

    private static bool InScrollBar(DependencyObject? d)
    {
        for (; d is not null; d = d is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d))
            if (d is ScrollBar) return true;
        return false;
    }

    /// <summary>Строка выбрана мышью или клавишей.</summary>
    public event EventHandler<Suggestion>? Chosen;

    public bool IsOpen => _popup.IsOpen;
    public IReadOnlyList<Suggestion> Items => _items;
    public Suggestion? Selected => _selected >= 0 && _selected < _items.Count ? _items[_selected] : null;

    /// <summary>Прямоугольник под курсором (для текста перехода); null — под всем элементом.</summary>
    public Rect? PlacementRectangle
    {
        set
        {
            if (value is { } r) _popup.PlacementRectangle = r;
            else _popup.ClearValue(Popup.PlacementRectangleProperty);
        }
    }

    public void Show(IReadOnlyList<Suggestion> items, double minWidth)
    {
        _items = items;
        _rows.Children.Clear();
        _views.Clear();
        _rows.MinWidth = Math.Max(240, minWidth);
        for (var i = 0; i < items.Count; i++)
        {
            var row = Build(items[i], i);
            _views.Add(row);
            _rows.Children.Add(row);
        }
        Select(items.Count > 0 ? 0 : -1);
        _popup.IsOpen = items.Count > 0;
    }

    public void Close()
    {
        _popup.IsOpen = false;
        _items = [];
    }

    public void Move(int delta)
    {
        if (_items.Count == 0) return;
        Select(Math.Clamp(_selected + delta, 0, _items.Count - 1));
    }

    private void Select(int index)
    {
        _selected = index;
        for (var i = 0; i < _views.Count; i++)
        {
            if (i == index) _views[i].SetResourceReference(Border.BackgroundProperty, "Zs.Selection");
            else _views[i].Background = Brushes.Transparent;
        }
        if (index >= 0 && index < _views.Count) _views[index].BringIntoView();
    }

    private Border Build(Suggestion s, int index)
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto, MaxWidth = 260 });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var text = new TextBlock { Text = s.Text, TextTrimming = TextTrimming.CharacterEllipsis, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center }
            .Themed(TextBlock.ForegroundProperty, "Zs.Text");
        grid.Children.Add(text);

        if (!string.IsNullOrWhiteSpace(s.Code) && s.Code != s.Text)
        {
            var code = new TextBlock { Text = s.Code, Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center }
                .Themed(TextBlock.ForegroundProperty, "Zs.Accent");
            Grid.SetColumn(code, 1);
            grid.Children.Add(code);
        }

        var detail = string.Join(" · ", new[] { s.Badge, s.Detail }.Where(x => !string.IsNullOrWhiteSpace(x)));
        if (detail.Length > 0)
        {
            var d = new TextBlock { Text = detail, Margin = new Thickness(10, 0, 8, 0), TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center }
                .Themed(TextBlock.ForegroundProperty, "Zs.TextSecondary");
            Grid.SetColumn(d, 2);
            grid.Children.Add(d);
        }

        var chip = new Border { CornerRadius = new CornerRadius(4), Padding = new Thickness(6, 1, 6, 1), Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center }
            .Themed(Border.BackgroundProperty, "Zs.ChipBg");
        chip.Child = new TextBlock { Text = SourceLabel(s.Source), FontSize = 11 }.Themed(TextBlock.ForegroundProperty, "Zs.Muted");
        Grid.SetColumn(chip, 3);
        grid.Children.Add(chip);

        var row = new Border { Child = grid, Padding = new Thickness(8, 4, 8, 4), CornerRadius = new CornerRadius(4), Background = Brushes.Transparent, Cursor = Cursors.Hand };
        row.MouseEnter += (_, _) => Select(index);
        row.MouseLeftButtonUp += (_, e) => { e.Handled = true; Select(index); Chosen?.Invoke(this, s); };
        return row;
    }

    /// <summary>Метка источника в строке списка.</summary>
    public static string SourceLabel(SuggestionSource source) => source switch
    {
        SuggestionSource.Process => "ТП",
        SuggestionSource.Mine => "Мои",
        _ => "Стандарт",
    };
}
