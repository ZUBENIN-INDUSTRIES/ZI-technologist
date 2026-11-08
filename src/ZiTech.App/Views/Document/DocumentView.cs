using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Wpf.Ui.Controls;
using ZiTech.App.UI.Hints;
using ZiTech.App.Shell;
using ZiTech.App.UI.Effects;
using ZiTech.App.ViewModels;
using ZiTech.App.UI.Controls;
using ZiTech.Core.Model;
using ZiTech.Storage;
using Button = System.Windows.Controls.Button;
using TextBlock = System.Windows.Controls.TextBlock;

namespace ZiTech.App.Views.Document;

/// <summary>Провайдеры, из которых собирается окно документа (одни на все документы).</summary>
public sealed record DocumentViewParts(
    INavigatorProvider Navigator,
    IReadOnlyList<IEditorTabProvider> EditorTabs,
    IReadOnlyList<IBottomPanelProvider> BottomPanels,
    IReadOnlyList<IRightPanelProvider> RightPanels,
    ShellLayout? Layout = null);

/// <summary>
/// Окно документа по макету: дерево ТП | строка пути и вкладки выбранного объекта (от <see cref="IEditorTabProvider"/>) |
/// правая панель (точка расширения, в «Стандартной» компоновке свёрнута); снизу — нижняя панель
/// («Проверка ТП / Сообщения / Связь с КОМПАС»). Размеры — в настройках, компоновка — <see cref="ShellLayout"/>.
/// </summary>
public sealed class DocumentView : Grid, IDisposable
{
    private const double SplitterSize = 4;
    private readonly DocumentViewModel _doc;
    private readonly MainViewModel _shell;
    private readonly DocumentViewParts _parts;
    private readonly WindowLayout _layout;
    private readonly TabControl _editorTabs = new();
    private readonly TextBlock _noEditor;
    private readonly WrapPanel _path = new() { VerticalAlignment = VerticalAlignment.Center };
    private readonly ColumnDefinition _navColumn, _navSplitColumn, _rightColumn, _rightSplitColumn;
    private readonly RowDefinition _bottomRow, _bottomSplitRow;
    private readonly FrameworkElement? _rightPanel, _bottomPanel;
    private readonly GridSplitter? _rightSplitter, _bottomSplitter;
    private readonly GridSplitter _navSplitter;
    private readonly Border _navHost;
    private readonly FrameworkElement _navigator;
    private readonly List<FrameworkElement> _panelViews = [];
    private readonly Dictionary<string, TabItem> _persistent = new(StringComparer.Ordinal);
    private readonly Border _banner;
    private Func<FrameworkElement>? _buildRight;
    private TabControl? _rightTabs;
    private Type? _editorTargetType;

