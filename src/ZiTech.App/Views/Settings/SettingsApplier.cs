using System.IO;
using System.Windows;
using ZiTech.App.UI.Effects;
using ZiTech.App.ViewModels;
using ZiTech.Storage;

namespace ZiTech.App.Views.Settings;

/// <summary>
/// Применяет настройки к работающей программе: тему, размер шрифта интерфейса, таймеры автосохранения и сверки с КОМПАС.
/// Настройки документов (размеры, предприятие, шрифт карт) читают сами модули из <see cref="AppSettings"/>.
/// Правят настройки поля и тумблеры вкладки «Сервис» (<see cref="SettingsRibbon"/>) через <see cref="Change"/>.
/// </summary>
public sealed class SettingsApplier(AppSettings settings, AutosaveService autosave, MainViewModel shell,
    Kompas.KompasSyncTimer? kompasSync = null)
{
    public const double MinFontSize = 9, MaxFontSize = 24;
    public const int MinAutosaveMinutes = 1, MaxAutosaveMinutes = 240, MinRecent = 1, MaxRecent = 100;
    public const int MaxKompasSyncMinutes = 240;

    public AppSettings Settings => settings;

    /// <summary>
    /// Изменить настройку сразу: <paramref name="change"/>, ограничения (<see cref="Normalize"/>), запись settings.json и применение.
    /// false — не удалось записать (причина — в «Сообщениях»); в работающей программе значение всё равно действует.
    /// </summary>
    public bool Change(Action<AppSettings> change)
    {
        change(settings);
        Normalize(settings);
        var saved = true;
        try { settings.Save(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            shell.Log($"Не удалось записать настройки: {ex.Message}");
            saved = false;
        }
        Apply();
        return saved;
    }

    /// <summary>Привести значения к допустимым: шрифт 9–24, автосохранение 1–240 мин, последних файлов 1–100, сверка 0–240 мин, без пробелов по краям.</summary>
    public static void Normalize(AppSettings s)
    {
        s.UiFontSize = Math.Clamp(s.UiFontSize, MinFontSize, MaxFontSize);
        s.AutosaveMinutes = Math.Clamp(s.AutosaveMinutes, MinAutosaveMinutes, MaxAutosaveMinutes);
        s.RecentCount = Math.Clamp(s.RecentCount, MinRecent, MaxRecent);
        s.KompasSyncMinutes = Math.Clamp(s.KompasSyncMinutes, 0, MaxKompasSyncMinutes);
        s.DefaultFolder = (s.DefaultFolder ?? "").Trim();
        s.Organization = (s.Organization ?? "").Trim();
        s.CardFont = (s.CardFont ?? "").Trim();
        s.KompasPath = (s.KompasPath ?? "").Trim();
    }

    /// <summary>Применить всё; вызывается при старте и после каждой правки настройки на «Сервисе».</summary>
    public void Apply(AppSettings? s = null)
    {
        s ??= settings;
        ApplyAppearance(s);
        ApplyAutosave(s);
        kompasSync?.Apply(s.KompasSyncMinutes);
    }

    /// <summary>Тема и размер шрифта из настроек программы — на все окна, без перезапуска.</summary>
    public void ApplyAppearance() => ApplyAppearance(settings);

    /// <summary>Тема и размер шрифта из <paramref name="s"/> — на все окна, без перезапуска.</summary>
    public static void ApplyAppearance(AppSettings s)
    {
        if (Application.Current is not { } app) return;
        var theme = ParseTheme(s.UiTheme);
        if (theme != Theme.Current) Theme.Apply(app, theme);
        if (s.UiFontSize >= MinFontSize)
            Theme.ApplyFontSize(app, Math.Min(s.UiFontSize, MaxFontSize));
    }

    /// <summary>Сменить тему сразу («Сервис → Тема»): применить и записать в settings.json.</summary>
    public void SetTheme(UiTheme theme)
    {
        settings.UiTheme = ThemeKey(theme);
        try { settings.Save(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            shell.Log($"Не удалось записать настройки: {ex.Message}");
        }
        ApplyAppearance(settings);
    }

    /// <summary>«light» — светлая, всё остальное (в том числе пусто) — тёмная.</summary>
    public static UiTheme ParseTheme(string? key) =>
        string.Equals(key?.Trim(), "light", StringComparison.OrdinalIgnoreCase) ? UiTheme.Light : UiTheme.Dark;

    /// <summary>Значение <see cref="AppSettings.UiTheme"/> для темы.</summary>
    public static string ThemeKey(UiTheme theme) => theme == UiTheme.Light ? "light" : "dark";

    /// <summary>Перезапустить автосохранение с новым интервалом (или остановить).</summary>
    private void ApplyAutosave(AppSettings s)
    {
        autosave.Stop();
        if (s.AutosaveEnabled)
            autosave.Start(shell.AutosaveTick, TimeSpan.FromMinutes(Math.Max(1, s.AutosaveMinutes)), SynchronizationContext.Current);
    }
}
