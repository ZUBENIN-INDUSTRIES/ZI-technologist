using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Threading;
using Wpf.Ui.Controls;
using ZiTech.App.UI.Controls;
using ZiTech.App.UI.Effects;
using ZiTech.App.UI.Hints;
using ZiTech.App.ViewModels;
using ZiTech.App.Views.Navigator;
using ZiTech.Core.Model;
using ZiTech.Core.Ops;
using ZiTech.Core.Workflow;
using Button = System.Windows.Controls.Button;
using TextBlock = System.Windows.Controls.TextBlock;

namespace ZiTech.App.Views.Workflow;

/// <summary>
/// «Подсказочный маршрут» — тихая полоса над строкой состояния: восемь шагов разработки ТП с состоянием, «Сейчас: …» и «Дальше».
/// Видна при открытом документе и <see cref="MainViewModel.ShowWorkflowGuide"/>; пересчитывается через ~200 мс после правки.
/// Второстепенна: фон окна, шрифт на 1 меньше, без акцентной заливки. Клик по шагу или «Дальше» — <see cref="WorkflowNavigator"/>.
/// Новый пустой ТП один раз встречает курсором в обозначении детали — даже при спрятанной полосе.
/// </summary>
public sealed class WorkflowBar : Border
{
    public static readonly TimeSpan Delay = TimeSpan.FromMilliseconds(200);

    private readonly MainViewModel _shell;
    private readonly WorkflowNavigator _navigator;
    private readonly StackPanel _steps = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
    // Занимает весь остаток строки (выравнивание текста — вправо): обрезка по фактической ширине, а не по ширине прошлого замера.
    private readonly TextBlock _now = new() { TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center, TextAlignment = TextAlignment.Right, Margin = new Thickness(8, 0, 8, 0) };
    private readonly Run _nowText = new();
    private readonly FrameworkElement _labelBox, _nextBox, _close;
    private readonly List<(WorkflowStepState Step, bool Current, TextBlock Title)> _titles = [];
    private readonly DispatcherTimer _timer;
    private readonly HashSet<DocumentViewModel> _greeted = [];
    private DocumentViewModel? _doc;

    /// <summary>Сколько места «Сейчас» получает самое меньшее, если и одни значки шагов не помещаются.</summary>
    private const double NowMinWidth = 240;

    public WorkflowBar(MainViewModel shell, WorkflowNavigator navigator)
    {
        _shell = shell;
        _navigator = navigator;
        _timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = Delay };
        _timer.Tick += (_, _) => { _timer.Stop(); Refresh(); };

