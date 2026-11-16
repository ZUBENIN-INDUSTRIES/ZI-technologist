using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Shapes;
using Wpf.Ui.Controls;
using ZiTech.App.Shell;
using ZiTech.App.UI.Effects;
using ZiTech.App.UI.Hints;
using ZiTech.App.ViewModels;
using ZiTech.App.Views.Kompas;
using ZiTech.Core.Model;
using ZiTech.Kompas;
using Button = System.Windows.Controls.Button;
using Image = System.Windows.Controls.Image;
using TextBlock = System.Windows.Controls.TextBlock;

namespace ZiTech.App.Views.Sketches;

/// <summary>Вкладка «Эскиз» правой панели (Id <c>sketch.panel</c>, перед «Документацией»).</summary>
public sealed class SketchPanelProvider(ISketchPlatform platform, IKompasBridge kompas, DrawingLinks? links = null) : IRightPanelProvider
{
    public const string PanelId = "sketch.panel";
    public string Id => PanelId;
    public string Title => "Эскиз";
    public int Order => 5;

    public FrameworkElement Create(PanelContext context) => new SketchPanelView(context.Document, context.Shell, platform, kompas, links: links);
}

/// <summary>
/// Эскиз выбранного в дереве объекта: у операции — её эскизы, у перехода — эскизы его операции с подписью «эскиз операции»
/// (своих эскизов у перехода в модели нет), у прочих объектов — «Выберите операцию или переход». Превью — светлый лист A4 альбомный
/// (<see cref="SketchViewer"/>: колесо — масштаб, перетаскивание — сдвиг, «Вписать» — весь лист; щелчок по размеру — ссылка),
/// «N из M» и ◀ ▶, «Открыть» — вкладка «Эскизы», «Эскиз» — добавить из файла. Пусто — «Эскиза нет» с «Добавить эскиз» и «Из КОМПАС».
/// Следует за <see cref="DocumentViewModel.SelectedObject"/>, сама вкладка не пересоздаётся. Команды — <see cref="SketchesViewModel"/>.
/// </summary>
public sealed class SketchPanelView : Border, IDisposable
{
    /// <summary>Заголовок вкладки эскизов редактора — «Открыть» выбирает её.</summary>
    public const string SketchesTabTitle = "Эскизы";

    /// <summary>Подпись, когда у перехода показаны эскизы его операции.</summary>
    public const string OperationCaption = "эскиз операции";

    public const string NoTargetText = "Выберите операцию или переход";

