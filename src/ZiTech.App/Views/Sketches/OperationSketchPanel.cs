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
using ZiTech.App.Views.Attributes;
using ZiTech.Core.Model;
using ZiTech.Kompas;
using Button = System.Windows.Controls.Button;
using Image = System.Windows.Controls.Image;
using TextBlock = System.Windows.Controls.TextBlock;

namespace ZiTech.App.Views.Sketches;

/// <summary>Панель «Эскиз операции» справа от карточки операции (вкладка «Карточка»).</summary>
public sealed class OperationSketchPanelProvider(ISketchPlatform platform, IKompasBridge kompas) : IAttributeSidePanel
{
    public bool AppliesTo(object target) => target is Operation;
    public FrameworkElement Create(EditorContext ctx) => new OperationSketchPanel(ctx, platform, kompas);
}

/// <summary>
/// «Эскиз операции»: превью выбранного эскиза (светлый лист A4 альбомный), «N из M» и ‹ ›, «Открыть» — вкладка «Эскизы»,
/// «+ Эскиз» — добавить из файла. Пусто — «Эскиза нет» с «Добавить эскиз» и «Из КОМПАС» (неактивна без КОМПАС).
/// Данные — те же <see cref="Operation.Sketches"/>, команды — <see cref="SketchesViewModel"/>. Ширина 340, у окна ≥1800 — 420.
/// </summary>
public sealed class OperationSketchPanel : Border
{
    /// <summary>Заголовок вкладки эскизов операции — «Открыть» выбирает её.</summary>
    public const string SketchesTabTitle = "Эскизы";

