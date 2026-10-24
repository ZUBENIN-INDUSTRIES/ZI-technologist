using System;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using ZiTech.App.UI.Effects;

namespace ZiTech.App.Tests;

/// <summary>
/// Все тесты, которым нужен WPF (окна, разметка, ресурсы Zs.*), — в этой коллекции. Она идёт без параллели,
/// и у неё одна фикстура: <see cref="Application"/> бывает один на процесс и принадлежит нити, которая его создала.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class WpfCollection : ICollectionFixture<WpfApp>
{
    public const string Name = "WPF";
}

/// <summary>
/// Одна долгоживущая STA-нить-диспетчер с приложением и его ресурсами. Код с окнами и элементами выполняется через
/// <see cref="Run"/>; исключение (и непрошедшая проверка) передаётся тесту.
/// </summary>
public sealed class WpfApp : IDisposable
{
    private readonly Thread _thread;
    private readonly Dispatcher _dispatcher;

    public WpfApp()
    {
        Dispatcher? dispatcher = null;
        Exception? error = null;
        using var ready = new ManualResetEventSlim();
        _thread = new Thread(() =>
        {
            try
            {
                if (Application.Current is not null)
                    throw new InvalidOperationException("Application создан в обход общей фикстуры WPF-тестов (WpfApp).");
                var app = new App { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                app.InitializeComponent();
                Theme.Apply(app);
                dispatcher = Dispatcher.CurrentDispatcher;
            }
            catch (Exception e) { error = e; }
            ready.Set();
            if (error is null) Dispatcher.Run();
        }) { IsBackground = true, Name = "WPF test host" };
        _thread.SetApartmentState(ApartmentState.STA);
        _thread.Start();
        ready.Wait();
        if (error is not null) ExceptionDispatchInfo.Capture(error).Throw();
        _dispatcher = dispatcher!;
    }

    /// <summary>Выполнить действие в нити приложения; исключение действия передаётся тесту.</summary>
    public void Run(Action action)
    {
        Exception? error = null;
        _dispatcher.Invoke(() =>
        {
            try { action(); }
            catch (Exception e) { error = e; }
        });
        if (error is not null) ExceptionDispatchInfo.Capture(error).Throw();
    }

    /// <summary>Крутить сообщения нити приложения, пока условие не выполнится (или не истечёт время). Только внутри <see cref="Run"/>.</summary>
    public static bool PumpUntil(Func<bool> done, TimeSpan timeout)
    {
        var frame = new DispatcherFrame();
        var started = DateTime.UtcNow;
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(30) };
        var ok = false;
        timer.Tick += (_, _) =>
        {
            if (done()) { ok = true; frame.Continue = false; }
            else if (DateTime.UtcNow - started > timeout) frame.Continue = false;
        };
        timer.Start();
        Dispatcher.PushFrame(frame);
        timer.Stop();
        return ok;
    }

    public void Dispose()
    {
        // Окна, оставленные упавшим тестом, закрываются вместе с диспетчером; нить фоновая — testhost не ждёт её.
        _dispatcher.InvokeShutdown();
        _thread.Join(TimeSpan.FromSeconds(10));
    }
}
