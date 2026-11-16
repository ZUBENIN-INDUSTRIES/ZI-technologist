using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using ZiTech.App.UI.Effects;
using ZiTech.Storage;

namespace ZiTech.App.Views.Settings;

/// <summary>Пункт выбора темы в настройках.</summary>
public sealed record ThemeOption(UiTheme Theme, string Title);

/// <summary>
/// «Сервис → Настройки» (история 30). Поля правятся в копии; <see cref="Apply"/> переносит их в
/// <see cref="AppSettings"/>, сохраняет settings.json и сообщает программе (<c>applied</c>).
/// </summary>
public sealed partial class SettingsViewModel : ObservableObject
{
    public const double MinFontSize = 9, MaxFontSize = 24;
    public const int MinAutosaveMinutes = 1, MaxAutosaveMinutes = 240, MinRecent = 1, MaxRecent = 100;
    public const int MaxKompasSyncMinutes = 240;

    private readonly AppSettings _settings;
    private readonly Action<AppSettings>? _applied;

    public SettingsViewModel(AppSettings settings, Action<AppSettings>? applied = null)
    {
        _settings = settings;
        _applied = applied;
        Revert();
    }

    /// <summary>Темы для выбора: «Тёмная», «Светлая».</summary>
    public IReadOnlyList<ThemeOption> Themes { get; } = [new(UiTheme.Dark, "Тёмная"), new(UiTheme.Light, "Светлая")];

    [ObservableProperty] private double _uiFontSize;
    [ObservableProperty] private UiTheme _theme;
    [ObservableProperty] private string _defaultFolder = "";
    [ObservableProperty] private bool _restoreOpenDocuments;
    [ObservableProperty] private bool _autosaveEnabled;
    [ObservableProperty] private bool _autosaveToFile = true;
    [ObservableProperty] private int _autosaveMinutes;
    [ObservableProperty] private int _recentCount;
    [ObservableProperty] private bool _dimensionsAsOnDrawing;
    [ObservableProperty] private bool _dimensionsInBrackets;
    [ObservableProperty] private string _organization = "";
    [ObservableProperty] private string _cardFont = "";
    [ObservableProperty] private string _kompasPath = "";
    [ObservableProperty] private int _kompasSyncMinutes;
    [ObservableProperty] private string _status = "";

    /// <summary>Вернуть поля к сохранённым значениям.</summary>
    public void Revert()
    {
        UiFontSize = _settings.UiFontSize;
        Theme = SettingsApplier.ParseTheme(_settings.UiTheme);
        DefaultFolder = _settings.DefaultFolder;
        RestoreOpenDocuments = _settings.RestoreOpenDocuments;
        AutosaveEnabled = _settings.AutosaveEnabled;
        AutosaveMinutes = _settings.AutosaveMinutes;
        AutosaveToFile = _settings.AutosaveToFile;
        RecentCount = _settings.RecentCount;
        DimensionsAsOnDrawing = _settings.DimensionsAsOnDrawing;
        DimensionsInBrackets = _settings.DimensionsInBrackets;
        Organization = _settings.Organization;
        CardFont = _settings.CardFont;
        KompasPath = _settings.KompasPath;
        KompasSyncMinutes = _settings.KompasSyncMinutes;
        Status = "";
    }

    /// <summary>Записать в настройки программы и в settings.json. false — не удалось записать (причина в <see cref="Status"/>).</summary>
    public bool Apply()
    {
        _settings.UiFontSize = Math.Clamp(UiFontSize, MinFontSize, MaxFontSize);
        _settings.UiTheme = SettingsApplier.ThemeKey(Theme);
        _settings.DefaultFolder = (DefaultFolder ?? "").Trim();
        _settings.RestoreOpenDocuments = RestoreOpenDocuments;
        _settings.AutosaveEnabled = AutosaveEnabled;
        _settings.AutosaveToFile = AutosaveToFile;
        _settings.AutosaveMinutes = Math.Clamp(AutosaveMinutes, MinAutosaveMinutes, MaxAutosaveMinutes);
        _settings.RecentCount = Math.Clamp(RecentCount, MinRecent, MaxRecent);
        _settings.DimensionsAsOnDrawing = DimensionsAsOnDrawing;
        _settings.DimensionsInBrackets = DimensionsInBrackets;
        _settings.Organization = (Organization ?? "").Trim();
        _settings.CardFont = (CardFont ?? "").Trim();
        _settings.KompasPath = (KompasPath ?? "").Trim();
        _settings.KompasSyncMinutes = Math.Clamp(KompasSyncMinutes, 0, MaxKompasSyncMinutes);
        try
        {
            _settings.Save();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Status = $"Не удалось записать настройки: {ex.Message}";
            return false;
        }
        Revert();   // показать значения, как они легли после ограничений
        _applied?.Invoke(_settings);
        Status = "Настройки сохранены.";
        return true;
    }
}