    private readonly DocumentViewModel _doc;
    private readonly IShell _shell;
    private readonly ISketchPlatform _platform;
    private readonly IKompasBridge _kompas;
    private readonly Func<bool> _open;
    private readonly Action<Action>? _post;
    private readonly DrawingLinks? _links;
    private SketchViewer? _layer;
    private System.Windows.Controls.Primitives.ToggleButton? _pick;
    private TextBlock? _pickHint;
    private readonly TextBlock _title = new() { FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly TextBlock _card = new() { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
    private readonly TextBlock _caption = new() { Margin = new Thickness(12, 8, 12, 0), TextWrapping = TextWrapping.Wrap };
    private readonly FrameworkElement _head;
    private readonly TextBlock _noTarget;
    private readonly ContentControl _body = new() { Focusable = false };
    private TextBlock _counter = new();
    private Button? _prev, _next;
    private FrameworkElement? _filled, _empty;
    private SketchesViewModel? _vm;

    /// <param name="open">«Открыть»: показать эскиз в полном просмотре; null — вкладка «Эскизы» главного окна.</param>
    /// <param name="post">Отложенный вызов для модели эскизов (тесты — синхронно); null — диспетчер.</param>
    public SketchPanelView(DocumentViewModel doc, IShell shell, ISketchPlatform platform, IKompasBridge kompas,
        Func<bool>? open = null, Action<Action>? post = null, DrawingLinks? links = null)
    {
        _links = links;
        _doc = doc;
        _shell = shell;
        _platform = platform;
        _kompas = kompas;
        _open = open ?? (() => EditorTabSelector.SelectInMainWindow(SketchesTabTitle));
        _post = post;
        AutomationProperties.SetName(this, "Эскиз");

        // Заголовок: объект и номер карты эскизов
        var head = new DockPanel { Height = 40, Margin = new Thickness(12, 0, 12, 0), LastChildFill = true };
        var icon = new SymbolIcon { Symbol = SymbolRegular.Image24, FontSize = 16, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center }
            .Themed(Control.ForegroundProperty, "Zs.TextSecondary");
        DockPanel.SetDock(icon, Dock.Left);
        head.Children.Add(icon);
        _card.Themed(TextBlock.ForegroundProperty, "Zs.Muted");
        DockPanel.SetDock(_card, Dock.Right);
        head.Children.Add(_card);
        _title.Themed(TextBlock.ForegroundProperty, "Zs.Text");
        head.Children.Add(_title);
        _head = new Border { Child = head, BorderThickness = new Thickness(0, 0, 0, 1) }.Themed(BorderBrushProperty, "Zs.Border");
        _caption.Themed(TextBlock.ForegroundProperty, "Zs.Muted");
        AutomationProperties.SetName(_caption, "Подпись эскиза");

        _noTarget = new TextBlock { Text = NoTargetText, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(12, 16, 12, 12), HorizontalAlignment = HorizontalAlignment.Center }
            .Themed(TextBlock.ForegroundProperty, "Zs.Muted");

        // Без прокрутки: заголовок сверху, тело занимает остаток — лист сжимается, кнопки листания остаются видны.
        var root = new DockPanel { LastChildFill = true };
        foreach (var e in new FrameworkElement[] { _head, _caption, _noTarget }) { DockPanel.SetDock(e, Dock.Top); root.Children.Add(e); }
        root.Children.Add(_body);
        Child = root;

        _doc.PropertyChanged += OnDocPropertyChanged;
        _doc.Changed += OnDocChanged;
        Follow();
    }

    /// <summary>Модель эскизов показанной операции; null — выбран не операция и не переход.</summary>
    public SketchesViewModel? ViewModel => _vm;

    /// <summary>Операция, чьи эскизы показаны (у перехода — его операция).</summary>
    public Operation? ShownOperation => _vm?.Operation;

    /// <summary>Подпись под заголовком: <see cref="OperationCaption"/> у перехода, иначе пусто.</summary>
    public string Caption => _caption.Visibility == Visibility.Visible ? _caption.Text : "";

    /// <summary>Показано «Выберите операцию или переход».</summary>
    public bool IsNoTarget => _noTarget.Visibility == Visibility.Visible;

    /// <summary>Подпись «N из M» (пусто, если эскизов нет).</summary>
    public string Counter => _counter.Text;

    /// <summary>Просмотр эскиза со слоем «Размеры чертежа»; null — эскизов не показано.</summary>
    public SketchViewer? PickLayer => _layer;

    /// <summary>Переключатель «Размеры чертежа»; null — режима нет.</summary>
    public System.Windows.Controls.Primitives.ToggleButton? PickToggle => _pick;

    /// <summary>Кнопка «Вписать» (весь лист); null — эскизов не показано.</summary>
    public Button? FitButton { get; private set; }

    /// <summary>Показано приглашение «Эскиза нет».</summary>
    public bool IsEmptyState => _vm is not null && _empty?.Visibility == Visibility.Visible;

    /// <summary>Листать эскизы: −1 — предыдущий, +1 — следующий.</summary>
    public void Step(int delta)
    {
        if (_vm?.Selected is not { } cur) return;
        var i = _vm.Items.IndexOf(cur) + delta;
        if (i >= 0 && i < _vm.Items.Count) _vm.Selected = _vm.Items[i];
    }

    // ── Следование за выбором ──

    private void OnDocPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(DocumentViewModel.SelectedObject)) Follow();
    }

