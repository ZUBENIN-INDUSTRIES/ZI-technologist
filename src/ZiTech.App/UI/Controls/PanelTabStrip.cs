using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using ZiTech.App.UI.Hints;

namespace ZiTech.App.UI.Controls;

/// <summary>
/// Строка вкладок-«пилюль» (<c>ZsPanelTabs</c>): всегда одна строка. Вкладки, которым не хватило места, уходят в
/// кнопку «Ещё ▾» в конце строки (меню с их заголовками). Видна всегда начальная часть списка в прежнем порядке —
/// выбор вкладки ничего не переставляет; выбранная из меню вкладка показана на самой кнопке «Ещё».
/// </summary>
public sealed class PanelTabStrip : Panel
{
    public const string MoreText = "Ещё";

    /// <summary>Зазор между вкладками.</summary>
    public static readonly DependencyProperty SpacingProperty = DependencyProperty.Register(
        nameof(Spacing), typeof(double), typeof(PanelTabStrip), new FrameworkPropertyMetadata(2.0, FrameworkPropertyMetadataOptions.AffectsMeasure));

    /// <summary>Стиль кнопки «Ещё ▾».</summary>
    public static readonly DependencyProperty MoreButtonStyleProperty = DependencyProperty.Register(
        nameof(MoreButtonStyle), typeof(Style), typeof(PanelTabStrip), new PropertyMetadata(null, (d, e) => ((PanelTabStrip)d)._more.Style = (Style?)e.NewValue));

    /// <summary>
    /// Присоединённое к <see cref="TabControl"/>: сколько первых вкладок показывать в строке; остальные — в «Ещё ▾»,
    /// даже если место есть. 0 — по ширине.
    /// </summary>
    public static readonly DependencyProperty VisibleLimitProperty = DependencyProperty.RegisterAttached(
        "VisibleLimit", typeof(int), typeof(PanelTabStrip),
        new PropertyMetadata(0, (d, _) => (d as UIElement)?.InvalidateMeasure()));

    public static int GetVisibleLimit(DependencyObject d) => (int)d.GetValue(VisibleLimitProperty);
    public static void SetVisibleLimit(DependencyObject d, int value) => d.SetValue(VisibleLimitProperty, value);

    private static readonly DependencyPropertyKey IsOverflowKey = DependencyProperty.RegisterAttachedReadOnly(
        "IsOverflow", typeof(bool), typeof(PanelTabStrip), new PropertyMetadata(false));

    /// <summary>Вкладка не поместилась в строку и доступна из меню «Ещё».</summary>
    public static readonly DependencyProperty IsOverflowProperty = IsOverflowKey.DependencyProperty;

    private static readonly DependencyPropertyKey HoldsSelectionKey = DependencyProperty.RegisterAttachedReadOnly(
        "HoldsSelection", typeof(bool), typeof(PanelTabStrip), new PropertyMetadata(false));

    /// <summary>На кнопке «Ещё»: выбрана вкладка из меню (кнопка показывает её заголовок как выбранную).</summary>
    public static readonly DependencyProperty HoldsSelectionProperty = HoldsSelectionKey.DependencyProperty;

    public static bool GetIsOverflow(DependencyObject d) => (bool)d.GetValue(IsOverflowProperty);
    public static bool GetHoldsSelection(DependencyObject d) => (bool)d.GetValue(HoldsSelectionProperty);

    private readonly Button _more;
    private readonly TextBlock _moreText = new() { Text = MoreText, VerticalAlignment = VerticalAlignment.Center };
    private int _shown;

