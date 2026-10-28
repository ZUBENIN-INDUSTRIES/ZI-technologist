using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using Wpf.Ui.Controls;
using ZiTech.App.Shell;
using ZiTech.App.UI.Effects;
using ZiTech.App.UI.Hints;
using ZiTech.App.UI.Ribbon;
using ZiTech.App.ViewModels;
using ZiTech.App.Views.Document;
using ZiTech.App.Views.GlobalSearch;
using ZiTech.App.Views.Home;
using ZiTech.Storage;
using Button = System.Windows.Controls.Button;
using TextBlock = System.Windows.Controls.TextBlock;
using TextBox = System.Windows.Controls.TextBox;

namespace ZiTech.App;

/// <summary>
/// Главное окно по макету: лента (с «Файл» и контекстной вкладкой выбранного объекта), строка вкладок документов
/// с «Компоновкой» и поиском Ctrl+K, боковая панель 44 px, окно активной вкладки, строка состояния.
/// Состав ленты, боковой панели, редакторов, панелей и строки состояния приходит из DI (папка Shell/).
/// </summary>
public partial class MainWindow : FluentWindow
{
    private readonly MainViewModel _vm;
    private readonly AppSettings _settings;
    private readonly DocumentViewParts _parts;
    private readonly Func<HomeView> _homeFactory;
    private readonly Dictionary<object, FrameworkElement> _views = [];
    private readonly List<RibbonItem> _gestureItems;
    private readonly RibbonBar _ribbon;
    private readonly ShellLayout _layout;
    private readonly GlobalSearchBox? _search;
    private readonly List<(ISidebarItemProvider Item, Button Button)> _sidebar = [];
    private DocumentViewModel? _contextDoc;

    public MainWindow(
        MainViewModel vm,
        AppSettings settings,
        RecentFiles recent,
        IEnumerable<IProcessImporter> importers,
        IEnumerable<IRibbonContributor> ribbon,
        IEnumerable<INavigatorProvider> navigators,
        IEnumerable<IEditorTabProvider> editorTabs,
        IEnumerable<IBottomPanelProvider> bottomPanels,
        IEnumerable<IRightPanelProvider> rightPanels,
        IEnumerable<IStatusBarItemProvider> statusItems,
        IEnumerable<IRibbonContextContributor> contextTabs,
        IEnumerable<ISidebarItemProvider> sidebarItems,
        ShellLayout layout,
        RibbonRegistry registry,
        IServiceProvider services)
    {
        _layout = layout;
        _vm = vm;
        _settings = settings;
        InitializeComponent();
        DataContext = vm;

        var importerList = importers.ToList();
        _homeFactory = () => new HomeView(vm, recent, importerList);
        _parts = new DocumentViewParts(
            navigators.Last(),
            ProviderSet.Resolve(editorTabs, p => p.Id, p => p.Order),
            ProviderSet.Resolve(bottomPanels, p => p.Id, p => p.Order),
            ProviderSet.Resolve(rightPanels, p => p.Id, p => p.Order),
            layout);
        RightToggle.Visibility = _parts.RightPanels.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

        // Лента (обычные и контекстные вкладки) и горячие клавиши
        var contributors = ribbon.ToList();
        var contexts = RibbonModel.ContextTabs(contextTabs);
        var tabs = RibbonModel.Build(contributors, contexts);
        var contextModels = RibbonModel.BuildContext(contributors, contexts);
        _ribbon = new RibbonBar(tabs, contextModels);
        RibbonHost.Content = _ribbon;
        registry.Register(RibbonModel.AllItems(tabs.SelectMany(t => t.Groups).Concat(contextModels.SelectMany(t => t.Groups))));
        _gestureItems = RibbonModel.WithGestures(tabs.SelectMany(t => t.Groups).Concat(contextModels.SelectMany(t => t.Groups)))
            .GroupBy(i => (i.Gesture!.Key, i.Gesture.Modifiers)).Select(g => g.First()).ToList();
        foreach (var item in _gestureItems)
            InputBindings.Add(new KeyBinding(item.Command, item.Gesture!));
        InputBindings.Add(new KeyBinding(new ShellCommand(() => { if (vm.SelectedTab is { } t) vm.CloseTab(t); }, () => vm.SelectedTab is not null),
            new KeyGesture(Key.F4, ModifierKeys.Control)));

        BuildStatusBar(statusItems);

        // Строка вкладок: «Компоновка ▾» и поиск по справочникам (Ctrl+K). Первый запуск — «Стандартная» (как в макете).
        if (!settings.Extra.ContainsKey(ShellLayout.SettingsKey)) layout.Apply(LayoutPreset.Standard);
        UpdateLayoutButton();
        if (services.GetService(typeof(GlobalSearchModel)) is GlobalSearchModel searchModel)
        {
            _search = new GlobalSearchBox(searchModel, vm);
            SearchHost.Content = _search;
            if (services.GetService(typeof(GlobalSearchService)) is GlobalSearchService searchService) searchService.OpenHandler = _search.Open;
        }

        // Боковая панель
        BuildSidebar(sidebarItems);
        layout.Changed += (_, _) => UpdateSidebar();

        // Размер окна из настроек
        Width = Math.Max(MinWidth, settings.Layout.Width);
        Height = Math.Max(MinHeight, settings.Layout.Height);
        if (settings.Layout.Maximized) WindowState = WindowState.Maximized;

        vm.PropertyChanged += OnVmPropertyChanged;
        vm.ActiveDocumentChanged += (_, _) => { BindContext(); UpdateSidebar(); };
        BindContext();
        vm.Tabs.CollectionChanged += OnTabsChanged;
        ShowTab(vm.SelectedTab);
        PreviewKeyDown += OnPreviewKeyDown;
        Closing += OnClosing;
    }