    private void OnDocChanged(object? sender, EventArgs e) => Follow();

    private void Follow()
    {
        var selected = _doc.SelectedObject;
        var (op, step) = selected switch
        {
            Operation o => (o, (Step?)null),
            Step s => (SketchesTab.ParentOperation(_doc.Process, s), s),
            _ => ((Operation?)null, (Step?)null),
        };
        if (op is not null && !_doc.Process.Operations().Contains(op)) op = null;

        if (!ReferenceEquals(op, _vm?.Operation))
        {
            DetachVm();
            if (op is not null)
            {
                _vm = new SketchesViewModel(_doc, op, _shell.Dialogs, _platform, _kompas, _shell.Log, _post, _links);
                _vm.PropertyChanged += OnVmChanged;
                _vm.Items.CollectionChanged += OnItemsChanged;
                _body.Content = BuildBody(_vm);
                Update();
                SyncLayer();
            }
        }

        var has = _vm is not null;
        _noTarget.Visibility = has ? Visibility.Collapsed : Visibility.Visible;
        _head.Visibility = _body.Visibility = has ? Visibility.Visible : Visibility.Collapsed;
        _caption.Visibility = step is not null && has ? Visibility.Visible : Visibility.Collapsed;
        if (!has || op is null) return;
        _title.Text = step is not null ? Label("Переход", step.Number) : Label("Операция", op.Number + " " + op.Name);
        _card.Text = "КЭ · " + op.Number;
        _caption.Text = OperationCaption + " " + op.Number;
    }

    private static string Label(string kind, string tail) => tail.Trim() is { Length: > 0 } t ? kind + " " + t : kind;

    private void DetachVm()
    {
        if (_vm is null) return;
        _vm.PropertyChanged -= OnVmChanged;
        _vm.Items.CollectionChanged -= OnItemsChanged;
        _vm.Dispose();
        _vm = null;
        _body.Content = null;
        _filled = _empty = null;
        _prev = _next = null;
        _layer = null;
        FitButton = null;
        _pick = null;
        _pickHint = null;
        _counter = new TextBlock();
    }

