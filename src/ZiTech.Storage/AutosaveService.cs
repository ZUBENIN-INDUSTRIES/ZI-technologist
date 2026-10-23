using System.Text.Json;
using ZiTech.Core.Model;

namespace ZiTech.Storage;

/// <summary>Снимок открытого документа для автосохранения.</summary>
/// <param name="Id">Постоянный Id вкладки документа (не Id ТП: один ТП можно открыть дважды).</param>
/// <param name="Path">Путь к файлу; null — ещё не сохранялся.</param>
public sealed record OpenDocument(Guid Id, string? Path, string Title, TechProcess Process, ZitAssets Assets, bool IsDirty);

/// <summary>Документ, который можно восстановить после аварийного закрытия.</summary>
/// <param name="RecoveryPath">Копия .zit в папке восстановления.</param>
/// <param name="OriginalPath">Где документ лежал (null — не сохранялся).</param>
public sealed record RecoveryItem(string RecoveryPath, string? OriginalPath, string Title, DateTime SavedAt);

/// <summary>
/// Автосохранение изменённых документов в <c>%LocalAppData%\ZI-technologist\Recovery\&lt;сеанс&gt;</c>.
/// Папка сеанса держит открытым файл <c>session.lock</c>: при нормальном выходе (<see cref="Dispose"/>) папка удаляется,
/// после аварии остаётся без владельца — её и находит <see cref="FindRecoverable"/> при следующем запуске.
/// Папки живых копий программы не трогаются.
/// </summary>
public sealed class AutosaveService : IDisposable
{
    private const string LockName = "session.lock";
    private readonly string _root;
    private readonly string _session;
    private FileStream? _lock;
    private Timer? _timer;
    private readonly object _gate = new();

    public AutosaveService(string? root = null)
    {
        _root = root ?? DefaultRoot;
        _session = Path.Combine(_root, $"{DateTime.Now:yyyyMMdd-HHmmss}-{Environment.ProcessId}-{Guid.NewGuid():N}"[..40]);
    }

    public static string DefaultRoot => Path.Combine(AppSettings.LocalDataFolder, "Recovery");

    /// <summary>
    /// Сохранять каждые <paramref name="every"/>. Снимок документов берётся через <paramref name="docs"/>;
    /// если задан <paramref name="context"/> (UI-поток), весь тик выполняется в нём — модель не читается из чужого потока.
    /// </summary>
    public void Start(Func<IEnumerable<OpenDocument>> docs, TimeSpan every, SynchronizationContext? context = null)
    {
        Stop();
        _timer = new Timer(_ =>
        {
            void Tick()
            {
                try { SaveNow(docs()); }
                catch (IOException) { }               // автосохранение не должно мешать работе
                catch (UnauthorizedAccessException) { }
            }
            if (context is null) Tick();
            else context.Post(_ => Tick(), null);
        }, null, every, every);
    }

    public void Stop()
    {
        _timer?.Dispose();
        _timer = null;
    }

    /// <summary>Записать изменённые документы; копии неизменённых и закрытых — удалить.</summary>
    public void SaveNow(IEnumerable<OpenDocument> docs)
    {
        lock (_gate)
        {
            EnsureSession();
            var keep = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { LockName };
            foreach (var d in docs.Where(d => d.IsDirty))
            {
                var zit = Path.Combine(_session, d.Id.ToString("N") + ZitFile.Extension);
                ZitFile.Save(zit, d.Process, d.Assets);
                var meta = new Meta(d.Path, d.Title, DateTime.Now);
                File.WriteAllText(Path.ChangeExtension(zit, ".json"), JsonSerializer.Serialize(meta));
                keep.Add(Path.GetFileName(zit));
                keep.Add(Path.GetFileName(Path.ChangeExtension(zit, ".json")));
            }
            foreach (var f in Directory.GetFiles(_session))
                if (!keep.Contains(Path.GetFileName(f)))
                    TryDelete(f);
        }
    }

    /// <summary>Документы из папок сеансов, чьи владельцы завершились аварийно.</summary>
    public IReadOnlyList<RecoveryItem> FindRecoverable()
    {
        var result = new List<RecoveryItem>();
        foreach (var dir in OrphanSessions())
            foreach (var json in Directory.GetFiles(dir, "*.json"))
            {
                var zit = Path.ChangeExtension(json, ZitFile.Extension);
                if (!File.Exists(zit)) continue;
                try
                {
                    var m = JsonSerializer.Deserialize<Meta>(File.ReadAllText(json));
                    if (m is not null) result.Add(new RecoveryItem(zit, m.OriginalPath, m.Title, m.SavedAt));
                }
                catch (JsonException) { }
                catch (IOException) { }
            }
        return result.OrderByDescending(r => r.SavedAt).ToList();
    }

    /// <summary>Удалить все брошенные папки сеансов (после восстановления или отказа от него).</summary>
    public void DeleteRecoverable()
    {
        foreach (var dir in OrphanSessions())
            try { Directory.Delete(dir, true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
    }

    /// <summary>Только для тестов: отпустить блокировку сеанса, не удаляя файлы, — как при аварии.</summary>
    internal void SimulateCrash()
    {
        Stop();
        _lock?.Dispose();
        _lock = null;
    }

    /// <summary>Нормальный выход: остановить таймер и удалить папку своего сеанса.</summary>
    public void Dispose()
    {
        Stop();
        lock (_gate)
        {
            if (_lock is null) return;
            _lock.Dispose();
            _lock = null;
            try { Directory.Delete(_session, true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    private void EnsureSession()
    {
        if (_lock is not null) return;
        Directory.CreateDirectory(_session);
        _lock = new FileStream(Path.Combine(_session, LockName), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
    }

    private IEnumerable<string> OrphanSessions()
    {
        if (!Directory.Exists(_root)) yield break;
        foreach (var dir in Directory.GetDirectories(_root))
        {
            if (string.Equals(dir, _session, StringComparison.OrdinalIgnoreCase)) continue;
            var lockPath = Path.Combine(dir, LockName);
            if (File.Exists(lockPath))
            {
                try { using var _ = new FileStream(lockPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None); }
                catch (IOException) { continue; }    // владелец жив
                catch (UnauthorizedAccessException) { continue; }
            }
            yield return dir;
        }
    }

    private static void TryDelete(string f)
    {
        try { File.Delete(f); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private sealed record Meta(string? OriginalPath, string Title, DateTime SavedAt);
}