    // ── Вкладки ──

    private void OnVmPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.SelectedTab)) ShowTab(_vm.SelectedTab);
    }

    private void ShowTab(object? tab)
    {
        if (tab is null) { ContentHost.Content = null; return; }
        if (!_views.TryGetValue(tab, out var view))
        {
            view = tab switch
            {
                HomeViewModel => _homeFactory(),
                DocumentViewModel d => new DocumentView(d, _vm, _parts),
                ToolTabViewModel t => t.Content,
                _ => new TextBlock { Text = tab.ToString() },
            };
            _views[tab] = view;
        }
        ContentHost.Content = view;
        DocTabs.ScrollIntoView(tab);
    }

    private void OnTabsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.OldItems is null) return;
        foreach (var old in e.OldItems)
            if (old is not HomeViewModel && _views.Remove(old, out var view) && view is IDisposable d)
                d.Dispose();
    }

    private void CloseTab_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: { } tab }) _vm.CloseTab(tab);
        e.Handled = true;
    }

    private void Plus_Click(object sender, RoutedEventArgs e) => _vm.ShowHome();

    // ── Контекстная вкладка ленты ──

    /// <summary>Лента окна (для проверок).</summary>
    internal RibbonBar Ribbon => _ribbon;

    /// <summary>Поле поиска Ctrl+K (null — справочники не подключены).</summary>
    internal GlobalSearchBox? SearchBox => _search;

    /// <summary>Окно сейчас показывает этот документ.</summary>
    internal bool ShowsDocument(DocumentViewModel doc) => ReferenceEquals(_vm.ActiveDocument, doc);

    private void BindContext()
    {
        if (_contextDoc is not null) _contextDoc.PropertyChanged -= OnContextDocChanged;
        _contextDoc = _vm.ActiveDocument;
        if (_contextDoc is not null) _contextDoc.PropertyChanged += OnContextDocChanged;
        _ribbon.SetContext(_contextDoc?.SelectedObject);
    }

    private void OnContextDocChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(DocumentViewModel.SelectedObject)) _ribbon.SetContext(_contextDoc?.SelectedObject);
    }

    // ── Компоновка ──

    private void UpdateLayoutButton() => LayoutButton.Content = ShellLayout.Title(_layout.Preset) + " ▾";

    private void LayoutButton_Click(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu { PlacementTarget = LayoutButton, Placement = PlacementMode.Bottom };
        foreach (var preset in ShellLayout.All)
        {
            var item = new System.Windows.Controls.MenuItem
            {
                Header = ShellLayout.Title(preset),
                IsCheckable = true,
                IsChecked = preset == _layout.Preset,
            };
            Hint.SetKey(item, preset switch
            {
                LayoutPreset.WideEditor => "layout.wideEditor",
                LayoutPreset.Review => "layout.review",
                _ => "layout.standard",
            });
            item.Click += (_, _) => { _layout.Apply(preset); UpdateLayoutButton(); };
            menu.Items.Add(item);
        }
        menu.IsOpen = true;
    }

    // ── Боковая панель ──

    private void BuildSidebar(IEnumerable<ISidebarItemProvider> items)
    {
        foreach (var item in ProviderSet.Resolve(items, p => p.Id, p => p.Order))
        {
            var button = new Button
            {
                Style = (Style)FindResource("ZsIconButton"),
                Width = 34,
                Height = 34,
                Margin = new Thickness(0, 0, 0, 4),
                Content = new SymbolIcon { Symbol = item.Icon, FontSize = 18 },
                HorizontalAlignment = HorizontalAlignment.Center,
            };
            if (UiHints.Get(item.Id) is not null) Hint.SetKey(button, item.Id);
            else button.ToolTip = item.Title;   // раздел стороннего модуля без текста в hints.ru.json
            System.Windows.Automation.AutomationProperties.SetName(button, item.Title);
            System.Windows.Automation.AutomationProperties.SetAutomationId(button, item.Id);
            var provider = item;
            button.Click += (_, _) => provider.Activate(_vm);
            DockPanel.SetDock(button, item.Order >= 100 ? Dock.Bottom : Dock.Top);
            Sidebar.Children.Add(button);
            _sidebar.Add((item, button));
        }
        UpdateSidebar();
    }

    /// <summary>Подсветить «Дерево ТП», пока дерево открыто у документа.</summary>
    private void UpdateSidebar()
    {
        foreach (var (item, button) in _sidebar)
        {
            var on = item.Id == "sidebar.tree" && _vm.ActiveDocument is not null && _layout.NavigatorVisible;
            if (on)
            {
                button.SetResourceReference(BackgroundProperty, "Zs.Selection");
                button.SetResourceReference(ForegroundProperty, "Zs.Accent");
            }
            else
            {
                button.Background = System.Windows.Media.Brushes.Transparent;
                button.SetResourceReference(ForegroundProperty, "Zs.TextSecondary");
            }
        }
    }

    // ── Строка состояния ──

    private void BuildStatusBar(IEnumerable<IStatusBarItemProvider> providers)
    {
        var path = new TextBlock { Style = (Style)FindResource("ZsStatusText"), MaxWidth = 700 };
        path.SetBinding(TextBlock.TextProperty, new Binding("ActiveDocument.ToolTip") { FallbackValue = "Готово", TargetNullValue = "Готово" });
        AddStatus(path);

        var ro = new StackPanel { Orientation = Orientation.Horizontal };
        ro.Children.Add(new SymbolIcon { Symbol = SymbolRegular.LockClosed16, FontSize = 14, Margin = new Thickness(0, 0, 6, 0) }
            .Themed(SymbolIcon.ForegroundProperty, "Zs.Warning"));
        ro.Children.Add(new TextBlock { Text = "Только чтение", Style = (Style)FindResource("ZsStatusText") }
            .Themed(TextBlock.ForegroundProperty, "Zs.Warning"));
        ro.SetBinding(VisibilityProperty, new Binding("ActiveDocument.IsReadOnly") { Converter = (IValueConverter)FindResource("BoolToVis"), FallbackValue = Visibility.Collapsed });
        AddStatus(ro, divider: true);

        foreach (var p in ProviderSet.Resolve(providers, p => p.Id, p => p.Order))
            AddStatus(p.Create(_vm), divider: true);
    }

    private void AddStatus(FrameworkElement element, bool divider = false)
    {
        if (divider && StatusItems.Children.Count > 0)
        {
            var line = new System.Windows.Shapes.Rectangle { Width = 1, Margin = new Thickness(12, 7, 12, 7) }
                .Themed(System.Windows.Shapes.Shape.FillProperty, "Zs.Border");
            line.SetBinding(VisibilityProperty, new Binding(nameof(Visibility)) { Source = element });
            StatusItems.Children.Add(line);
        }
        element.VerticalAlignment = VerticalAlignment.Center;
        StatusItems.Children.Add(element);
    }

    // ── Клавиши ──

    /// <summary>
    /// Перед горячей клавишей окна поле ввода фиксирует введённое (иначе Ctrl+S сохранил бы старое значение).
    /// Ctrl+Z / Ctrl+Y в поле ввода отменяют правку документа, а не набор текста в поле.
    /// </summary>
    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (Keyboard.FocusedElement is not TextBoxBase box) return;
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        var item = _gestureItems.FirstOrDefault(i => i.Gesture!.Key == key && i.Gesture.Modifiers == Keyboard.Modifiers);
        if (item is null) return;
        if (box is TextBox tb) tb.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
        if (key is Key.Z or Key.Y && Keyboard.Modifiers == ModifierKeys.Control)
        {
            if (item.Command.CanExecute(null)) item.Command.Execute(null);
            e.Handled = true;
        }
    }

    // ── Выход ──

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (Keyboard.FocusedElement is TextBox tb) tb.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
        _settings.Layout.Maximized = WindowState == WindowState.Maximized;
        if (WindowState == WindowState.Normal)
        {
            _settings.Layout.Width = ActualWidth;
            _settings.Layout.Height = ActualHeight;
        }
        if (!_vm.ConfirmExit())
        {
            e.Cancel = true;
            return;
        }
        foreach (var v in _views.Values.OfType<IDisposable>()) v.Dispose();
    }
}
