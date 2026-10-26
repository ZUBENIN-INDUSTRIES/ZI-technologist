using System.IO;
using ZiTech.App.ViewModels;
using ZiTech.Storage;

namespace ZiTech.App.Shell;

/// <summary>Компоновка окна документа (кнопка «Компоновка ▾» в строке вкладок).</summary>
public enum LayoutPreset { Standard, WideEditor, Review }

/// <summary>
/// Компоновка: «Стандартная» (дерево 380 px, нижняя панель 150 px), «Широкий редактор» (дерево узкое, нижняя панель свёрнута),
/// «Проверка» (нижняя панель развёрнута). Выбор хранится в настройках (<see cref="SettingsKey"/>) и действует сразу
/// на все открытые документы (<see cref="Changed"/>).
/// </summary>
public sealed class ShellLayout
{
    /// <summary>Ключ в <see cref="AppSettings.Extra"/>: <c>standard</c> | <c>wideEditor</c> | <c>review</c>.</summary>
    public const string SettingsKey = "layout.preset";

    public const double StandardNavigatorWidth = 380;
    public const double NarrowNavigatorWidth = 240;
    public const double StandardBottomHeight = 150;
    public const double ReviewBottomHeight = 340;

    private readonly AppSettings _settings;
    private readonly MainViewModel _shell;

    public ShellLayout(AppSettings settings, MainViewModel shell)
    {
        _settings = settings;
        _shell = shell;
        Preset = Parse(settings.Extra.GetValueOrDefault(SettingsKey));
    }

    public LayoutPreset Preset { get; private set; }

    /// <summary>Дерево ТП показано (кнопка «Дерево ТП» боковой панели прячет и возвращает его; не сохраняется).</summary>
    public bool NavigatorVisible
    {
        get => _navigatorVisible;
        set
        {
            if (_navigatorVisible == value) return;
            _navigatorVisible = value;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    private bool _navigatorVisible = true;

    /// <summary>Компоновка сменилась — окна документов перечитывают ширину дерева и высоту нижней панели.</summary>
    public event EventHandler? Changed;

    public static IReadOnlyList<LayoutPreset> All { get; } = [LayoutPreset.Standard, LayoutPreset.WideEditor, LayoutPreset.Review];

    public static string Title(LayoutPreset p) => p switch
    {
        LayoutPreset.WideEditor => "Широкий редактор",
        LayoutPreset.Review => "Проверка",
        _ => "Стандартная",
    };

    public static string Key(LayoutPreset p) => p switch
    {
        LayoutPreset.WideEditor => "wideEditor",
        LayoutPreset.Review => "review",
        _ => "standard",
    };

    public static LayoutPreset Parse(string? key) => key switch
    {
        "wideEditor" => LayoutPreset.WideEditor,
        "review" => LayoutPreset.Review,
        _ => LayoutPreset.Standard,
    };

    /// <summary>Применить компоновку: размеры панелей и видимость, запомнить в настройках.</summary>
    public void Apply(LayoutPreset preset)
    {
        Preset = preset;
        var l = _settings.Layout;
        switch (preset)
        {
            case LayoutPreset.WideEditor:
                l.NavigatorWidth = NarrowNavigatorWidth;
                _shell.BottomPanelVisible = false;
                break;
            case LayoutPreset.Review:
                l.NavigatorWidth = StandardNavigatorWidth;
                l.BottomPanelHeight = ReviewBottomHeight;
                _shell.BottomPanelVisible = true;
                break;
            default:
                l.NavigatorWidth = StandardNavigatorWidth;
                l.BottomPanelHeight = StandardBottomHeight;
                _shell.BottomPanelVisible = true;
                break;
        }
        _shell.RightPanelVisible = false;
        _navigatorVisible = true;
        _settings.Extra[SettingsKey] = Key(preset);
        try { _settings.Save(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