    public DocumentView(DocumentViewModel doc, MainViewModel shell, DocumentViewParts parts)
    {
        _doc = doc;
        _shell = shell;
        _parts = parts;
        _layout = shell.Settings.Layout;

        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });                              // плашка «только чтение»
        RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star), MinHeight = 120 });
        RowDefinitions.Add(_bottomSplitRow = new RowDefinition { Height = new GridLength(SplitterSize) });
        RowDefinitions.Add(_bottomRow = new RowDefinition { Height = new GridLength(_layout.BottomPanelHeight), MinHeight = 0 });

        // ── Плашка «Только чтение» ──
        _banner = BuildBanner();
        Children.Add(_banner);

        // ── Средняя строка: дерево | редактор | правая панель ──
        var middle = new Grid();
        SetRow(middle, 1);
        middle.ColumnDefinitions.Add(_navColumn = new ColumnDefinition { Width = new GridLength(_layout.NavigatorWidth), MinWidth = 0 });
        middle.ColumnDefinitions.Add(_navSplitColumn = new ColumnDefinition { Width = new GridLength(SplitterSize) });
        middle.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 300 });
        middle.ColumnDefinitions.Add(_rightSplitColumn = new ColumnDefinition { Width = new GridLength(SplitterSize) });
        middle.ColumnDefinitions.Add(_rightColumn = new ColumnDefinition { Width = new GridLength(_layout.RightPanelWidth), MinWidth = 0 });
        Children.Add(middle);

        _navigator = parts.Navigator.Create(doc, shell);
        _navHost = Area(_navigator, 0, "Zs.Panel", new Thickness(0, 0, 1, 0), new Thickness(8, 0, 8, 6));
        middle.Children.Add(_navHost);
        _navSplitter = Splitter(vertical: true, column: 1);
        _navSplitter.DragCompleted += (_, _) => { _layout.NavigatorWidth = _navColumn.ActualWidth; };
        middle.Children.Add(_navSplitter);

        // ── Редактор: строка пути над вкладками объекта ──
        _editorTabs.Style = (Style)Application.Current.FindResource("ZsPanelTabs");
        _noEditor = new TextBlock
        {
            Text = "Для выбранного объекта редактора пока нет.",
            Style = (Style)Application.Current.FindResource("MutedText"),
            Margin = new Thickness(4),
        };
        var editorHost = new DockPanel();
        var pathBar = new Border { Padding = new Thickness(2, 6, 2, 4), Child = _path };
        AutomationProperties.SetName(_path, "Путь к выбранному объекту");
        DockPanel.SetDock(pathBar, Dock.Top);
        editorHost.Children.Add(pathBar);
        var tabsHost = new Grid();
        tabsHost.Children.Add(_editorTabs);
        tabsHost.Children.Add(_noEditor);
        editorHost.Children.Add(tabsHost);
        middle.Children.Add(Area(editorHost, 2, "Zs.Window", new Thickness(0), new Thickness(14, 2, 14, 8)));

        if (parts.RightPanels.Count > 0)
        {
            _rightSplitter = Splitter(vertical: true, column: 3);
            _rightSplitter.DragCompleted += (_, _) => { _layout.RightPanelWidth = _rightColumn.ActualWidth; };
            middle.Children.Add(_rightSplitter);
            var tabs = parts.RightPanels.Select(p => (p.Id, p.Title, (Func<PanelContext, FrameworkElement>)p.Create)).ToList();
            // Правая панель строится при первом показе: скрытая не держит свой предпросмотр и не пересобирает его после каждой правки.
            _buildRight = () => BuildPanel(tabs, () => shell.RightPanelVisible = false, out _rightTabs, remember: true);
            _rightPanel = Area(null, 4, "Zs.Panel", new Thickness(1, 0, 0, 0), new Thickness(10));
            middle.Children.Add(_rightPanel);
        }

        // ── Нижняя панель ──
        if (parts.BottomPanels.Count > 0)
        {
            _bottomSplitter = Splitter(vertical: false, column: 0);
            SetRow(_bottomSplitter, 2);
            _bottomSplitter.DragCompleted += (_, _) => { _layout.BottomPanelHeight = _bottomRow.ActualHeight; };
            Children.Add(_bottomSplitter);
            var tabs = parts.BottomPanels.Select(p => (p.Id, p.Title, (Func<PanelContext, FrameworkElement>)p.Create)).ToList();
            var bottom = new Border
            {
                Padding = new Thickness(10, 2, 10, 4),
                BorderThickness = new Thickness(0, 1, 0, 0),
                Child = BuildPanel(tabs, () => shell.BottomPanelVisible = false, out _, remember: false),
            };
            bottom.SetResourceReference(Border.BackgroundProperty, "Zs.Panel");
            bottom.SetResourceReference(Border.BorderBrushProperty, "Zs.Border");
            SetRow(bottom, 3);
            Children.Add(bottom);
            _bottomPanel = bottom;
        }

        _doc.PropertyChanged += OnDocPropertyChanged;
        _doc.Changed += OnDocChanged;
        _shell.PropertyChanged += OnShellPropertyChanged;
        if (parts.Layout is { } l) l.Changed += OnLayoutChanged;
        ApplyPanels();
        UpdateBanner();
        RebuildEditor();
    }

    /// <summary>Вкладки редактора выбранного объекта (для проверок и <see cref="EditorTabSelector"/>).</summary>
    internal TabControl EditorTabs => _editorTabs;

    /// <summary>Вкладки правой панели («Эскиз», «Документация»); null — панель ещё не показывалась. <see cref="TabItem.Tag"/> — Id провайдера.</summary>
    internal TabControl? RightPanelTabs => _rightTabs;

    /// <summary>Звенья строки пути.</summary>
    internal IReadOnlyList<PathSegment> CurrentPath { get; private set; } = [];

    private static Border Area(UIElement? child, int column, string background, Thickness border, Thickness padding)
    {
        var b = new Border { Padding = padding, BorderThickness = border, Child = child };
        b.SetResourceReference(Border.BackgroundProperty, background);
        b.SetResourceReference(Border.BorderBrushProperty, "Zs.Border");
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
            ToolTip = "Потяните, чтобы изменить размер панели",
        };
        SetColumn(s, column);
        return s;
    }

    /// <summary>
    /// Вкладки панели + кнопка «Свернуть». <paramref name="remember"/> — выбранная вкладка берётся из
    /// <see cref="MainViewModel.RightPanelTab"/> и пишется туда при смене (правая панель).
    /// </summary>
    private FrameworkElement BuildPanel(IReadOnlyList<(string Id, string Title, Func<PanelContext, FrameworkElement> Create)> providers, Action collapse,
        out TabControl tabControl, bool remember)
    {
        var grid = new Grid();
        var tabs = new TabControl { Style = (Style)Application.Current.FindResource("ZsPanelTabs") };
        foreach (var (id, title, create) in providers)
        {
            var item = new TabItem { Header = title, Tag = id };
            var view = create(new PanelContext(_doc, _shell, t => item.Header = t));
            item.Content = view;
            _panelViews.Add(view);
            tabs.Items.Add(item);
        }
        tabs.SelectedIndex = 0;
        if (remember)
        {
            SelectPanelTab(tabs, _shell.RightPanelTab);
            tabs.SelectionChanged += (_, e) =>
            {
                if (ReferenceEquals(e.OriginalSource, tabs) && tabs.SelectedItem is TabItem { Tag: string id }) _shell.RightPanelTab = id;
            };
        }
        tabControl = tabs;
        grid.Children.Add(tabs);
        var close = new Button
        {
            Style = (Style)Application.Current.FindResource("ZsIconButton"),
            Content = new SymbolIcon { Symbol = SymbolRegular.Dismiss16, FontSize = 14 },
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 4, 0, 0),
        };
        Hint.SetKey(close, "panel.collapse");
        AutomationProperties.SetName(close, "Свернуть панель");
        close.Click += (_, _) => collapse();
        grid.Children.Add(close);
        return grid;
    }

    private static void SelectPanelTab(TabControl tabs, string id)
    {
        if (tabs.Items.OfType<TabItem>().FirstOrDefault(t => t.Tag as string == id) is { } item) tabs.SelectedItem = item;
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
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(12, 6, 12, 6),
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
        var navVisible = _parts.Layout?.NavigatorVisible ?? true;
        _navColumn.Width = navVisible ? new GridLength(Math.Max(160, _layout.NavigatorWidth)) : new GridLength(0);
        _navSplitColumn.Width = navVisible ? new GridLength(SplitterSize) : new GridLength(0);
        _navHost.Visibility = navVisible ? Visibility.Visible : Visibility.Collapsed;
        _navSplitter.Visibility = _navHost.Visibility;

        var right = _rightPanel is not null && _shell.RightPanelVisible;
        if (right && _buildRight is { } build && _rightPanel is Border host)
        {
            _buildRight = null;
            host.Child = build();
        }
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

    // ── Строка пути ──

    private void UpdatePath()
    {
        CurrentPath = ObjectPath.For(_doc.Process, _doc.SelectedObject);
        _path.Children.Clear();
        for (var i = 0; i < CurrentPath.Count; i++)
        {
            var seg = CurrentPath[i];
            if (i > 0)
            {
                var sep = new TextBlock { Text = "›", Margin = new Thickness(6, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center, FontSize = 12 };
                sep.SetResourceReference(TextBlock.ForegroundProperty, "Zs.Muted");
                _path.Children.Add(sep);
            }
            var last = i == CurrentPath.Count - 1;
            var text = new TextBlock { Text = seg.Label, FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 320 };
            text.SetResourceReference(TextBlock.ForegroundProperty, last ? "Zs.Text" : "Zs.Accent");
            if (last) text.FontWeight = FontWeights.SemiBold;
            var link = new Button
            {
                Content = text,
                Style = (Style)Application.Current.FindResource("ZsRibbonButton"),
                MinWidth = 0,
                MinHeight = 0,
                Padding = new Thickness(4, 1, 4, 1),
                Tag = seg.Target,
            };
            Hint.SetKey(link, last ? "path.current" : "path.segment");
            AutomationProperties.SetName(link, seg.Label);
            var target = seg.Target;
            link.Click += (_, _) => _doc.SelectedObject = target;
            _path.Children.Add(link);
        }
    }

    // ── Вкладки редактора ──

    /// <summary>Вкладки перехода в строке (остальные — в «Ещё ▾»): текст, оснащение, режимы, нормирование, эскизы.</summary>
    internal static readonly IReadOnlyList<string> StepTabOrder = ["step.text", "step.tooling", "step.modes", "norm", "step.sketches"];

    /// <summary>У перехода главные вкладки идут первыми, в порядке <see cref="StepTabOrder"/>; у остальных — порядок провайдеров.</summary>
    internal static IReadOnlyList<IEditorTabProvider> OrderFor(object? target, IReadOnlyList<IEditorTabProvider> tabs)
    {
        if (target is not Step) return tabs;
        var main = StepTabOrder.Select(id => tabs.FirstOrDefault(t => t.Id == id)).OfType<IEditorTabProvider>().ToList();
        return [.. main, .. tabs.Where(t => !main.Contains(t))];
    }

    private void RebuildEditor()
    {
        UpdatePath();
        // Вкладка помнится только между объектами одного типа (переход → переход); иначе — первая по OrderFor (у перехода «Текст перехода»).
        // Постоянная вкладка («Предпросмотр карт») остаётся выбранной при любой смене объекта.
        var sameType = _doc.SelectedObject?.GetType() is { } type && type == _editorTargetType;
        _editorTargetType = _doc.SelectedObject?.GetType();
        var selected = _editorTabs.SelectedItem as TabItem;
        var keepSelected = sameType || (selected is not null && _persistent.ContainsValue(selected));
        var selectedHeader = keepSelected ? selected?.Header as string : null;
        foreach (TabItem old in _editorTabs.Items)
            if (!_persistent.ContainsValue(old)) DisposeView(old.Content);
        _editorTabs.Items.Clear();

        var context = new EditorContext(_doc, _doc.SelectedObject, _shell);
        var isStep = _doc.SelectedObject is Step;
        PanelTabStrip.SetVisibleLimit(_editorTabs, isStep ? StepTabOrder.Count : 0);
        foreach (var p in OrderFor(_doc.SelectedObject, ProviderSet.EditorTabs(_parts.EditorTabs, _doc.SelectedObject)))
        {
            if (p is IPersistentEditorTab)
            {
                if (!_persistent.TryGetValue(p.Id, out var kept))
                    _persistent[p.Id] = kept = new TabItem { Header = p.Title, Content = p.Create(context) };
                _editorTabs.Items.Add(kept);
                continue;
            }
            _editorTabs.Items.Add(new TabItem { Header = p.Title, Content = p.Create(context) });
        }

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

    private void OnDocChanged(object? sender, EventArgs e) => UpdatePath();

    private void OnShellPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MainViewModel.RightPanelVisible) or nameof(MainViewModel.BottomPanelVisible)) ApplyPanels();
        else if (e.PropertyName == nameof(MainViewModel.RightPanelTab) && _rightTabs is { } tabs) SelectPanelTab(tabs, _shell.RightPanelTab);
    }

    private void OnLayoutChanged(object? sender, EventArgs e) => ApplyPanels();

    private static void DisposeView(object? view)
    {
        if (view is IDisposable d) d.Dispose();
        if (view is FrameworkElement { DataContext: IDisposable dc }) dc.Dispose();
    }

    public void Dispose()
    {
        _doc.PropertyChanged -= OnDocPropertyChanged;
        _doc.Changed -= OnDocChanged;
        _shell.PropertyChanged -= OnShellPropertyChanged;
        if (_parts.Layout is { } l) l.Changed -= OnLayoutChanged;
        foreach (TabItem t in _editorTabs.Items)
            if (!_persistent.ContainsValue(t)) DisposeView(t.Content);
        foreach (var t in _persistent.Values) DisposeView(t.Content);
        foreach (var v in _panelViews) DisposeView(v);
        DisposeView(_navigator);
    }
}
