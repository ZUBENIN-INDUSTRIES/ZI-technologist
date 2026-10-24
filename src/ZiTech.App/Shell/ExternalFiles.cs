using System.IO;

namespace ZiTech.App.Shell;

/// <summary>
/// Открытие вложений и эскизов документа внешней программой. Файл из чужого .zit не должен запустить программу:
/// расширение временной копии берётся из имени ресурса в архиве (а не из подписи), исполняемые типы не открываются.
/// </summary>
public static class ExternalFiles
{
    /// <summary>Расширения, которые Windows запускает как программу или сценарий.</summary>
    public static readonly IReadOnlySet<string> Blocked = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        ".exe", ".bat", ".cmd", ".js", ".jse", ".vbs", ".vbe", ".wsf", ".wsh", ".lnk", ".ps1", ".psm1", ".scr", ".com",
        ".msi", ".msp", ".pif", ".hta", ".cpl", ".msc", ".jar", ".reg", ".scf", ".url", ".inf", ".application", ".appref-ms",
    };

    /// <summary>Расширение ресурса (с точкой, «.png») или пусто.</summary>
    public static string ExtensionOf(string resourceFileName) => Path.GetExtension(resourceFileName ?? "");

    /// <summary>Запрещено ли открывать ресурс внешней программой.</summary>
    public static bool IsBlocked(string resourceFileName)
    {
        var ext = ExtensionOf(resourceFileName).TrimEnd('.', ' ');
        return Blocked.Contains(ext);
    }

    /// <summary>Сообщение пользователю, почему файл не открыт.</summary>
    public static string BlockedMessage(string title, string resourceFileName) =>
        $"Файл «{title}» не открывается: тип «{ExtensionOf(resourceFileName)}» — исполняемый, он может запустить программу. " +
        "Сохраните его на диск и проверьте, если доверяете источнику.";

    /// <summary>
    /// Имя временной копии: подпись без своего расширения (недопустимые символы — «_») + расширение ресурса.
    /// </summary>
    public static string TempName(string? title, string resourceFileName, string fallback = "file")
    {
        var stem = Path.GetFileNameWithoutExtension((title ?? "").Trim());
        stem = string.Concat(stem.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c)).Trim().TrimEnd('.');
        if (stem.Length == 0) stem = fallback;
        return stem + ExtensionOf(resourceFileName);
    }
}
