using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Wpf.Ui.Controls;
using ZiTech.App.Shell;
using ZiTech.App.UI.Effects;
using ZiTech.App.ViewModels;
using ZiTech.Storage;
using Button = System.Windows.Controls.Button;
using TextBlock = System.Windows.Controls.TextBlock;

namespace ZiTech.App.Views.Document;

/// <summary>Провайдеры, из которых собирается окно документа (одни на все документы).</summary>
public sealed record DocumentViewParts(
    INavigatorProvider Navigator,
    IReadOnlyList<IEditorTabProvider> EditorTabs,
    IReadOnlyList<IBottomPanelProvider> BottomPanels,
    IReadOnlyList<IRightPanelProvider> RightPanels);

/// <summary>
/// Окно документа: навигатор | редактор (вкладки от <see cref="IEditorTabProvider"/>) | правая панель,
/// снизу — нижняя панель. Панели сворачиваются и меняют размер (Grid + GridSplitter), размеры — в настройках.
/// </summary>
public sealed class DocumentView : Grid, IDisposable
{
    private const double SplitterSize = 6;
    private readonly DocumentViewModel _doc;
    private readonly MainViewModel _shell;
    private readonly DocumentViewParts _parts;
    private readonly WindowLayout _layout;
    private readonly TabControl _editorTabs = new();
    private readonly TextBlock _noEditor;
    private readonly ColumnDefinition _navColumn, _rightColumn, _rightSplitColumn;
    private readonly RowDefinition _bottomRow, _bottomSplitRow;
    private readonly FrameworkElement? _rightPanel, _bottomPanel;
    private readonly GridSplitter? _rightSplitter, _bottomSplitter;
    private readonly FrameworkElement _navigator;
    private readonly List<FrameworkElement> _panelViews = [];
    private readonly Border _banner;

