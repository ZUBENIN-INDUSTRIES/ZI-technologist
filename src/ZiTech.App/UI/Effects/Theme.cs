using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Media;
using Wpf.Ui.Appearance;
using IconElement = Wpf.Ui.Controls.IconElement;
using Wpf.Ui.Markup;

namespace ZiTech.App.UI.Effects;

/// <summary>
/// Тема интерфейса: кисти <c>Zs.*</c> и перекраска WPF-UI в палитру ZI-scope (<see cref="Palette"/>).
/// Ресурсы пишутся прямо в <c>Application.Resources</c>, поэтому перекрывают и словарь темы WPF-UI, и то,
/// что записал <see cref="ApplicationAccentColorManager"/>. XAML берёт цвета через <c>{DynamicResource Zs.*}</c>,
/// код — через <see cref="Brush"/> или <c>SetResourceReference</c>: повторный <see cref="Apply"/> перекрашивает
/// открытые окна без перезапуска.
/// </summary>
public static class Theme
{
    /// <summary>Шрифт интерфейса: Segoe UI Variable, на старых Windows — обычный Segoe UI (Google Sans офлайн недоступен).</summary>
    public static readonly FontFamily Font = new("Segoe UI Variable Text, Segoe UI");
    /// <summary>Размер шрифта интерфейса по умолчанию.</summary>
    public const double FontSize = 13;
    /// <summary>Ключ ресурса размера шрифта интерфейса (WPF-UI); окна берут его <c>{DynamicResource}</c>.</summary>
    public const string FontSizeKey = "ControlContentThemeFontSize";

    /// <summary>Скругление полей ввода, списков, всплывающих меню (Gemini: 8).</summary>
    public static readonly CornerRadius RadiusControl = new(8);
    /// <summary>Скругление всплывающих окон и диалогов WPF-UI (Gemini: 16); большие блоки окна его не берут.</summary>
    public static readonly CornerRadius RadiusPanel = new(16);
    /// <summary>
    /// Один умеренный радиус отдельных карточек на фоне (ZsPanel, ZsGroup, ZsCard, разделы «Карточки», «Текст технологии»).
    /// Блок, прилегающий к краю окна или соседней панели, скругления не имеет.
    /// </summary>
    public static readonly CornerRadius RadiusCard = new(12);

    /// <summary>Текущая тема (последний <see cref="Apply"/>).</summary>
    public static UiTheme Current { get; private set; } = UiTheme.Dark;

    /// <summary>Тема применена (в том числе повторно).</summary>
    public static event EventHandler? Changed;

    private static bool _windowHook, _fontSizeSet;

    /// <summary>Текущая кисть ресурса <c>Zs.*</c>; нет такого ресурса — прозрачная.</summary>
    public static Brush Brush(string key) =>
        Application.Current?.TryFindResource(key) as Brush ?? Brushes.Transparent;

    /// <summary>
    /// Связать свойство элемента, собранного в коде, с кистью <c>Zs.*</c> (как <c>{DynamicResource}</c> в XAML):
    /// <c>new Border().Themed(Border.BackgroundProperty, "Zs.Panel")</c>.
    /// </summary>
    public static T Themed<T>(this T element, DependencyProperty property, string key) where T : FrameworkElement
    {
        element.SetResourceReference(property, key);
        return element;
    }

