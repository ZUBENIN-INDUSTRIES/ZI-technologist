using ZiTech.App.UI.Hints;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;

namespace ZiTech.App.Views.Sketches;

/// <summary>
/// Содержимое вкладки «Эскизы»: сверху кнопки, слева список листов, справа название листа и просмотр
/// (<see cref="SketchViewer"/>: колесо — масштаб вокруг курсора, перетаскивание — сдвиг, двойной щелчок — вписать).
/// Масштаб на кнопках и в просмотре — одно состояние (<see cref="SketchesViewModel.Zoom"/>, <see cref="SketchesViewModel.FitToWindow"/>),
/// в документ оно не пишется. Весь вид собран в коде; цвета — ресурсы <c>Zs.*</c>.
/// </summary>
public sealed class SketchesView : UserControl
{
    private readonly SketchesViewModel _vm;
    private readonly SketchViewer _layer = new();
    private bool _syncing;

    public SketchesView(SketchesViewModel vm)
    {
        _vm = vm;
        DataContext = vm;
        System.Windows.Automation.AutomationProperties.SetName(_layer, "Просмотр эскиза");
        _layer.Picked += (sketch, id) => _ = _vm.PickAsync(sketch, id);
        _layer.ViewChanged += OnViewChanged;
        SetResourceReference(ForegroundProperty, "Zs.Text");

        var root = new Grid { Margin = new Thickness(0, 4, 0, 8) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.Children.Add(BuildToolbar());

        var body = new Grid { Margin = new Thickness(0, 10, 0, 0) };
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(230) });
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        body.Children.Add(BuildList());
        var right = BuildPreview();
        Grid.SetColumn(right, 1);
        body.Children.Add(right);
        Grid.SetRow(body, 1);
        root.Children.Add(body);
        Content = root;

