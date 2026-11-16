using System.IO;
using System.Windows;
using ZiTech.App.UI.Effects;
using ZiTech.App.ViewModels;
using ZiTech.Storage;

namespace ZiTech.App.Views.Settings;

/// <summary>
/// Применяет настройки к работающей программе: тему, размер шрифта интерфейса и таймер автосохранения.
/// Настройки документов (размеры, предприятие, шрифт карт) читают сами модули из <see cref="AppSettings"/>.
/// </summary>
public sealed class SettingsApplier(AppSettings settings, AutosaveService autosave, MainViewModel shell,
    Kompas.KompasSyncTimer? kompasSync = null)
{
    public AppSettings Settings => settings;

    /// <summary>Применить всё; вызывается при старте и после «Сохранить» в окне настроек.</summary>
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
        if (s.UiFontSize >= SettingsViewModel.MinFontSize)
            Theme.ApplyFontSize(app, Math.Min(s.UiFontSize, SettingsViewModel.MaxFontSize));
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