    private readonly SketchesViewModel _vm;
    private readonly Func<bool> _open;
    private readonly TextBlock _counter = new() { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 4, 0) };
    private readonly Button _prev, _next;
    private readonly FrameworkElement _filled, _empty;
    private Window? _window;

    public OperationSketchPanel(EditorContext ctx, ISketchPlatform platform, IKompasBridge kompas)
        : this(new SketchesViewModel(ctx.Document, (Operation)ctx.Target, ctx.Shell.Dialogs, platform, kompas, ctx.Shell.Log),
            () => EditorTabSelector.SelectInMainWindow(SketchesTabTitle))
    {
    }

    /// <param name="open">«Открыть»: показать эскиз в полном просмотре (вкладка «Эскизы»).</param>
    public OperationSketchPanel(SketchesViewModel vm, Func<bool> open)
    {
        _vm = vm;
        _open = open;
        DataContext = vm;
        Width = 340;
        BorderThickness = new Thickness(1);
        CornerRadius = new CornerRadius(12);
        this.Themed(BackgroundProperty, "Zs.Panel").Themed(BorderBrushProperty, "Zs.Border");
        AutomationProperties.SetName(this, "Эскиз операции");

        // Заголовок
        var head = new DockPanel { Height = 40, Margin = new Thickness(12, 0, 12, 0), LastChildFill = true };
        var icon = new SymbolIcon { Symbol = SymbolRegular.Image24, FontSize = 16, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center }
            .Themed(Control.ForegroundProperty, "Zs.TextSecondary");
        DockPanel.SetDock(icon, Dock.Left);
        head.Children.Add(icon);
        var card = new TextBlock { Text = "КЭ · " + vm.Operation.Number, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) }
            .Themed(TextBlock.ForegroundProperty, "Zs.Muted");
        DockPanel.SetDock(card, Dock.Right);
        head.Children.Add(card);
        head.Children.Add(new TextBlock { Text = "Эскиз операции", FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center }
            .Themed(TextBlock.ForegroundProperty, "Zs.Text"));
        var headBox = new Border { Child = head, BorderThickness = new Thickness(0, 0, 0, 1) }.Themed(BorderBrushProperty, "Zs.Border");

        // Эскиз есть: лист и листание
        var image = new Image { Stretch = Stretch.Uniform, SnapsToDevicePixels = true };
        image.SetBinding(Image.SourceProperty, new Binding(nameof(SketchesViewModel.Preview)));
        AutomationProperties.SetName(image, "Превью эскиза");
        // Эскиз — светлый лист на любой теме, как в карте.
        var sheet = new Border { Child = image, Background = Brushes.White, CornerRadius = new CornerRadius(4), Padding = new Thickness(4), Margin = new Thickness(12), BorderThickness = new Thickness(1) }
            .Themed(BorderBrushProperty, "Zs.Border");
        KeepSheetRatio(sheet);

        _prev = IconButton(SymbolRegular.ChevronLeft16, "operation.sketch.prev", "Предыдущий эскиз", () => Step(-1));
        _next = IconButton(SymbolRegular.ChevronRight16, "operation.sketch.next", "Следующий эскиз", () => Step(1));
        _counter.Themed(TextBlock.ForegroundProperty, "Zs.TextSecondary");
        AutomationProperties.SetAutomationId(_counter, "operation.sketch.counter");
        var foot = new DockPanel { Margin = new Thickness(12, 0, 12, 12), LastChildFill = false };
        foreach (var e in new FrameworkElement[] { _prev, _counter, _next }) { DockPanel.SetDock(e, Dock.Left); foot.Children.Add(e); }
        var add = TextButton(SymbolRegular.Add16, "Эскиз", "operation.sketch.add", vm.AddFileCommand);
        var openButton = TextButton(SymbolRegular.Open16, "Открыть", "operation.sketch.open", null);
        openButton.ToolTip = "Открыть на вкладке «Эскизы»";
        openButton.Click += (_, _) => _open();
        foreach (var e in new FrameworkElement[] { add, openButton }) { DockPanel.SetDock(e, Dock.Right); foot.Children.Add(e); }
        openButton.Margin = new Thickness(0, 0, 8, 0);
        var filled = new StackPanel();
        filled.Children.Add(sheet);
        filled.Children.Add(foot);
        _filled = filled;

        // Эскиза нет: приглашение
        var frame = new Rectangle { StrokeThickness = 1, StrokeDashArray = [4, 3], RadiusX = 8, RadiusY = 8 };
        frame.SetResourceReference(Shape.StrokeProperty, "Zs.Border");
        var invite = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
        invite.Children.Add(new TextBlock { Text = "Эскиза нет", HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 12) }
            .Themed(TextBlock.ForegroundProperty, "Zs.Muted"));
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
        var addFirst = TextButton(SymbolRegular.Add16, "Добавить эскиз", "operation.sketch.add", vm.AddFileCommand);
        addFirst.Margin = new Thickness(0, 0, 8, 0);
        buttons.Children.Add(addFirst);
        var fromKompas = TextButton(SymbolRegular.Link16, "Из КОМПАС", "operation.sketch.kompas", vm.AddKompasCommand);
        fromKompas.SetBinding(ToolTipProperty, new Binding(nameof(SketchesViewModel.KompasToolTip)));
        ToolTipService.SetShowOnDisabled(fromKompas, true);
        buttons.Children.Add(fromKompas);
        invite.Children.Add(buttons);
        var emptyBox = new Grid { Margin = new Thickness(12) };
        emptyBox.Children.Add(frame);
        emptyBox.Children.Add(invite);
        KeepSheetRatio(emptyBox);
        var sub = new TextBlock { Text = $"Эскиз попадёт в карту эскизов (КЭ) операции {vm.Operation.Number}.", TextWrapping = TextWrapping.Wrap, Margin = new Thickness(12, 0, 12, 12) }
            .Themed(TextBlock.ForegroundProperty, "Zs.Muted");
        var empty = new StackPanel();
        empty.Children.Add(emptyBox);
        empty.Children.Add(sub);
        _empty = empty;

        var root = new StackPanel();
        root.Children.Add(headBox);
        root.Children.Add(_filled);
        root.Children.Add(_empty);
        Child = root;

        vm.PropertyChanged += OnVmChanged;
        vm.Items.CollectionChanged += OnItemsChanged;
        Loaded += (_, _) => FollowWindow();
        Unloaded += (_, _) => { if (_window is not null) _window.SizeChanged -= OnWindowSize; _window = null; };
        Update();
    }

    public SketchesViewModel ViewModel => _vm;

    /// <summary>Подпись «N из M» (пусто, если эскизов нет).</summary>
    public string Counter => _counter.Text;

    /// <summary>Показано приглашение «Эскиза нет».</summary>
    public bool IsEmptyState => _empty.Visibility == Visibility.Visible;

    /// <summary>Листать эскизы: −1 — предыдущий, +1 — следующий.</summary>
    public void Step(int delta)
    {
        if (_vm.Selected is not { } cur) return;
        var i = _vm.Items.IndexOf(cur) + delta;
        if (i >= 0 && i < _vm.Items.Count) _vm.Selected = _vm.Items[i];
    }

    private void OnVmChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (string.IsNullOrEmpty(e.PropertyName) || e.PropertyName == nameof(SketchesViewModel.Selected)) Update();
    }

    private void OnItemsChanged(object? sender, NotifyCollectionChangedEventArgs e) => Update();

    private void Update()
    {
        var count = _vm.Items.Count;
        var index = _vm.Selected is { } s ? _vm.Items.IndexOf(s) : -1;
        _filled.Visibility = count > 0 ? Visibility.Visible : Visibility.Collapsed;
        _empty.Visibility = count > 0 ? Visibility.Collapsed : Visibility.Visible;
        _counter.Text = count > 0 ? $"{index + 1} из {count}" : "";
        _prev.IsEnabled = index > 0;
        _next.IsEnabled = index >= 0 && index < count - 1;
    }

    /// <summary>Широкое окно (≥1800) — панель 420, иначе 340.</summary>
    private void FollowWindow()
    {
        _window = Window.GetWindow(this);
        if (_window is null) return;
        _window.SizeChanged -= OnWindowSize;
        _window.SizeChanged += OnWindowSize;
        OnWindowSize(_window, null);
    }

    private void OnWindowSize(object? sender, SizeChangedEventArgs? e) =>
        Width = (_window?.ActualWidth ?? 0) >= 1800 ? 420 : 340;

    /// <summary>Высота по ширине — лист A4 альбомный (297 × 210).</summary>
    private static void KeepSheetRatio(FrameworkElement e) =>
        e.SizeChanged += (_, a) => { if (a.WidthChanged) e.Height = Math.Round(a.NewSize.Width * 210 / 297); };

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
}