        Height = 32;
        BorderThickness = new Thickness(0, 1, 0, 0);
        Padding = new Thickness(12, 0, 4, 0);
        this.Themed(BackgroundProperty, "Zs.Window").Themed(BorderBrushProperty, "Zs.Border");
        SetBinding(TextElement.FontSizeProperty, new Binding(nameof(Window.FontSize))
        {
            RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, typeof(Window), 1),
            Converter = Required.SmallerFont,
            FallbackValue = Theme.FontSize - 1,
        });
        AutomationProperties.SetName(this, "Подсказочный маршрут");
        AutomationProperties.SetAutomationId(this, "workflow.bar");

        // Подпись и шаги — слева, крестик и «Дальше» — справа, «Сейчас» занимает остаток (DockPanel, последний ребёнок).
        var grid = new DockPanel { LastChildFill = true };

        // Подпись: явно «подсказки», а не часть дерева.
        var label = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        label.Children.Add(new SymbolIcon { Symbol = SymbolRegular.Lightbulb16, FontSize = 14, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center }
            .Themed(SymbolIcon.ForegroundProperty, "Zs.Muted"));
        label.Children.Add(new TextBlock { Text = "Подсказочный маршрут", VerticalAlignment = VerticalAlignment.Center }
            .Themed(TextBlock.ForegroundProperty, "Zs.Muted"));
        var labelBox = new Border { Child = label, BorderThickness = new Thickness(0, 0, 1, 0), Padding = new Thickness(0, 0, 8, 0), Margin = new Thickness(0, 6, 8, 6) }
            .Themed(BorderBrushProperty, "Zs.Border");
        DockPanel.SetDock(labelBox, Dock.Left);
        grid.Children.Add(labelBox);
        _labelBox = labelBox;

        DockPanel.SetDock(_steps, Dock.Left);
        grid.Children.Add(_steps);

        // «Сейчас: …» прижат вправо; длинный текст обрезается многоточием, а не налезает на «Дальше».
        var label2 = new Run("Сейчас: ");
        label2.SetResourceReference(TextElement.ForegroundProperty, "Zs.Muted");
        _now.Inlines.Add(label2);
        _now.Inlines.Add(_nowText);
        _now.Themed(TextBlock.ForegroundProperty, "Zs.Text");

        var next = new Button { Style = (Style)Application.Current.FindResource("ZsRibbonButton"), MinWidth = 0, Padding = new Thickness(8, 2, 8, 2), Height = 24 };
        var nextContent = new StackPanel { Orientation = Orientation.Horizontal };
        nextContent.Children.Add(new TextBlock { Text = "Дальше", VerticalAlignment = VerticalAlignment.Center });
        nextContent.Children.Add(new SymbolIcon { Symbol = SymbolRegular.ArrowRight16, FontSize = 12, Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
        next.Content = nextContent;
        Hint.SetKey(next, "workflow.next");
        AutomationProperties.SetAutomationId(next, "workflow.next");
        AutomationProperties.SetName(next, "Дальше");
        next.Click += (_, _) => Next();
        var nextBox = new Border { Child = next, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 0) }
            .Themed(BorderBrushProperty, "Zs.Border");
        NextButton = next;
        _nextBox = nextBox;


        var close = new Button
        {
            Style = (Style)Application.Current.FindResource("ZsIconButton"),
            Content = new SymbolIcon { Symbol = SymbolRegular.Dismiss16, FontSize = 14 },
            VerticalAlignment = VerticalAlignment.Center,
        };
        Hint.SetKey(close, "workflow.close");
        AutomationProperties.SetAutomationId(close, "workflow.close");
        AutomationProperties.SetName(close, "Скрыть подсказочный маршрут");
        close.Click += (_, _) => _shell.ShowWorkflowGuide = false;
        CloseButton = close;
        _close = close;
        DockPanel.SetDock(close, Dock.Right);
        grid.Children.Add(close);
        DockPanel.SetDock(nextBox, Dock.Right);
        grid.Children.Add(nextBox);
        grid.Children.Add(_now);

        Child = grid;
        SizeChanged += (_, _) => FitSteps();

        _shell.PropertyChanged += OnShellChanged;
        _shell.ActiveDocumentChanged += (_, _) => Bind();
        Bind();
    }

    /// <summary>Последнее посчитанное состояние маршрута; null — документа нет.</summary>
    internal WorkflowState? State { get; private set; }

    internal Button NextButton { get; }
    internal Button CloseButton { get; }

    /// <summary>Кнопки шагов в порядке маршрута.</summary>
    internal IReadOnlyList<Button> StepButtons { get; private set; } = [];

    /// <summary>«Дальше»: к текущему (первому неготовому) шагу; всё готово — к картам.</summary>
    public void Next()
    {
        if (_doc is null) return;
        _timer.Stop();
        Refresh();
        if (State is not { } s) return;
        var step = s.Current >= 0 ? s.Steps[s.Current] : s.Steps[^1];
        if (step.Kind == WorkflowStepKind.Steps && TryAddStep(_doc, step.Target)) return;
        _navigator.Navigate(_doc, step.Target);
    }

    /// <summary>
    /// Шаг «Переходы», цель — операция без переходов: та же команда, что у кнопки ленты «Переход» (<c>process.addStep</c>,
    /// <see cref="ProcessActions.Add"/>), и открыть «Текст перехода» нового перехода.
    /// </summary>
    private bool TryAddStep(DocumentViewModel doc, WorkflowTarget target)
    {
        if (target.NodeId is not { } id || doc.Process.Find(id) is not Operation op) return false;
        doc.SelectedObject = op;
        var actions = new ProcessActions(doc, _shell.Dialogs, new NodeClipboard());
        if (!actions.CanAdd(NodeKind.Step)) return false;
        actions.Add(NodeKind.Step);
        if (doc.SelectedObject is not Step added) return false;
        _navigator.Navigate(doc, new WorkflowTarget(added.Id, "step.text", null));
        return true;
    }

    private void OnShellChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MainViewModel.ShowWorkflowGuide) or nameof(MainViewModel.SelectedTab)) UpdateVisibility();
    }

    private void Bind()
    {
        if (_doc is not null) _doc.Changed -= OnDocChanged;
        _doc = _shell.ActiveDocument;
        if (_doc is not null) _doc.Changed += OnDocChanged;
        _timer.Stop();
        Refresh();
        UpdateVisibility();
        Greet();
    }

    private void UpdateVisibility() =>
        Visibility = _shell.ActiveDocument is not null && _shell.ShowWorkflowGuide ? Visibility.Visible : Visibility.Collapsed;

    private void OnDocChanged(object? sender, EventArgs e)
    {
        _timer.Stop();
        _timer.Start();
    }

    /// <summary>Пересчитать маршрут сейчас (без задержки).</summary>
    internal void Refresh()
    {
        State = _doc is null ? null : WorkflowGuide.Evaluate(_doc.Process);
        _steps.Children.Clear();
        var buttons = new List<Button>();
        _titles.Clear();
        if (State is { } s)
        {
            for (var i = 0; i < s.Steps.Count; i++)
            {
                if (i > 0)
                    _steps.Children.Add(new SymbolIcon { Symbol = SymbolRegular.ChevronRight12, FontSize = 10, Margin = new Thickness(2, 0, 2, 0), VerticalAlignment = VerticalAlignment.Center }
                        .Themed(SymbolIcon.ForegroundProperty, "Zs.Muted"));
                var b = StepButton(s.Steps[i], i == s.Current);
                buttons.Add(b);
                _steps.Children.Add(b.Parent as UIElement ?? b);
            }
            _nowText.Text = s.Now;
            _now.ToolTip = s.Now;
        }
        else _nowText.Text = "";
        StepButtons = buttons;
        FitSteps();
    }

    private Button StepButton(WorkflowStepState step, bool current)
    {
        var (symbol, color, status) = step.Status switch
        {
            WorkflowStatus.Done => (SymbolRegular.Checkmark16, "Zs.Success", "готово"),
            WorkflowStatus.Incomplete => (SymbolRegular.Warning16, "Zs.Warning", "неполно"),
            _ => (SymbolRegular.Circle16, "Zs.Muted", "не начато"),
        };
        var content = new StackPanel { Orientation = Orientation.Horizontal };
        content.Children.Add(new SymbolIcon { Symbol = symbol, FontSize = 12, Margin = new Thickness(0, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center }
            .Themed(SymbolIcon.ForegroundProperty, color));
        // На узком окне первый шаг подписан коротко — «Деталь».
        var title = new TextBlock { Text = step.Title, VerticalAlignment = VerticalAlignment.Center };
        content.Children.Add(title);
        _titles.Add((step, current, title));

        var b = new Button
        {
            Style = (Style)Application.Current.FindResource("ZsRibbonButton"),
            MinWidth = 0,
            Padding = new Thickness(6, 0, 6, 0),
            Height = 22,
            Content = content,
            Tag = step,
        };
        b.Themed(Control.ForegroundProperty, current ? "Zs.Text" : "Zs.TextSecondary");
        var key = "workflow.step." + step.Kind.ToString().ToLowerInvariant();
        Hint.SetKey(b, key);
        AutomationProperties.SetAutomationId(b, key);
        var why = step.Why is { Length: > 0 } w ? ": " + w : "";
        AutomationProperties.SetName(b, $"{step.Title} — {status}{why}");
        AutomationProperties.SetItemStatus(b, status);
        b.Click += (_, _) => { if (_doc is not null) _navigator.Navigate(_doc, step.Target); };

        // Текущий шаг — тонкая рамка и фон панели, без акцентной заливки.
        var frame = new Border { Child = b, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), VerticalAlignment = VerticalAlignment.Center };
        if (current) frame.Themed(BorderBrushProperty, "Zs.Border").Themed(BackgroundProperty, "Zs.Panel");
        else frame.BorderBrush = System.Windows.Media.Brushes.Transparent;
        return b;
    }

    /// <summary>
    /// Подписи шагов по ширине полосы: полностью; первый шаг — «Деталь» (1440×900); подписан только текущий; одни значки.
    /// Полное название и состояние шага всегда в подсказке и имени автоматизации.
    /// </summary>
    private void FitSteps()
    {
        if (_titles.Count == 0 || ActualWidth <= 0) return;
        // «Сейчас: …» важнее подписей шагов: место под него целиком, подписи шагов сокращаются раньше.
        var room = ActualWidth - Padding.Left - Padding.Right - Math.Max(NowMinWidth, NowWidth())
            - Outer(_labelBox) - Outer(_nextBox) - Outer(_close);
        // Ширина считается по тексту (FormattedText), а не повторным Measure: внутри SizeChanged вложенные элементы
        // ещё не помечены «к пересчёту» и отдали бы прежний размер.
        var mode = 0;
        for (; mode < 3; mode++)
            if (StepsWidth(mode) <= room) break;
        ApplyMode(mode);
        // Оценка по тексту не знает округления раскладки при масштабе 125%: после раскладки проверить, что «Сейчас» влезло,
        // и, если нет, сократить подписи шагов ещё на ступень.
        if (!_verifyQueued)
        {
            _verifyQueued = true;
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, VerifyNow);
        }
    }

    private int _mode;
    private bool _verifyQueued;

    private void ApplyMode(int mode)
    {
        _mode = mode;
        foreach (var (step, current, title) in _titles)
        {
            title.Text = mode >= 1 && step.Kind == WorkflowStepKind.Part ? "Деталь" : step.Title;
            title.Visibility = mode == 3 || (mode == 2 && !current) ? Visibility.Collapsed : Visibility.Visible;
        }
        CompactSteps = _titles.Any(t => t.Title.Visibility == Visibility.Collapsed);
    }

    private void VerifyNow()
    {
        _verifyQueued = false;
        if (_titles.Count == 0 || !IsVisible || _mode >= 3) return;
        UpdateLayout();
        var needed = NowWidth() - _now.Margin.Left - _now.Margin.Right - 2;
        if (_now.ActualWidth + 0.5 >= needed) return;
        ApplyMode(_mode + 1);
        _verifyQueued = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, VerifyNow);
    }

    /// <summary>Ширина «Сейчас: …» целиком с отступами.</summary>
    private double NowWidth() =>
        Text("Сейчас: " + _nowText.Text) + _now.Margin.Left + _now.Margin.Right + 2;

    private double Text(string text)
    {
        var face = new Typeface(TextElement.GetFontFamily(this), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
        return new FormattedText(text, System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, face,
            TextElement.GetFontSize(this), Brushes.Black, VisualTreeHelper.GetDpi(this).PixelsPerDip).WidthIncludingTrailingWhitespace;
    }

    /// <summary>Ширина шагов в режиме подписи: на шаг — отступы 12, значок 12+4, рамка 2; между шагами — шеврон 14.</summary>
    private double StepsWidth(int mode)
    {
        var width = (_titles.Count - 1) * 14.0;
        foreach (var (step, current, _) in _titles)
        {
            width += 30;
            if (mode == 3 || (mode == 2 && !current)) continue;
            var text = mode >= 1 && step.Kind == WorkflowStepKind.Part ? "Деталь" : step.Title;
            width += Text(text);
        }
        return width;
    }

    private static double Outer(FrameworkElement e)
    {
        if (e.DesiredSize.Width <= 0) e.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        return e.DesiredSize.Width;
    }

    /// <summary>Подписи части шагов скрыты — полоса узкая.</summary>
    internal bool CompactSteps { get; private set; }

    /// <summary>Новый пустой ТП: курсор в обозначение детали (один раз на документ).</summary>
    private void Greet()
    {
        if (_doc is not { } doc || State is not { } s || !_greeted.Add(doc)) return;
        if (s.Current != 0 || s.Steps[0].Status != WorkflowStatus.NotStarted || doc.IsReadOnly) return;
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            if (ReferenceEquals(_shell.ActiveDocument, doc)) _navigator.Navigate(doc, s.Steps[0].Target);
        });
    }
}
