using System.IO;
using ZiTech.Core.Model;

namespace ZiTech.App.Views.Sketches;

/// <summary>
/// Правка эскиза во внешней программе: картинка кладётся во временный файл, за ним следит
/// <see cref="FileSystemWatcher"/>; после сохранения в программе новое содержимое передаётся в <c>onChanged</c>.
/// </summary>
internal sealed class SketchEditSession : IDisposable
{
    private readonly FileSystemWatcher _watcher;
    private readonly Timer _debounce;
    private readonly Action<byte[]> _onChanged;
    private byte[] _last;
    private bool _disposed;

    public SketchEditSession(Sketch sketch, byte[] data, string ext, TimeSpan debounce, Action<byte[]> onChanged)
    {
        Sketch = sketch;
        _last = data;
        _onChanged = onChanged;
        Folder = Path.Combine(Path.GetTempPath(), "ZI-technologist", "sketch-edit", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Folder);
        FilePath = Path.Combine(Folder, SafeName(sketch.Title) + "." + ext);
        File.WriteAllBytes(FilePath, data);
        _debounce = new Timer(_ => Reload(), null, Timeout.Infinite, Timeout.Infinite);
        Debounce = debounce;
        _watcher = new FileSystemWatcher(Folder) { NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.FileName | NotifyFilters.CreationTime };
        _watcher.Changed += (_, _) => Schedule();
        _watcher.Created += (_, _) => Schedule();
        _watcher.Renamed += (_, _) => Schedule();
        _watcher.EnableRaisingEvents = true;
    }

    public Sketch Sketch { get; }
    public string Folder { get; }
    /// <summary>Временный файл, который открывается во внешней программе.</summary>
    public string FilePath { get; }
    public TimeSpan Debounce { get; }

    private void Schedule()
    {
        if (!_disposed) _debounce.Change(Debounce, Timeout.InfiniteTimeSpan);
    }

    private void Reload()
    {
        if (_disposed) return;
        // Программа может ещё держать файл; несколько попыток, затем ждём следующего события.
        for (var i = 0; i < 8; i++)
        {
            try
            {
                var file = FindFile();
                if (file is null) return;
                var bytes = File.ReadAllBytes(file);
                if (bytes.Length == 0 || bytes.AsSpan().SequenceEqual(_last)) return;
                _last = bytes;
                _onChanged(bytes);
                return;
            }
            catch (IOException) { Thread.Sleep(150); }
            catch (UnauthorizedAccessException) { Thread.Sleep(150); }
        }
    }

    /// <summary>Редакторы сохраняют по-разному (на месте или через новый файл) — берём единственный файл папки.</summary>
    private string? FindFile() => File.Exists(FilePath) ? FilePath : Directory.EnumerateFiles(Folder).FirstOrDefault();

    private static string SafeName(string title)
    {
        var s = string.Concat(title.Select(c => Array.IndexOf(System.IO.Path.GetInvalidFileNameChars(), c) >= 0 ? '_' : c)).Trim();
        return s.Length == 0 ? "Эскиз" : s;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _watcher.Dispose();
        _debounce.Dispose();
        try { Directory.Delete(Folder, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }
}
