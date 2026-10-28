using System.Globalization;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using ZiTech.App.UI.Effects;

namespace ZiTech.App.UI.Hints;

/// <summary>Текст подсказки: заголовок, одна-две фразы, пример и единицы (для полей).</summary>
public sealed record HintText(string Title, string Body, string? Example = null, string? Unit = null);

/// <summary>То, что показано в подсказке сейчас: текст + клавиша + полное значение (если поле его обрезает).</summary>
public sealed record HintView(string Title, string Body, string? Example, string? Unit, string? Shortcut, string? FullValue);

/// <summary>Тексты подсказок из встроенного <c>hints.ru.json</c>: <c>{ "ключ": { "title", "body", "example", "unit" } }</c>.</summary>
public static class UiHints
{
    private const string ResourceName = "ZiTech.App.hints.ru.json";
    private static IReadOnlyDictionary<string, HintText>? _all;

    public static HintText? Get(string key) => All.TryGetValue(key, out var t) ? t : null;

    /// <summary>Все тексты (для проверки полноты).</summary>
    public static IReadOnlyDictionary<string, HintText> All => _all ??= Load();

    private static Dictionary<string, HintText> Load()
    {
        var result = new Dictionary<string, HintText>(StringComparer.Ordinal);
        using var stream = typeof(UiHints).Assembly.GetManifestResourceStream(ResourceName);
        if (stream is null) return result;
        using var doc = JsonDocument.Parse(stream, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip });
        foreach (var p in doc.RootElement.EnumerateObject())
        {
            string? S(string n) => p.Value.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
            result[p.Name] = new HintText(S("title") ?? "", S("body") ?? "", S("example"), S("unit"));
        }
        return result;
    }
}

/// <summary>
/// Подсказка по ключу: <c>Hint.Key="operation.code"</c>. Строит ToolTip (стиль <c>ZsHint</c>, показ через 0,4 с),
/// а также ставит AutomationId = ключ и имя = заголовок (если имя не задано) — G03.
/// У поля ввода подсказка показывает полное значение, когда оно не помещается.
/// </summary>
public static class Hint
{
    /// <summary>Задержка перед показом, мс.</summary>
    public const int DelayMs = 400;

    public static readonly DependencyProperty KeyProperty =
        DependencyProperty.RegisterAttached("Key", typeof(string), typeof(Hint), new PropertyMetadata(null, OnKeyChanged));

    /// <summary>Горячая клавиша кнопки текстом («Ctrl+S») — дописывается в подсказку.</summary>
    public static readonly DependencyProperty ShortcutProperty =
        DependencyProperty.RegisterAttached("Shortcut", typeof(string), typeof(Hint), new PropertyMetadata(null, OnShortcutChanged));

    private static readonly DependencyProperty OwnedProperty =
        DependencyProperty.RegisterAttached("Owned", typeof(bool), typeof(Hint), new PropertyMetadata(false));

    public static string? GetKey(DependencyObject o) => (string?)o.GetValue(KeyProperty);
    public static void SetKey(DependencyObject o, string? value) => o.SetValue(KeyProperty, value);
    public static string? GetShortcut(DependencyObject o) => (string?)o.GetValue(ShortcutProperty);
    public static void SetShortcut(DependencyObject o, string? value) => o.SetValue(ShortcutProperty, value);