    public DocumentView(DocumentViewModel doc, MainViewModel shell, DocumentViewParts parts)
    {
        _doc = doc;
        _shell = shell;
        _parts = parts;
        _layout = shell.Settings.Layout;
        Margin = new Thickness(8, 0, 8, 0);

        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });                              // плашка «только чтение»
        RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star), MinHeight = 120 });
        RowDefinitions.Add(_bottomSplitRow = new RowDefinition { Height = new GridLength(SplitterSize) });
        RowDefinitions.Add(_bottomRow = new RowDefinition { Height = new GridLength(_layout.BottomPanelHeight), MinHeight = 0 });

        // ── Плашка «Только чтение» ──
        _banner = BuildBanner();
        Children.Add(_banner);

        // ── Средняя строка: навигатор | редактор | правая панель ──
        var middle = new Grid();
        SetRow(middle, 1);
        middle.ColumnDefinitions.Add(_navColumn = new ColumnDefinition { Width = new GridLength(_layout.NavigatorWidth), MinWidth = 160 });
        middle.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(SplitterSize) });
        middle.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 300 });
        middle.ColumnDefinitions.Add(_rightSplitColumn = new ColumnDefinition { Width = new GridLength(SplitterSize) });
        middle.ColumnDefinitions.Add(_rightColumn = new ColumnDefinition { Width = new GridLength(_layout.RightPanelWidth), MinWidth = 0 });
        Children.Add(middle);

        _navigator = parts.Navigator.Create(doc, shell);
        middle.Children.Add(Card(_navigator, 0, padding: new Thickness(6, 10, 6, 10)));
        var navSplitter = Splitter(vertical: true, column: 1);
        navSplitter.DragCompleted += (_, _) => { _layout.NavigatorWidth = _navColumn.ActualWidth; };
        middle.Children.Add(navSplitter);

        _editorTabs.Style = (Style)Application.Current.FindResource("ZsPanelTabs");
        _noEditor = new TextBlock
        {
            Text = "Для выбранного объекта редактора пока нет.",
            Style = (Style)Application.Current.FindResource("MutedText"),
            Margin = new Thickness(4),
        };
        var editorHost = new Grid();
        editorHost.Children.Add(_editorTabs);
        editorHost.Children.Add(_noEditor);
        middle.Children.Add(Card(editorHost, 2, padding: new Thickness(14, 12, 14, 12)));

        if (parts.RightPanels.Count > 0)
        {
            _rightSplitter = Splitter(vertical: true, column: 3);
            _rightSplitter.DragCompleted += (_, _) => { _layout.RightPanelWidth = _rightColumn.ActualWidth; };
            middle.Children.Add(_rightSplitter);
            var tabs = parts.RightPanels.Select(p => (p.Title, (Func<PanelContext, FrameworkElement>)p.Create)).ToList();
            _rightPanel = Card(BuildPanel(tabs, () => shell.RightPanelVisible = false), 4, padding: new Thickness(10, 10, 10, 10));
            middle.Children.Add(_rightPanel);
        }

        // ── Нижняя панель ──
        if (parts.BottomPanels.Count > 0)
        {
            _bottomSplitter = Splitter(vertical: false, column: 0);
            SetRow(_bottomSplitter, 2);
            _bottomSplitter.DragCompleted += (_, _) => { _layout.BottomPanelHeight = _bottomRow.ActualHeight; };
            Children.Add(_bottomSplitter);
            var tabs = parts.BottomPanels.Select(p => (p.Title, (Func<PanelContext, FrameworkElement>)p.Create)).ToList();
            var bottom = new Border
            {
                Style = (Style)Application.Current.FindResource("ZsPanel"),
                Padding = new Thickness(10, 8, 10, 8),
                Child = BuildPanel(tabs, () => shell.BottomPanelVisible = false),
            };
            SetRow(bottom, 3);
            Children.Add(bottom);
            _bottomPanel = bottom;
        }

        _doc.PropertyChanged += OnDocPropertyChanged;
        _shell.PropertyChanged += OnShellPropertyChanged;
        ApplyPanels();
        UpdateBanner();
        RebuildEditor();
    }

    private static Border Card(UIElement child, int column, Thickness padding)
    {
        var b = new Border
        {
            Style = (Style)Application.Current.FindResource("ZsPanel"),
            Padding = padding,
            Child = child,
        };
        SetColumn(b, column);
        return b;
    }

    private static GridSplitter Splitter(bool vertical, int column)
    {
        var s = new GridSplitter
        {
            Style = (Style)Application.Current.FindResource("ZsSplitter"),
            ResizeBehavior = GridResizeBehavior.PreviousAndNext,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            ResizeDirection = vertical ? GridResizeDirection.Columns : GridResizeDirection.Rows,
        };
        SetColumn(s, column);
        return s;
    }

    /// <summary>Вкладки панели + кнопка «Свернуть».</summary>
    private FrameworkElement BuildPanel(IReadOnlyList<(string Title, Func<PanelContext, FrameworkElement> Create)> providers, Action collapse)
    {
        var grid = new Grid();
        var tabs = new TabControl { Style = (Style)Application.Current.FindResource("ZsPanelTabs") };
        foreach (var (title, create) in providers)
        {
            var item = new TabItem { Header = title };
            var view = create(new PanelContext(_doc, _shell, t => item.Header = t));
            item.Content = view;
            _panelViews.Add(view);
            tabs.Items.Add(item);
        }
        tabs.SelectedIndex = 0;
        grid.Children.Add(tabs);
        var close = new Button
        {
            Style = (Style)Application.Current.FindResource("ZsIconButton"),
            Content = new SymbolIcon { Symbol = SymbolRegular.Dismiss16, FontSize = 14 },
            ToolTip = "Свернуть панель",
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
        };
        close.Click += (_, _) => collapse();
        grid.Children.Add(close);
        return grid;
    }

    private Border BuildBanner()
    {
        var text = new TextBlock { VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap };
        var sp = new StackPanel { Orientation = Orientation.Horizontal };
        sp.Children.Add(new SymbolIcon { Symbol = SymbolRegular.LockClosed16, FontSize = 16, Margin = new Thickness(0, 0, 8, 0) }
            .Themed(SymbolIcon.ForegroundProperty, "Zs.Warning"));
        sp.Children.Add(new TextBlock { Text = "Только чтение", FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) }
            .Themed(TextBlock.ForegroundProperty, "Zs.Warning"));
        sp.Children.Add(text);
        var b = new Border
        {
            BorderThickness = new Thickness(1),
            CornerRadius = Theme.RadiusControl,
            Padding = new Thickness(12, 6, 12, 6),
            Margin = new Thickness(0, 0, 0, 6),
            Child = sp,
            Tag = text,
        };
        b.SetResourceReference(Border.BackgroundProperty, "Zs.Raised");
        b.SetResourceReference(Border.BorderBrushProperty, "Zs.Border");
        return b;
    }

    private void UpdateBanner()
    {
        _banner.Visibility = _doc.IsReadOnly ? Visibility.Visible : Visibility.Collapsed;
        ((TextBlock)_banner.Tag).Text = (_doc.ReadOnlyReason ?? "") + " Правка заблокирована; доступно «Сохранить как».";
    }

    private void ApplyPanels()
    {
        var right = _rightPanel is not null && _shell.RightPanelVisible;
        _rightColumn.Width = right ? new GridLength(Math.Max(120, _layout.RightPanelWidth)) : new GridLength(0);
        _rightSplitColumn.Width = right ? new GridLength(SplitterSize) : new GridLength(0);
        if (_rightPanel is not null) _rightPanel.Visibility = right ? Visibility.Visible : Visibility.Collapsed;
        if (_rightSplitter is not null) _rightSplitter.Visibility = right ? Visibility.Visible : Visibility.Collapsed;

        var bottom = _bottomPanel is not null && _shell.BottomPanelVisible;
        _bottomRow.Height = bottom ? new GridLength(Math.Max(80, _layout.BottomPanelHeight)) : new GridLength(0);
        _bottomSplitRow.Height = bottom ? new GridLength(SplitterSize) : new GridLength(0);
        if (_bottomPanel is not null) _bottomPanel.Visibility = bottom ? Visibility.Visible : Visibility.Collapsed;
        if (_bottomSplitter is not null) _bottomSplitter.Visibility = bottom ? Visibility.Visible : Visibility.Collapsed;
    }

    private void RebuildEditor()
    {
        var selectedHeader = (_editorTabs.SelectedItem as TabItem)?.Header as string;
        foreach (TabItem old in _editorTabs.Items) DisposeView(old.Content);
        _editorTabs.Items.Clear();

        var context = new EditorContext(_doc, _doc.SelectedObject, _shell);
        foreach (var p in ProviderSet.EditorTabs(_parts.EditorTabs, _doc.SelectedObject))
            _editorTabs.Items.Add(new TabItem { Header = p.Title, Content = p.Create(context) });

        var keep = _editorTabs.Items.Cast<TabItem>().FirstOrDefault(t => (string)t.Header == selectedHeader);
        _editorTabs.SelectedItem = keep ?? (_editorTabs.Items.Count > 0 ? _editorTabs.Items[0] : null);
        _noEditor.Visibility = _editorTabs.Items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        _editorTabs.Visibility = _editorTabs.Items.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    private void OnDocPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(DocumentViewModel.SelectedObject)) RebuildEditor();
        else if (e.PropertyName is nameof(DocumentViewModel.IsReadOnly) or nameof(DocumentViewModel.ReadOnlyReason)) UpdateBanner();
    }

    private void OnShellPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MainViewModel.RightPanelVisible) or nameof(MainViewModel.BottomPanelVisible)) ApplyPanels();
    }

    private static void DisposeView(object? view)
    {
        if (view is IDisposable d) d.Dispose();
        if (view is FrameworkElement { DataContext: IDisposable dc }) dc.Dispose();
    }

    public void Dispose()
    {
        _doc.PropertyChanged -= OnDocPropertyChanged;
        _shell.PropertyChanged -= OnShellPropertyChanged;
        foreach (TabItem t in _editorTabs.Items) DisposeView(t.Content);
        foreach (var v in _panelViews) DisposeView(v);
        DisposeView(_navigator);
    }
}
