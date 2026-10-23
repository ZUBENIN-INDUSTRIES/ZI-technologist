namespace ZiTech.Storage;

/// <summary>
/// Последние файлы и папки для «Домой». Хранятся в <see cref="AppSettings.RecentFiles"/>;
/// сохранять настройки — забота вызывающего (<see cref="AppSettings.Save"/>).
/// </summary>
public sealed class RecentFiles
{
    private readonly AppSettings _settings;

    public RecentFiles(AppSettings settings) => _settings = settings;

    /// <summary>Свежие сверху, не больше <see cref="AppSettings.RecentCount"/>.</summary>
    public IReadOnlyList<RecentItem> Items => _settings.RecentFiles;

    /// <summary>Папки последних файлов без повторов, в том же порядке.</summary>
    public IReadOnlyList<string> Folders =>
        Items.Select(i => System.IO.Path.GetDirectoryName(i.Path) ?? "")
             .Where(d => d.Length > 0)
             .Distinct(StringComparer.OrdinalIgnoreCase)
             .ToList();

    public event EventHandler? Changed;

    /// <summary>Файл открыт или сохранён: поднять наверх списка.</summary>
    public void Touch(string path, string? title = null)
    {
        path = System.IO.Path.GetFullPath(path);
        var list = _settings.RecentFiles;
        list.RemoveAll(i => string.Equals(i.Path, path, StringComparison.OrdinalIgnoreCase));
        list.Insert(0, new RecentItem(path, string.IsNullOrWhiteSpace(title) ? System.IO.Path.GetFileNameWithoutExtension(path) : title, DateTime.Now));
        if (list.Count > _settings.RecentCount) list.RemoveRange(_settings.RecentCount, list.Count - _settings.RecentCount);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Remove(string path)
    {
        if (_settings.RecentFiles.RemoveAll(i => string.Equals(i.Path, path, StringComparison.OrdinalIgnoreCase)) > 0)
            Changed?.Invoke(this, EventArgs.Empty);
    }
}