    /// <summary>Применить тему; можно звать повторно — подменяются кисти <c>Zs.*</c> и ключи WPF-UI.</summary>
    public static void Apply(Application app, UiTheme theme = UiTheme.Dark)
    {
        var p = Palette.For(theme);
        Current = theme;
        SwitchWpfUiTheme(app, theme);
        ApplicationAccentColorManager.Apply(p.Accent, p.AccentHover, p.Accent, p.AccentPressed);
        var r = app.Resources;

        // ── Токены Zs.* ──
        void Zs(string key, Color c) => r["Zs." + key] = Palette.Frozen(c);
        Zs("Window", p.Window);
        Zs("Panel", p.Panel);
        Zs("Raised", p.Raised);
        Zs("RaisedHover", p.RaisedHover);
        Zs("Input", p.Input);
        Zs("Border", p.Border);
        Zs("Text", p.Text);
        Zs("TextSecondary", p.TextSecondary);
        Zs("TextDisabled", p.TextDisabled);
        Zs("Muted", p.Muted);
        Zs("Accent", p.Accent);
        Zs("AccentHover", p.AccentHover);
        Zs("AccentPressed", p.AccentPressed);
        Zs("AccentSelection", p.AccentSelection);
        Zs("OnAccent", p.OnAccent);
        // Подложка подсказки клавиши на акцентной кнопке: цвет текста на акценте α 0.12
        Zs("OnAccentSubtle", Palette.WithAlpha(p.OnAccent, 0.12));
        Zs("Selection", p.Selection);
        Zs("ChipBg", p.ChipBg);
        Zs("Success", p.Success);
        Zs("Warning", p.Warning);
        Zs("Error", p.Error);
        Zs("Scrim", p.Scrim);
        Zs("GridLine", p.GridLine);
        // Подложка выбранной вкладки-«пилюли»: в тёмной — приподнятая поверхность, в светлой — цвет выделения (макет)
        Zs("TabSelected", theme == UiTheme.Light ? p.Selection : p.Raised);

        // ── Цвета темы WPF-UI: ключ цвета и одноимённая кисть «…Brush» ──
        void Set(string key, Color c)
        {
            r[key] = c;
            r[key + "Brush"] = Palette.Frozen(c);
        }
        void SetBrush(string key, Color c) => r[key] = Palette.Frozen(c);

        // Текст
        Set("TextFillColorPrimary", p.Text);
        Set("TextFillColorSecondary", p.TextSecondary);
        Set("TextFillColorTertiary", p.TextSecondary);
        Set("TextFillColorDisabled", p.TextDisabled);
        Set("TextPlaceholderColor", p.TextDisabled);
        // Инверсный текст WPF-UI рисует бегунок включённого ToggleSwitch: цвет текста на акценте.
        Set("TextFillColorInverse", p.OnAccent);

        // Фоны
        Set("ApplicationBackgroundColor", p.Window);
        SetBrush("ApplicationBackgroundBrush", p.Window);
        Set("SolidBackgroundFillColorBase", p.Window);
        Set("SolidBackgroundFillColorSecondary", p.Panel);
        Set("SolidBackgroundFillColorTertiary", p.Raised);
        Set("SolidBackgroundFillColorQuarternary", p.Raised);
        Set("LayerFillColorDefault", p.Panel);
        Set("LayerOnMicaBaseAltFillColorDefault", p.Panel);
        Set("CardBackgroundFillColorDefault", p.Panel);
        Set("CardBackgroundFillColorSecondary", p.Raised);
        Set("CardStrokeColorDefault", p.Border);
        Set("SmokeFillColorDefault", p.Scrim);   // затемнение под диалогами

        // Контролы: кнопки, поля, списки
        Set("ControlFillColorDefault", p.Raised);
        Set("ControlFillColorSecondary", p.RaisedHover);
        Set("ControlFillColorTertiary", p.Panel);
        Set("ControlFillColorDisabled", p.Panel);
        Set("ControlFillColorInputActive", p.Input);
        Set("ControlAltFillColorSecondary", p.Input);
        Set("ControlStrokeColorDefault", p.Border);
        Set("ControlStrokeColorSecondary", p.Border);
        Set("ControlStrongStrokeColorDefault", p.TextDisabled);
        Set("ControlStrongFillColorDefault", p.TextSecondary);
        Set("DividerStrokeColorDefault", p.Border);
        Set("SurfaceStrokeColorDefault", p.Border);
        Set("SubtleFillColorSecondary", p.Raised);
        Set("SubtleFillColorTertiary", p.Panel);
        SetBrush("ControlElevationBorderBrush", p.Border);
        SetBrush("CircleElevationBorderBrush", p.Border);
        SetBrush("TextControlElevationBorderBrush", p.Border);

        // Поля ввода WPF-UI (ComboBox, PasswordBox, NumberBox и др.): фон поля темнее панели, рамка, фокус — акцент.
        // Свои шаблоны TextBox / ui:TextBox — в Effects.xaml (стиль ZsInput), там цвета — Zs.* напрямую.
        foreach (var k in new[] { "TextControlBackground", "TextControlBackgroundPointerOver", "TextControlBackgroundFocused",
                                  "ComboBoxBackground", "ComboBoxBackgroundPointerOver", "ComboBoxBackgroundFocused" })
            SetBrush(k, p.Input);
        SetBrush("ComboBoxBorderBrush", p.Border);
        SetBrush("ComboBoxBorderBrushFocused", p.Accent);
        SetBrush("TextControlFocusedBorderBrush", p.Accent);
        SetBrush("TextControlForeground", p.Text);
        SetBrush("TextControlPlaceholderForeground", p.Muted);

        // Акцент: только сплошной цвет палитры, без «светлых» вариантов WinUI
        r["SystemAccentColor"] = p.Accent;
        r["SystemAccentColorPrimary"] = p.AccentHover;
        r["SystemAccentColorSecondary"] = p.Accent;
        r["SystemAccentColorTertiary"] = p.AccentPressed;
        SetBrush("SystemAccentBrush", p.Accent);
        SetBrush("SystemFillColorAttentionBrush", p.Accent);
        SetBrush("AccentFillColorDefaultBrush", p.Accent);
        SetBrush("AccentFillColorSecondaryBrush", p.AccentHover);
        SetBrush("AccentFillColorTertiaryBrush", p.AccentPressed);
        SetBrush("AccentFillColorDisabledBrush", p.Raised);
        SetBrush("AccentTextFillColorPrimaryBrush", p.Accent);
        SetBrush("AccentTextFillColorSecondaryBrush", p.Accent);
        SetBrush("AccentTextFillColorTertiaryBrush", p.AccentHover);
        SetBrush("AccentControlElevationBorderBrush", p.Accent);
        Set("TextOnAccentFillColorPrimary", p.OnAccent);
        Set("TextOnAccentFillColorSecondary", p.OnAccent);
        Set("TextOnAccentFillColorDisabled", p.TextDisabled);
        Set("TextOnAccentFillColorSelectedText", p.OnAccent);

        // Включённый переключатель (как Material 3): дорожка акцентом, бегунок цветом текста на акценте
        foreach (var s in new[] { "", "PointerOver", "Pressed" })
        {
            SetBrush("ToggleSwitchKnobFillOn" + s, p.OnAccent);
            SetBrush("ToggleSwitchStrokeOn" + s, p.Accent);
        }
        SetBrush("ToggleSwitchFillOn", p.Accent);
        SetBrush("ToggleSwitchFillOnPointerOver", p.AccentHover);
        SetBrush("ToggleSwitchFillOnPressed", p.AccentPressed);

        // Статусы
        Set("SystemFillColorSuccess", p.Success);
        Set("SystemFillColorCaution", p.Warning);
        Set("SystemFillColorCritical", p.Error);

        // Скругления: поля и меню 8, диалоги 16, кнопки — «таблетки» (стили — один раз, тема их не меняет)
        r["ControlCornerRadius"] = RadiusControl;
        r["OverlayCornerRadius"] = RadiusPanel;
        r["DialogOverlayCornerRadius"] = RadiusPanel;
        foreach (var type in new[] { typeof(Wpf.Ui.Controls.Button), typeof(Button), typeof(ToggleButton) })
            PillStyle(r, type);
        // Флажок остаётся квадратным (как в Material): радиус 8 на квадрате 20 px превратил бы его в кружок
        if (!(r[typeof(CheckBox)] is Style { Resources: var cr } && cr.Contains("ControlCornerRadius")))
        {
            var check = new Style(typeof(CheckBox), r[typeof(CheckBox)] as Style);
            check.Resources["ControlCornerRadius"] = new CornerRadius(4);
            r[typeof(CheckBox)] = check;
        }

        // Шрифт: семейство — всегда; размер — только при первом вызове (дальше его ведёт ApplyFontSize)
        r["ContentControlThemeFontFamily"] = Font;
        if (!_fontSizeSet) SetFontSizes(r, FontSize);
        foreach (var type in new[] { typeof(ComboBox), typeof(Wpf.Ui.Controls.AutoSuggestBox) })
            InputStyle(r, type);
        FollowFontSizeInStyles(app);
        HookWindows();
        FollowForegroundInIcons(r);

        Changed?.Invoke(null, EventArgs.Empty);
    }

