using System.Windows.Interop;
using System.Windows.Threading;
using ZiTech.App.Shell;
using ZiTech.Core.Drawings;
using ZiTech.Storage;

namespace ZiTech.App.Views.Kompas;

/// <summary>
/// «Обновлять размеры каждые N мин» (<see cref="AppSettings.KompasSyncMinutes"/>, 0 — выкл.): то же, что «Обновить из КОМПАС»,
/// для активного документа, если в нём есть ссылки. Не идёт параллельно с другим обращением к КОМПАС и пока открыто
/// модальное окно; без изменений — тишина.
/// </summary>
public sealed class KompasSyncTimer : IDisposable
{
    private readonly DrawingLinks _links;
    private readonly IShell _shell;
    private readonly DispatcherTimer _timer;

    public KompasSyncTimer(DrawingLinks links, IShell shell)
    {
        _links = links;
        _shell = shell;
        _timer = new DispatcherTimer(DispatcherPriority.Background);
        _timer.Tick += async (_, _) => await TickAsync();
    }

    /// <summary>Таймер запущен.</summary>
    public bool IsRunning => _timer.IsEnabled;

    public TimeSpan Interval => _timer.Interval;

    /// <summary>Модальное окно открыто (тесты подменяют).</summary>
    public Func<bool> IsModal { get; set; } = () => ComponentDispatcher.IsThreadModal;

    /// <summary>Применить интервал из настроек: 0 и меньше — остановить.</summary>
    public void Apply(int minutes)
    {
        _timer.Stop();
        if (minutes <= 0) return;
        _timer.Interval = TimeSpan.FromMinutes(minutes);
        _timer.Start();
    }

    /// <summary>Одно срабатывание. null — пропущено (нет документа или ссылок, занято, модальное окно).</summary>
    public async Task<SyncOutcome?> TickAsync()
    {
        if (_links.IsBusy || IsModal()) return null;
        if (_shell.ActiveDocument is not { IsReadOnly: false } doc) return null;
        if (DimensionSync.FindLinks(doc.Process).Count == 0) return null;
        try { return await _links.SyncAsync(doc, quiet: true); }
        catch (Exception ex)
        {
            _shell.Log($"КОМПАС: обновление размеров не удалось: {ex.Message}", MessageSeverity.Warning);
            return null;
        }
    }

    public void Dispose() => _timer.Stop();
}
