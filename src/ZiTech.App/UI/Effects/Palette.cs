using System.Windows.Media;

namespace ZiTech.App.UI.Effects;

/// <summary>Тема интерфейса: тёмная (по умолчанию) или светлая.</summary>
public enum UiTheme { Dark, Light }

/// <summary>Цвета одной темы. XAML берёт их через ресурсы <c>Zs.*</c> (<see cref="Theme.Apply"/>), код — через <see cref="Theme.Brush"/>.</summary>
public sealed record PaletteColors(
    Color Window, Color Panel, Color Raised, Color RaisedHover, Color Input, Color Border,
    Color Text, Color TextSecondary, Color TextDisabled, Color Muted,
    Color Accent, Color AccentHover, Color AccentPressed, Color AccentSelection, Color OnAccent,
    Color Selection, Color ChipBg, Color Success, Color Warning, Color Error, Color Scrim, Color GridLine);

/// <summary>
/// Палитры ZI-scope. Тёмная — Google Gemini (почти чёрный тёплый фон, голубой акцент, пастельные статусы);
/// светлая — из макета <c>mockup/Main.dc.html</c> (LIGHT). Единственный источник цветов интерфейса.
/// </summary>
public static class Palette
{
    private static readonly Color DarkWindow = Rgb(0x13, 0x13, 0x14);
    private static readonly Color DarkText = Rgb(0xE3, 0xE3, 0xE3);
    private static readonly Color DarkAccent = Rgb(0xA8, 0xC7, 0xFA);

    /// <summary>Тёмная тема (Gemini).</summary>
    public static PaletteColors Dark { get; } = new(
        Window: DarkWindow,
        Panel: Rgb(0x1E, 0x1F, 0x20),
        Raised: Rgb(0x28, 0x2A, 0x2C),
        RaisedHover: Rgb(0x33, 0x35, 0x37),
        Input: DarkWindow,                     // темнее панели: поле видно сразу (как фон окна)
        Border: Rgb(0x44, 0x47, 0x46),
        Text: DarkText,
        TextSecondary: Rgb(0xC4, 0xC7, 0xC5),
        TextDisabled: Rgb(0x8E, 0x91, 0x8F),
        Muted: Rgb(0xA0, 0xA3, 0xA1),
        Accent: DarkAccent,
        AccentHover: Rgb(0xBA, 0xD3, 0xFB),
        AccentPressed: Rgb(0x93, 0xB7, 0xF3),
        AccentSelection: WithAlpha(DarkAccent, 0.16),
        OnAccent: Rgb(0x06, 0x2E, 0x6F),
        Selection: WithAlpha(DarkAccent, 0.18),
        ChipBg: WithAlpha(DarkAccent, 0.16),
        Success: Rgb(0x6D, 0xD5, 0x8C),
        Warning: Rgb(0xFD, 0xD6, 0x63),
        Error: Rgb(0xF2, 0xB8, 0xB5),
        Scrim: WithAlpha(DarkWindow, 0.85),
        GridLine: WithAlpha(DarkText, 0.08));

    private static readonly Color LightWindow = Rgb(0xEE, 0xF0, 0xF3);
    private static readonly Color LightRaised = Rgb(0xF3, 0xF5, 0xF8);
    private static readonly Color LightBorder = Rgb(0xD6, 0xD9, 0xDE);
    private static readonly Color LightText = Rgb(0x1B, 0x1C, 0x1D);
    private static readonly Color LightMuted = Rgb(0x5F, 0x63, 0x68);
    private static readonly Color LightAccent = Rgb(0x0B, 0x57, 0xD0);
    private static readonly Color LightSelection = Rgb(0xD3, 0xE3, 0xFD);

    /// <summary>
    /// Светлая тема макета. Цвета, которых в макете нет (наведение, нажатие, отключённый текст),
    /// получены смешением цветов макета, а не придуманы.
    /// </summary>
    public static PaletteColors Light { get; } = new(
        Window: LightWindow,
        Panel: Rgb(0xFF, 0xFF, 0xFF),
        Raised: LightRaised,
        RaisedHover: Mix(LightRaised, LightBorder, 0.5),
        Input: LightWindow,                    // темнее белой панели — как фон окна
        Border: LightBorder,
        Text: LightText,
        TextSecondary: Rgb(0x3C, 0x40, 0x43),
        TextDisabled: Mix(LightMuted, LightBorder, 0.5),
        Muted: LightMuted,
        Accent: LightAccent,
        AccentHover: Mix(LightAccent, LightText, 0.15),
        AccentPressed: Mix(LightAccent, LightText, 0.3),
        AccentSelection: LightSelection,
        OnAccent: Rgb(0xFF, 0xFF, 0xFF),
        Selection: LightSelection,
        ChipBg: Rgb(0xE8, 0xF0, 0xFE),
        Success: Rgb(0x18, 0x80, 0x38),
        Warning: Rgb(0x9A, 0x5B, 0x00),
        Error: Rgb(0xC5, 0x22, 0x1F),
        Scrim: WithAlpha(LightWindow, 0.85),
        GridLine: WithAlpha(LightText, 0.08));

    /// <summary>Палитра текущей темы (<see cref="Theme.Current"/>).</summary>
    public static PaletteColors Current => For(Theme.Current);

    public static PaletteColors For(UiTheme theme) => theme == UiTheme.Light ? Light : Dark;

    public static Color WithAlpha(Color c, double a) => Color.FromArgb((byte)Math.Round(Math.Clamp(a, 0, 1) * 255), c.R, c.G, c.B);

    /// <summary>Смесь двух цветов: <paramref name="t"/> = 0 — первый, 1 — второй.</summary>
    public static Color Mix(Color a, Color b, double t)
    {
        byte M(byte x, byte y) => (byte)Math.Round(x + (y - x) * Math.Clamp(t, 0, 1));
        return Color.FromArgb(M(a.A, b.A), M(a.R, b.R), M(a.G, b.G), M(a.B, b.B));
    }

    public static SolidColorBrush Frozen(Color c)
    {
        var b = new SolidColorBrush(c);
        b.Freeze();
        return b;
    }

    private static Color Rgb(byte r, byte g, byte b) => Color.FromRgb(r, g, b);
}