    /// <summary>
    /// Размер шрифта интерфейса: ресурс <see cref="FontSizeKey"/> (его берут контролы WPF-UI и окна программы)
    /// и все открытые окна — без перезапуска.
    /// </summary>
    public static void ApplyFontSize(Application app, double size)
    {
        if (double.IsNaN(size) || size <= 0) return;
        SetFontSizes(app.Resources, size);
        _fontSizeSet = true;
        HookWindows();
        foreach (Window w in app.Windows) FollowFontSize(w);
    }

    /// <summary>Ключ размера заголовка раздела (шрифт интерфейса + 1).</summary>
    public const string HeadingFontSizeKey = "ZsHeadingFontSize";
    /// <summary>Ключ размера крупного заголовка (шрифт интерфейса + 3).</summary>
    public const string TitleFontSizeKey = "ZsTitleFontSize";

    private static void SetFontSizes(ResourceDictionary r, double size)
    {
        r[FontSizeKey] = size;
        r[HeadingFontSizeKey] = size + 1;
        r[TitleFontSizeKey] = size + 3;
    }

    /// <summary>Окна, созданные в коде без своего размера шрифта, тоже следуют размеру из настроек.</summary>
    private static void HookWindows()
    {
        if (_windowHook) return;
        _windowHook = true;
        EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.LoadedEvent,
            new RoutedEventHandler((s, _) => { if (s is Window w) FollowFontSize(w); }));
    }

    /// <summary>
    /// Иконки WPF-UI (<see cref="IconElement"/>) рисуют глиф вложенным <c>TextBlock</c>, а он не всегда получает
    /// унаследованный цвет иконки: если цвет кнопки после создания иконки не менялся, глиф остаётся чёрным
    /// по умолчанию — «чёрное на чёрном» в тёмной теме. Неявный стиль иконок (один раз) привязывает глиф
    /// каждой загруженной иконки к её цвету. Классовый обработчик <c>Loaded</c> не годится: WPF рассылает
    /// <c>Loaded</c> только элементам с обработчиком на экземпляре или в стиле.
    /// </summary>
    private static void FollowForegroundInIcons(ResourceDictionary r)
    {
        foreach (var type in new[] { typeof(Wpf.Ui.Controls.SymbolIcon), typeof(Wpf.Ui.Controls.FontIcon) })
        {
            var existing = r.Contains(type) ? r[type] as Style : null;
            if (Chain(existing).Any(s => s.Setters.OfType<EventSetter>().Any(e => e.Event == FrameworkElement.LoadedEvent))) continue;
            var style = new Style(type, existing);
            style.Setters.Add(new EventSetter(FrameworkElement.LoadedEvent,
                new RoutedEventHandler((s, _) => { if (s is IconElement icon) FollowIconForeground(icon); })));
            r[type] = style;
        }
    }

    /// <summary>Привязать глиф иконки к её <see cref="IconElement.Foreground"/> (повторный вызов ничего не меняет).</summary>
    private static void FollowIconForeground(IconElement icon)
    {
        var glyph = Glyph(icon);
        if (glyph is null)
        {
            // Глиф создаётся при первой раскладке — дождаться её.
            icon.Dispatcher.BeginInvoke(() => { if (Glyph(icon) is { } later) Bind(icon, later); },
                System.Windows.Threading.DispatcherPriority.Loaded);
            return;
        }
        Bind(icon, glyph);

        static void Bind(IconElement icon, System.Windows.Controls.TextBlock glyph)
        {
            if (BindingOperations.GetBinding(glyph, System.Windows.Controls.TextBlock.ForegroundProperty)?.Source == icon) return;
            glyph.SetBinding(System.Windows.Controls.TextBlock.ForegroundProperty,
                new Binding(nameof(IconElement.Foreground)) { Source = icon, Mode = BindingMode.OneWay });
        }
    }

    private static System.Windows.Controls.TextBlock? Glyph(DependencyObject d)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(d); i++)
        {
            var c = VisualTreeHelper.GetChild(d, i);
            if (c is System.Windows.Controls.TextBlock tb) return tb;
            if (c is IconElement) continue;
            if (Glyph(c) is { } found) return found;
        }
        return null;
    }

    private static void FollowFontSize(Window w)
    {
        // Явно заданный в коде размер (число) не трогаем; ссылка на ресурс или пусто — ведём ресурсом.
        if (w.ReadLocalValue(Control.FontSizeProperty) is double) return;
        w.SetResourceReference(Control.FontSizeProperty, FontSizeKey);
    }

    /// <summary>Подменить словарь темы WPF-UI (Dark.xaml/Light.xaml) — остальные его ключи тоже переключаются.</summary>
    private static void SwitchWpfUiTheme(Application app, UiTheme theme)
    {
        var wanted = theme == UiTheme.Light ? ApplicationTheme.Light : ApplicationTheme.Dark;
        var merged = app.Resources.MergedDictionaries;
        for (var i = 0; i < merged.Count; i++)
        {
            if (merged[i] is not ThemesDictionary current) continue;
            if (current.Source is { } src && src.OriginalString.EndsWith(wanted + ".xaml", StringComparison.OrdinalIgnoreCase)) return;
            merged[i] = new ThemesDictionary { Theme = wanted };
            return;
        }
        merged.Insert(0, new ThemesDictionary { Theme = wanted });
    }

    /// <summary>
    /// Стили контролов WPF-UI задают размер текста основного шрифта через <c>StaticResource</c> (13–14), и он не
    /// меняется вместе с настройкой. Такие неявные стили один раз наследуются со ссылкой на <see cref="FontSizeKey"/>.
    /// Особые размеры (заголовок окна 12 и т. п.) не трогаются.
    /// </summary>
    private static void FollowFontSizeInStyles(Application app)
    {
        var r = app.Resources;
        var controls = r.MergedDictionaries.OfType<ControlsDictionary>().FirstOrDefault();
        if (controls is null) return;
        foreach (var type in AllKeys(controls).OfType<Type>().Distinct().ToList())
        {
            if (r[type] is not Style style) continue;
            var setters = Chain(style).SelectMany(s => s.Setters.OfType<Setter>())
                .Where(s => s.Property == TextElement.FontSizeProperty).ToList();
            if (setters.Count == 0 || setters[0].Value is DynamicResourceExtension) continue;   // нет размера или уже наш
            if (setters[0].Value is double size && size is not (13 or 14)) continue;
            var follow = new Style(type, style);
            follow.Setters.Add(new Setter(TextElement.FontSizeProperty, new DynamicResourceExtension(FontSizeKey)));
            r[type] = follow;
        }

        static IEnumerable<object> AllKeys(ResourceDictionary d) =>
            d.Keys.Cast<object>().Concat(d.MergedDictionaries.SelectMany(AllKeys));
    }

    private static IEnumerable<Style> Chain(Style? s)
    {
        for (; s is not null; s = s.BasedOn) yield return s;
    }

    /// <summary>
    /// Неявный стиль поля с шаблоном WPF-UI (один раз): фон <c>Zs.Input</c>, рамка <c>Zs.Border</c>, при наведении —
    /// <c>Zs.Muted</c>, пустое обязательное — <c>Zs.Warning</c>, фокус — <c>Zs.Accent</c>.
    /// </summary>
    private static void InputStyle(ResourceDictionary r, Type type)
    {
        var existing = r[type] as Style;
        if (Chain(existing).SelectMany(s => s.Triggers.OfType<Trigger>()).Any(t => t.Property == UI.Controls.Required.IsMissingProperty)) return;
        var style = new Style(type, existing);
        style.Setters.Add(new Setter(Control.BackgroundProperty, new DynamicResourceExtension("Zs.Input")));
        style.Setters.Add(new Setter(Control.BorderBrushProperty, new DynamicResourceExtension("Zs.Border")));
        style.Setters.Add(new Setter(FrameworkElement.MinHeightProperty, 32.0));
        if (type == typeof(ComboBox)) style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(10, 6, 10, 6)));
        Trigger On(DependencyProperty property, string brush)
        {
            var t = new Trigger { Property = property, Value = true };
            t.Setters.Add(new Setter(Control.BorderBrushProperty, new DynamicResourceExtension(brush)));
            return t;
        }
        style.Triggers.Add(On(UIElement.IsMouseOverProperty, "Zs.Muted"));
        style.Triggers.Add(On(UI.Controls.Required.IsMissingProperty, "Zs.Warning"));
        style.Triggers.Add(On(UIElement.IsKeyboardFocusWithinProperty, "Zs.Accent"));
        r[type] = style;
    }

    /// <summary>Неявный стиль «как у темы, но таблеткой» для типа кнопки (один раз).</summary>
    private static void PillStyle(ResourceDictionary r, Type type)
    {
        var existing = r[type] as Style;
        if (Chain(existing).SelectMany(s => s.Setters.OfType<Setter>()).Any(s => s.Property == Pill.IsPillProperty)) return;
        var style = new Style(type, existing);
        style.Setters.Add(new Setter(Pill.IsPillProperty, true));
        r[type] = style;
    }
}
