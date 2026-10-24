using System.Windows;
using ZiTech.App.ViewModels;
using ZiTech.Storage;

namespace ZiTech.App.Views.Settings;

/// <summary>
/// Применяет настройки к работающей программе: размер шрифта интерфейса и таймер автосохранения.
/// Настройки документов (размеры, предприятие, шрифт карт) читают сами модули из <see cref="AppSettings"/>.
/// </summary>
public sealed class SettingsApplier(AppSettings settings, AutosaveService autosave, MainViewModel shell)
{
    public AppSettings Settings => settings;

    /// <summary>Применить всё; вызывается при старте и после «Сохранить» в окне настроек.</summary>
    public void Apply(AppSettings? s = null)
    {
        s ??= settings;
        ApplyFont(s);
        ApplyAutosave(s);
    }

    /// <summary>Размер шрифта интерфейса — на главное окно (наследуют элементы без своего размера).</summary>
    public void ApplyFont() => ApplyFont(settings);

    private static void ApplyFont(AppSettings s)
    {
        if (Application.Current?.MainWindow is { } w && s.UiFontSize >= SettingsViewModel.MinFontSize)
            w.FontSize = s.UiFontSize;
    }

    /// <summary>Перезапустить автосохранение с новым интервалом (или остановить).</summary>
    private void ApplyAutosave(AppSettings s)
    {
        autosave.Stop();
        if (s.AutosaveEnabled)
            autosave.Start(shell.AutosaveSnapshot, TimeSpan.FromMinutes(Math.Max(1, s.AutosaveMinutes)), SynchronizationContext.Current);
    }
}
