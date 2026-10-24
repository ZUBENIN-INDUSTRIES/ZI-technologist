using System.Collections.Concurrent;

namespace ZiTech.Kompas;

/// <summary>
/// Собственный STA-поток для COM КОМПАС: все вызовы идут по очереди в одном потоке,
/// UI не блокируется. Зависший вызов отдаёт <see cref="TimeoutException"/>, а поток помечается сломанным —
/// следующий вызов пойдёт уже в новом потоке.
/// </summary>
internal sealed class StaWorker : IDisposable
{
    private readonly BlockingCollection<Action> _queue = new();
    private readonly Thread _thread;
    private volatile bool _hung;

    public StaWorker(string name)
    {
        _thread = new Thread(Loop) { IsBackground = true, Name = name };
        _thread.SetApartmentState(ApartmentState.STA);
        _thread.Start();
    }

    /// <summary>Поток завис на вызове, превысившем таймаут.</summary>
    public bool IsHung => _hung;

    public bool IsCurrentThread => Thread.CurrentThread == _thread;

    public async Task<T> Run<T>(Func<T> work, TimeSpan timeout)
    {
        var tcs = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        _queue.Add(() =>
        {
            try { tcs.TrySetResult(work()); }
            catch (Exception ex) { tcs.TrySetException(ex); }
        });
        var done = await Task.WhenAny(tcs.Task, Task.Delay(timeout)).ConfigureAwait(false);
        if (done != tcs.Task)
        {
            _hung = true;
            throw new TimeoutException($"КОМПАС не ответил за {timeout.TotalSeconds:0} с");
        }
        return await tcs.Task.ConfigureAwait(false);
    }

    /// <summary>Выполнить в потоке и дождаться (для освобождения при выходе).</summary>
    public void RunSync(Action work, TimeSpan timeout)
    {
        if (_queue.IsAddingCompleted) return;
        using var done = new ManualResetEventSlim();
        _queue.Add(() => { try { work(); } catch { /* выход — ошибки не важны */ } finally { done.Set(); } });
        done.Wait(timeout);
    }

    private void Loop()
    {
        foreach (var action in _queue.GetConsumingEnumerable())
            action();
    }

    public void Dispose() => _queue.CompleteAdding();
}