        vm.PropertyChanged += OnVmChanged;
        SyncLayer();
        ApplyZoom();
    }

    public SketchesViewModel ViewModel => _vm;

    /// <summary>Просмотр эскиза со слоем «Размеры чертежа».</summary>
    public SketchViewer PickLayer => _layer;

    /// <summary>Переключатель «Размеры чертежа» (null — режима нет).</summary>
    public ToggleButton? PickToggle { get; private set; }

    private static Button Btn(string text, string commandPath, string hintKey, string? shortcut = null)
    {
        var b = new Button { Content = text, Margin = new Thickness(0, 0, 8, 6), Padding = new Thickness(12, 5, 12, 5) };
        Hint.SetKey(b, hintKey);
        Hint.SetShortcut(b, shortcut);
        b.SetBinding(ButtonBase.CommandProperty, new Binding(commandPath));
        return b;
    }

    private UIElement BuildToolbar()
    {
        var bar = new WrapPanel();
        bar.Children.Add(Btn("Из файла…", nameof(SketchesViewModel.AddFileCommand), "sketches.addFile"));
        bar.Children.Add(Btn("Из буфера", nameof(SketchesViewModel.AddClipboardCommand), "sketches.addClipboard"));

        var other = new Button { Content = "Из операции ▾", Margin = new Thickness(0, 0, 8, 6), Padding = new Thickness(12, 5, 12, 5) };
        Hint.SetKey(other, "sketches.fromOperation");
        other.Click += (_, _) => ShowOtherMenu(other);
        bar.Children.Add(other);

        var kompas = Btn("Из КОМПАС…", nameof(SketchesViewModel.AddKompasCommand), "sketches.fromKompas");
        bar.Children.Add(kompas);
        if (_vm.Links is not null) bar.Children.Add(Btn("Переснять", nameof(SketchesViewModel.RecaptureCommand), "sketches.recapture"));
        if (_vm.Links is not null)
        {
            PickToggle = new ToggleButton { Content = "Размеры чертежа", Margin = new Thickness(0, 0, 8, 6), Padding = new Thickness(12, 5, 12, 5) };
            Hint.SetKey(PickToggle, "sketches.pickDimensions");
            PickToggle.SetBinding(ToggleButton.IsCheckedProperty, new Binding(nameof(SketchesViewModel.PickDimensions)) { Mode = BindingMode.TwoWay });
            PickToggle.SetBinding(IsEnabledProperty, new Binding(nameof(SketchesViewModel.HasDrawingSource)));
            ToolTipService.SetShowOnDisabled(PickToggle, true);
            bar.Children.Add(PickToggle);
        }

        var sep = new Border { Width = 1, Margin = new Thickness(4, 2, 12, 8) };
        sep.SetResourceReference(Border.BackgroundProperty, "Zs.Border");
        bar.Children.Add(sep);
        bar.Children.Add(Btn("Редактировать", nameof(SketchesViewModel.EditCommand), "sketches.edit"));
        bar.Children.Add(Btn("Сохранить как…", nameof(SketchesViewModel.SaveAsCommand), "sketches.saveAs"));
        bar.Children.Add(Btn("Вверх", nameof(SketchesViewModel.MoveUpCommand), "sketches.up"));
        bar.Children.Add(Btn("Вниз", nameof(SketchesViewModel.MoveDownCommand), "sketches.down"));
        bar.Children.Add(Btn("Удалить", nameof(SketchesViewModel.RemoveCommand), "sketches.remove"));
        return bar;
    }

    private void ShowOtherMenu(Button anchor)
    {
        var menu = new ContextMenu { PlacementTarget = anchor, Placement = PlacementMode.Bottom };
        var items = _vm.OtherSketches();
        if (items.Count == 0)
            menu.Items.Add(new MenuItem { Header = "В других операциях эскизов нет", IsEnabled = false });
        foreach (var o in items)
        {
            var item = new MenuItem { Header = o.Header, IsEnabled = _vm.IsEditable };
            var captured = o;
            item.Click += (_, _) => _vm.AddFromOperation(captured);
            menu.Items.Add(item);
        }
        anchor.ContextMenu = menu;
        menu.IsOpen = true;
    }

    private UIElement BuildList()
    {
        var list = new ListBox { Margin = new Thickness(0, 0, 12, 0), DisplayMemberPath = nameof(SketchItem.Title), BorderThickness = new Thickness(0), Background = Brushes.Transparent };
        list.SetBinding(ItemsControl.ItemsSourceProperty, new Binding(nameof(SketchesViewModel.Items)));
        list.SetBinding(Selector.SelectedItemProperty, new Binding(nameof(SketchesViewModel.Selected)) { Mode = BindingMode.TwoWay });
        System.Windows.Automation.AutomationProperties.SetName(list, "Листы эскизов");

        var hint = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(4, 8, 12, 0), VerticalAlignment = VerticalAlignment.Top, IsHitTestVisible = false };
        if (TryFindResource("MutedText") is Style muted) hint.Style = muted;
        hint.SetBinding(TextBlock.TextProperty, new Binding(nameof(SketchesViewModel.Hint)));

        var grid = new Grid();
        grid.Children.Add(list);
        grid.Children.Add(hint);
        return grid;
    }

    private UIElement BuildPreview()
    {
        var right = new Grid();
        right.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        right.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var top = new Grid { Margin = new Thickness(0, 0, 0, 8) };
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MaxWidth = 320 });
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var label = new TextBlock { Text = "Название листа", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
        if (TryFindResource("MutedText") is Style muted) label.Style = muted;
        top.Children.Add(label);

        var title = new TextBox();
        Hint.SetKey(title, "sketches.title");
        title.SetBinding(TextBox.TextProperty, new Binding(nameof(SketchesViewModel.SelectedTitle)) { Mode = BindingMode.TwoWay, UpdateSourceTrigger = UpdateSourceTrigger.LostFocus });
        title.SetBinding(IsEnabledProperty, new Binding(nameof(SketchesViewModel.HasSelection)));
        title.SetBinding(TextBoxBase.IsReadOnlyProperty, new Binding(nameof(SketchesViewModel.IsReadOnly)));
        Grid.SetColumn(title, 1);
        top.Children.Add(title);

        var zoom = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        zoom.Children.Add(Btn("−", nameof(SketchesViewModel.ZoomOutCommand), "sketches.zoomOut", "колесо"));
        var zt = new TextBlock { MinWidth = 78, TextAlignment = TextAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 6) };
        zt.SetBinding(TextBlock.TextProperty, new Binding(nameof(SketchesViewModel.ZoomText)));
        zoom.Children.Add(zt);
        zoom.Children.Add(Btn("+", nameof(SketchesViewModel.ZoomInCommand), "sketches.zoomIn", "колесо"));
        zoom.Children.Add(Btn("100%", nameof(SketchesViewModel.ZoomActualCommand), "sketches.zoomActual"));
        zoom.Children.Add(Btn("По размеру", nameof(SketchesViewModel.FitCommand), "sketches.fit"));
        Grid.SetColumn(zoom, 3);
        top.Children.Add(zoom);
        right.Children.Add(top);

        var pickHint = new TextBlock { Margin = new Thickness(0, 0, 0, 6), TextWrapping = TextWrapping.Wrap };
        pickHint.SetResourceReference(TextBlock.ForegroundProperty, "Zs.Accent");
        pickHint.SetBinding(TextBlock.TextProperty, new Binding(nameof(SketchesViewModel.PickHint)));
        pickHint.SetBinding(VisibilityProperty, new Binding(nameof(SketchesViewModel.PickHint)) { Converter = EmptyToCollapsed.Instance });
        DockPanel.SetDock(pickHint, Dock.Top);

        // Эскиз — светлый лист на любой теме, как в карте.
        var frame = new Border { Padding = new Thickness(6), Child = _layer, Background = Brushes.White, CornerRadius = new CornerRadius(8) };
        var column = new DockPanel { LastChildFill = true };
        column.Children.Add(pickHint);
        column.Children.Add(frame);
        Grid.SetRow(column, 1);
        right.Children.Add(column);

        return right;
    }

    private void OnVmChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (string.IsNullOrEmpty(e.PropertyName) || e.PropertyName is nameof(SketchesViewModel.Selected) or nameof(SketchesViewModel.Preview)
            or nameof(SketchesViewModel.Vector) or nameof(SketchesViewModel.PickDimensions) or nameof(SketchesViewModel.HasDrawingSource))
            SyncLayer();
        if (string.IsNullOrEmpty(e.PropertyName) || e.PropertyName is nameof(SketchesViewModel.FitToWindow) or nameof(SketchesViewModel.Zoom))
            ApplyZoom();
    }

    private void SyncLayer()
    {
        _layer.Show(_vm.Selected?.Sketch, _vm.Preview, _vm.Vector);
        _layer.IsActive = _vm.PickDimensions && _vm.HasDrawingSource;
    }

    /// <summary>Кнопки масштаба → просмотр: «По размеру» — вписать, иначе масштаб модели вокруг центра окна.</summary>
    private void ApplyZoom()
    {
        if (_syncing) return;
        _syncing = true;
        try
        {
            if (_vm.FitToWindow) { if (!_layer.IsFit) _layer.Fit(); }
            else if (_layer.IsFit || Math.Abs(_layer.Zoom - _vm.Zoom) > 1e-9) _layer.SetZoom(_vm.Zoom);
        }
        finally { _syncing = false; }
    }

    /// <summary>Просмотр (колесо, перетаскивание, двойной щелчок) → подпись масштаба и кнопки.</summary>
    private void OnViewChanged(object? sender, EventArgs e)
    {
        if (_syncing || _layer.View.IsEmpty) return;
        _syncing = true;
        try
        {
            _vm.Zoom = _layer.Zoom;
            _vm.FitToWindow = _layer.IsFit;
        }
        finally { _syncing = false; }
    }
}

/// <summary>Пустая строка — свёрнуто, иначе — видно.</summary>
internal sealed class EmptyToCollapsed : IValueConverter
{
    public static readonly EmptyToCollapsed Instance = new();

    public object Convert(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture) =>
        string.IsNullOrEmpty(value as string) ? Visibility.Collapsed : Visibility.Visible;

    public object ConvertBack(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture) =>
        throw new NotSupportedException();
}