    public PanelTabStrip()
    {
        var chevron = new Wpf.Ui.Controls.SymbolIcon { Symbol = Wpf.Ui.Controls.SymbolRegular.ChevronDown16, FontSize = 12, Margin = new Thickness(4, 1, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        // Иконка и текст — цветом кнопки (он меняется стилем: наведение, выбранная вкладка из меню).
        chevron.SetBinding(Wpf.Ui.Controls.IconElement.ForegroundProperty, new System.Windows.Data.Binding(nameof(Control.Foreground))
        { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.FindAncestor, typeof(Button), 1) });
        _more = new Button
        {
            Content = new StackPanel { Orientation = Orientation.Horizontal, Children = { _moreText, chevron } },
            Visibility = Visibility.Collapsed,
        };
        Hint.SetKey(_more, "tabs.more");
        AutomationProperties.SetName(_more, MoreText);
        _more.Click += (_, _) => OpenMenu();
        AddVisualChild(_more);
        AddHandler(Selector.SelectedEvent, new RoutedEventHandler((_, _) => InvalidateMeasure()));
    }

    public double Spacing
    {
        get => (double)GetValue(SpacingProperty);
        set => SetValue(SpacingProperty, value);
    }

    public Style? MoreButtonStyle
    {
        get => (Style?)GetValue(MoreButtonStyleProperty);
        set => SetValue(MoreButtonStyleProperty, value);
    }

    /// <summary>Кнопка «Ещё ▾» (для тестов и UI Automation).</summary>
    public ButtonBase MoreButton => _more;

    protected override int VisualChildrenCount => base.VisualChildrenCount + 1;

    protected override Visual GetVisualChild(int index) =>
        index == base.VisualChildrenCount ? _more : base.GetVisualChild(index);

    protected override Size MeasureOverride(Size available)
    {
        var children = InternalChildren;
        var n = children.Count;
        var any = new Size(double.PositiveInfinity, available.Height);
        var widths = new double[n];
        double height = 0;
        for (var i = 0; i < n; i++)
        {
            children[i].Measure(any);
            widths[i] = children[i].DesiredSize.Width;
            height = Math.Max(height, children[i].DesiredSize.Height);
        }
        var all = widths.Sum() + Spacing * Math.Max(0, n - 1);
        var limit = Owner() is { } owner ? GetVisibleLimit(owner) : 0;
        var limited = limit > 0 && n > limit;
        if (!limited && (all <= available.Width + 0.5 || n == 0))
        {
            _shown = n;
            SetMore(visible: false, selected: null);
            return new Size(all, height);
        }

        SetMore(visible: true, selected: null);
        var cap = limited ? limit : n;
        var shown = Math.Min(Fit(widths, available.Width), cap);
        var selected = SelectedIndex(children);
        if (selected >= shown)
        {
            // Выбранная вкладка в меню — её заголовок на кнопке; строка остаётся началом списка.
            SetMore(visible: true, selected: (TabItem)children[selected]);
            shown = Math.Min(selected, Math.Min(Fit(widths, available.Width), cap));
        }
        _shown = shown;
        height = Math.Max(height, _more.DesiredSize.Height);
        var used = widths.Take(shown).Sum() + Spacing * shown + _more.DesiredSize.Width;
        return new Size(Math.Min(used, available.Width), height);
    }

    protected override Size ArrangeOverride(Size final)
    {
        var children = InternalChildren;
        double x = 0;
        for (var i = 0; i < children.Count; i++)
        {
            var c = children[i];
            if (i < _shown)
            {
                c.Arrange(new Rect(x, 0, c.DesiredSize.Width, final.Height));
                x += c.DesiredSize.Width + Spacing;
                c.ClearValue(IsOverflowKey);
            }
            else
            {
                c.Arrange(new Rect(0, 0, 0, 0));
                c.SetValue(IsOverflowKey, true);
            }
        }
        if (_more.Visibility == Visibility.Visible)
            _more.Arrange(new Rect(x, 0, _more.DesiredSize.Width, final.Height));
        return final;
    }

    /// <summary>Ближайший <see cref="TabControl"/> выше по визуальному дереву — у него задан предел вкладок.</summary>
    private TabControl? Owner()
    {
        for (DependencyObject? d = this; d is not null; d = VisualTreeHelper.GetParent(d))
            if (d is TabControl t) return t;
        return null;
    }

    /// <summary>Сколько первых вкладок помещается рядом с кнопкой «Ещё».</summary>
    private int Fit(double[] widths, double available)
    {
        var room = available - _more.DesiredSize.Width - Spacing;
        var shown = 0;
        double x = 0;
        while (shown < widths.Length && x + widths[shown] <= room + 0.5)
        {
            x += widths[shown] + Spacing;
            shown++;
        }
        return shown;
    }

    private static int SelectedIndex(UIElementCollection children)
    {
        for (var i = 0; i < children.Count; i++)
            if (children[i] is TabItem { IsSelected: true }) return i;
        return -1;
    }

    private void SetMore(bool visible, TabItem? selected)
    {
        var visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        if (_more.Visibility != visibility) _more.Visibility = visibility;
        var text = selected is null ? MoreText : HeaderText(selected);
        if (_moreText.Text != text) _moreText.Text = text;
        if (selected is null) _more.ClearValue(HoldsSelectionKey);
        else _more.SetValue(HoldsSelectionKey, true);
        _more.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
    }

    private void OpenMenu()
    {
        var menu = new ContextMenu { PlacementTarget = _more, Placement = PlacementMode.Bottom };
        var children = InternalChildren;
        for (var i = _shown; i < children.Count; i++)
        {
            if (children[i] is not TabItem tab || tab.Visibility != Visibility.Visible) continue;
            var item = new MenuItem { Header = HeaderText(tab), IsChecked = tab.IsSelected };
            item.Click += (_, _) => tab.IsSelected = true;
            menu.Items.Add(item);
        }
        _more.ContextMenu = menu;
        menu.IsOpen = true;
    }

    private static string HeaderText(TabItem tab) => tab.Header switch
    {
        string s => s,
        TextBlock t => t.Text,
        _ => AutomationProperties.GetName(tab) is { Length: > 0 } name ? name : tab.Header?.ToString() ?? "",
    };
}
