using System;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Windows;
using System.Windows.Threading;

namespace ZiTech.App.Tests.DocumentsUi;

/// <summary>
/// Одна долгоживущая STA-нить с <see cref="Application"/> для WPF-тестов. Приложение WPF бывает одно на процесс и
/// принадлежит нити, которая его создала: тест, создавший его на своей короткой нити, ломает все остальные WPF-тесты
/// («вызывающий поток не может получить доступ к объекту»). Тесты, которым нужны ресурсы приложения, идут через <see cref="Run"/>.
/// </summary>
internal static class DocumentsWpfHost
{
    private static readonly Lazy<Dispatcher> Host = new(Start);

    private static Dispatcher Start()
    {
        Dispatcher? dispatcher = null;
        Exception? error = null;
        using var ready = new ManualResetEventSlim();
        var t = new Thread(() =>
        {
            try
            {
                var app = Application.Current ?? new App();
                if (app.Resources.MergedDictionaries.Count == 0) ((App)app).InitializeComponent();
                dispatcher = Dispatcher.CurrentDispatcher;
            }
            catch (Exception e) { error = e; }
            ready.Set();
            if (error is null) Dispatcher.Run();
        }) { IsBackground = true, Name = "WPF test host" };
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
        ready.Wait();
        if (error is not null) ExceptionDispatchInfo.Capture(error).Throw();
        return dispatcher!;
    }

    /// <summary>Выполнить действие в нити приложения; исключение действия передаётся тесту.</summary>
    public static void Run(Action action)
    {
        Exception? error = null;
        Host.Value.Invoke(() =>
        {
            try { action(); }
            catch (Exception e) { error = e; }
        });
        if (error is not null) ExceptionDispatchInfo.Capture(error).Throw();
    }

    /// <summary>Крутить сообщения, пока условие не выполнится (или не истечёт время).</summary>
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
}