    private void OnVmChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (string.IsNullOrEmpty(e.PropertyName) || e.PropertyName == nameof(SketchesViewModel.Selected)) Update();
        if (string.IsNullOrEmpty(e.PropertyName) || e.PropertyName is nameof(SketchesViewModel.Selected) or nameof(SketchesViewModel.Preview)
            or nameof(SketchesViewModel.Vector)
            or nameof(SketchesViewModel.PickDimensions) or nameof(SketchesViewModel.HasDrawingSource) or nameof(SketchesViewModel.PickHint))
            SyncLayer();
    }

    private void SyncLayer()
    {
        if (_vm is null || _layer is null) return;
        _layer.Show(_vm.Selected?.Sketch, _vm.Preview, _vm.Vector);
        _layer.IsActive = _vm.PickDimensions && _vm.HasDrawingSource;
        if (_pick is not null) _pick.Visibility = _vm.HasDrawingSource ? Visibility.Visible : Visibility.Collapsed;
        if (_pickHint is not null)
        {
            _pickHint.Text = _vm.PickHint;
            _pickHint.Visibility = _pickHint.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    private void OnItemsChanged(object? sender, NotifyCollectionChangedEventArgs e) => Update();

    private void Update()
    {
        if (_vm is null || _filled is null || _empty is null) return;
        var count = _vm.Items.Count;
        var index = _vm.Selected is { } s ? _vm.Items.IndexOf(s) : -1;
        _filled.Visibility = count > 0 ? Visibility.Visible : Visibility.Collapsed;
        _empty.Visibility = count > 0 ? Visibility.Collapsed : Visibility.Visible;
        _counter.Text = count > 0 ? $"{index + 1} из {count}" : "";
        if (_prev is not null) _prev.IsEnabled = index > 0;
        if (_next is not null) _next.IsEnabled = index >= 0 && index < count - 1;
    }

    // ── Тело: лист с листанием или приглашение ──

    private FrameworkElement BuildBody(SketchesViewModel vm)
    {
        // Эскиз есть: лист и листание
        _layer = new SketchViewer();
        AutomationProperties.SetName(_layer, "Превью эскиза");
        _layer.Picked += (sketch, id) => _ = vm.PickAsync(sketch, id);
        // Эскиз — светлый лист на любой теме, как в карте.
        var sheet = new Border { Child = _layer, Background = Brushes.White, CornerRadius = new CornerRadius(4), Padding = new Thickness(4), BorderThickness = new Thickness(1),
                                 HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top }
            .Themed(BorderBrushProperty, "Zs.Border");

        _prev = IconButton(SymbolRegular.ChevronLeft16, "operation.sketch.prev", "Предыдущий эскиз", () => Step(-1));
        _next = IconButton(SymbolRegular.ChevronRight16, "operation.sketch.next", "Следующий эскиз", () => Step(1));
        _counter = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 4, 0) };
        _counter.Themed(TextBlock.ForegroundProperty, "Zs.TextSecondary");
        AutomationProperties.SetAutomationId(_counter, "operation.sketch.counter");
        var foot = new DockPanel { Margin = new Thickness(12, 0, 12, 12), LastChildFill = false };
        foreach (var e in new FrameworkElement[] { _prev, _counter, _next }) { DockPanel.SetDock(e, Dock.Left); foot.Children.Add(e); }
        if (vm.Links is not null)
        {
            _pick = new System.Windows.Controls.Primitives.ToggleButton
            {
                Content = new SymbolIcon { Symbol = SymbolRegular.Ruler16, FontSize = 16 }, Width = 28, Height = 28, Padding = new Thickness(0),
                Margin = new Thickness(8, 0, 0, 0),
            };
            Hint.SetKey(_pick, "operation.sketch.pickDimensions");
            AutomationProperties.SetName(_pick, "Размеры чертежа");
            _pick.SetBinding(System.Windows.Controls.Primitives.ToggleButton.IsCheckedProperty,
                new Binding(nameof(SketchesViewModel.PickDimensions)) { Source = vm, Mode = BindingMode.TwoWay });
            DockPanel.SetDock(_pick, Dock.Left);
            foot.Children.Add(_pick);
        }
        var viewer = _layer;
        var fit = IconButton(SymbolRegular.ZoomFit16, "operation.sketch.fit", "Вписать", () => viewer.Fit());
        fit.Margin = new Thickness(4, 0, 0, 0);
        DockPanel.SetDock(fit, Dock.Left);
        foot.Children.Add(fit);
        FitButton = fit;
        var add = TextButton(SymbolRegular.Add16, "Эскиз", "operation.sketch.add", vm.AddFileCommand);
        var openButton = TextButton(SymbolRegular.Open16, "Открыть", "operation.sketch.open", null);
        openButton.ToolTip = "Открыть на вкладке «Эскизы»";
        openButton.Click += (_, _) => _open();
        foreach (var e in new FrameworkElement[] { add, openButton }) { DockPanel.SetDock(e, Dock.Right); foot.Children.Add(e); }
        openButton.Margin = new Thickness(0, 0, 8, 0);
        var filled = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(foot, Dock.Bottom);
        filled.Children.Add(foot);
        _pickHint = new TextBlock { Margin = new Thickness(12, 0, 12, 4), TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed }
            .Themed(TextBlock.ForegroundProperty, "Zs.Accent");
        DockPanel.SetDock(_pickHint, Dock.Bottom);
        filled.Children.Add(_pickHint);
        filled.Children.Add(FitSheet(sheet));
        _filled = filled;

        // Эскиза нет: приглашение
        var frame = new Rectangle { StrokeThickness = 1, StrokeDashArray = [4, 3], RadiusX = 8, RadiusY = 8 };
        frame.SetResourceReference(Shape.StrokeProperty, "Zs.Border");
        var invite = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
        invite.Children.Add(new TextBlock { Text = "Эскиза нет", HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 12) }
            .Themed(TextBlock.ForegroundProperty, "Zs.Muted"));
        var buttons = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center };
        var addFirst = TextButton(SymbolRegular.Add16, "Добавить эскиз", "operation.sketch.add", vm.AddFileCommand);
        addFirst.Margin = new Thickness(0, 0, 8, 0);
        buttons.Children.Add(addFirst);
        var fromKompas = TextButton(SymbolRegular.Link16, "Из КОМПАС", "operation.sketch.kompas", vm.AddKompasCommand);
        fromKompas.SetBinding(ToolTipProperty, new Binding(nameof(SketchesViewModel.KompasToolTip)) { Source = vm });
        ToolTipService.SetShowOnDisabled(fromKompas, true);
        buttons.Children.Add(fromKompas);
        invite.Children.Add(buttons);
        var emptyBox = new Grid { MinHeight = 96, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top };
        emptyBox.Children.Add(frame);
        emptyBox.Children.Add(invite);
        var sub = new TextBlock { Text = $"Эскиз попадёт в карту эскизов (КЭ) операции {vm.Operation.Number}.", TextWrapping = TextWrapping.Wrap, Margin = new Thickness(12, 0, 12, 12) }
            .Themed(TextBlock.ForegroundProperty, "Zs.Muted");
        var empty = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(sub, Dock.Bottom);
        empty.Children.Add(sub);
        empty.Children.Add(FitSheet(emptyBox));
        _empty = empty;

        var body = new Grid();
        body.Children.Add(_filled);
        body.Children.Add(_empty);
        return body;
    }

    /// <summary>
    /// Лист A4 альбомный (297 × 210) в оставшемся месте: по ширине панели, а если по высоте не помещается — меньше,
    /// чтобы кнопки под листом не уходили под прокрутку.
    /// </summary>
    private static FrameworkElement FitSheet(FrameworkElement sheet)
    {
        var host = new Grid { Margin = new Thickness(12), ClipToBounds = true };
        host.Children.Add(sheet);
        host.SizeChanged += (_, a) =>
        {
            var width = Math.Max(0, Math.Min(a.NewSize.Width, a.NewSize.Height * 297 / 210));
            sheet.Width = Math.Round(width);
            sheet.Height = Math.Max(sheet.MinHeight, Math.Round(width * 210 / 297));
        };
        return host;
    }

    private static Button IconButton(SymbolRegular symbol, string key, string name, Action click)
    {
        var b = new Button { Content = new SymbolIcon { Symbol = symbol, FontSize = 16 }, Width = 28, Height = 28, Padding = new Thickness(0) };
        if (Application.Current?.TryFindResource("ZsIconButton") is Style style) b.Style = style;
        Hint.SetKey(b, key);
        AutomationProperties.SetName(b, name);
        b.Click += (_, _) => click();
        return b;
    }

    private static Button TextButton(SymbolRegular symbol, string text, string key, System.Windows.Input.ICommand? command)
    {
        var line = new StackPanel { Orientation = Orientation.Horizontal };
        line.Children.Add(new SymbolIcon { Symbol = symbol, FontSize = 14, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center });
        line.Children.Add(new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center });
        var b = new Button { Content = line, Padding = new Thickness(10, 4, 12, 4), Command = command };
        Hint.SetKey(b, key);
        AutomationProperties.SetName(b, text);
        return b;
    }

    public void Dispose()
    {
        _doc.PropertyChanged -= OnDocPropertyChanged;
        _doc.Changed -= OnDocChanged;
        DetachVm();
    }
}