    private static void OnShortcutChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is FrameworkElement fe && GetKey(fe) is not null) Refresh(fe);
    }

    private static void OnKeyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not FrameworkElement fe) return;
        var key = e.NewValue as string;
        if (string.IsNullOrWhiteSpace(key))
        {
            if ((bool)fe.GetValue(OwnedProperty)) { fe.ClearValue(FrameworkElement.ToolTipProperty); fe.SetValue(OwnedProperty, false); }
            return;
        }
        AutomationProperties.SetAutomationId(fe, key);
        var text = UiHints.Get(key);
        if (text is not null && text.Title.Length > 0 && string.IsNullOrEmpty(AutomationProperties.GetName(fe)))
            AutomationProperties.SetName(fe, text.Title);
        ToolTipService.SetInitialShowDelay(fe, DelayMs);
        ToolTipService.SetShowOnDisabled(fe, true);
        if (!(bool)fe.GetValue(OwnedProperty))
        {
            fe.SetValue(OwnedProperty, true);
            fe.ToolTipOpening += (_, _) => Refresh(fe);
        }
        Refresh(fe);
    }

    /// <summary>Что покажет подсказка сейчас; null — ключа нет или для него нет текста.</summary>
    public static HintView? Describe(DependencyObject o)
    {
        if (GetKey(o) is not { Length: > 0 } key || UiHints.Get(key) is not { } t) return null;
        return new HintView(t.Title, t.Body, t.Example, t.Unit, GetShortcut(o), o is FrameworkElement fe ? ClippedValue(fe) : null);
    }

    /// <summary>Пересобрать подсказку (вызывается при открытии: значение поля могло измениться).</summary>
    public static void Refresh(DependencyObject o)
    {
        if (o is not FrameworkElement fe || Describe(o) is not { } view) return;
        if (fe.ToolTip is not ToolTip tip)
        {
            tip = new ToolTip();
            if (EnsureStyle() is { } style) tip.Style = style;
            fe.ToolTip = tip;
        }
        tip.Content = Build(view);
    }

    private static Style? EnsureStyle()
    {
        var app = Application.Current;
        if (app is null) return null;
        if (app.TryFindResource("ZsHint") is Style s) return s;
        var asm = typeof(Hint).Assembly.GetName().Name;
        app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri($"/{asm};component/UI/Hints/Hint.xaml", UriKind.Relative) });
        return app.TryFindResource("ZsHint") as Style;
    }

    private static UIElement Build(HintView v)
    {
        var panel = new StackPanel();
        void Add(string text, string brush, FontWeight? weight = null, double top = 0)
        {
            var tb = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, top, 0, 0) };
            tb.Themed(TextBlock.ForegroundProperty, brush);
            if (weight is { } w) tb.FontWeight = w;
            panel.Children.Add(tb);
        }
        if (v.Title.Length > 0) Add(v.Title, "Zs.Text", FontWeights.SemiBold);
        if (v.Body.Length > 0) Add(v.Body, "Zs.TextSecondary", top: v.Title.Length > 0 ? 3 : 0);
        if (!string.IsNullOrWhiteSpace(v.Example)) Add("Пример: " + v.Example, "Zs.Muted", top: 5);
        if (!string.IsNullOrWhiteSpace(v.Unit)) Add("Единицы: " + v.Unit, "Zs.Muted", top: 2);
        if (!string.IsNullOrWhiteSpace(v.Shortcut)) Add("Клавиша: " + v.Shortcut, "Zs.Accent", top: 5);
        if (!string.IsNullOrEmpty(v.FullValue)) Add("Значение: " + v.FullValue, "Zs.Text", top: 6);
        return panel;
    }

    private static ScrollViewer? ContentHost(TextBox box)
    {
        if (box.Template?.FindName("PART_ContentHost", box) is ScrollViewer sv) return sv;
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(box); i++)
        {
            var c = VisualTreeHelper.GetChild(box, i);
            if (c is ScrollViewer s) return s;
            if (c is FrameworkElement fe && FindScroll(fe) is { } f) return f;
        }
        return null;
    }

    private static ScrollViewer? FindScroll(DependencyObject o)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++)
        {
            var c = VisualTreeHelper.GetChild(o, i);
            if (c is ScrollViewer s) return s;
            if (FindScroll(c) is { } f) return f;
        }
        return null;
    }

    /// <summary>Полное значение поля, если оно не умещается; иначе null.</summary>
    private static string? ClippedValue(FrameworkElement fe)
    {
        var box = fe as TextBox;
        string? text = box?.Text;
        if (fe is ComboBox { IsEditable: true } cb)
        {
            text = cb.Text;
            box = cb.Template?.FindName("PART_EditableTextBox", cb) as TextBox;
        }
        if (string.IsNullOrEmpty(text)) return null;
        double available;
        if (box is not null && box.ActualWidth > 0)
        {
            if (box.TextWrapping != TextWrapping.NoWrap)
                return box.ExtentHeight > box.ViewportHeight + 1 ? text : null;
            if (ContentHost(box) is { ViewportWidth: > 0 } host) return host.ExtentWidth > host.ViewportWidth + 1 ? text : null;
            available = box.ActualWidth - box.Padding.Left - box.Padding.Right - 4;
        }
        else if (fe.ActualWidth > 0) available = fe.ActualWidth - 12;
        else return null;
        var control = (Control)(box ?? fe);
        var ft = new FormattedText(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface(control.FontFamily, control.FontStyle, control.FontWeight, control.FontStretch),
            control.FontSize, Brushes.Black, VisualTreeHelper.GetDpi(fe).PixelsPerDip);
        return ft.WidthIncludingTrailingWhitespace > available ? text : null;
    }
}
