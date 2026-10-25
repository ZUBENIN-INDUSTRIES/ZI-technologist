using System.IO;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using Wpf.Ui.Controls;
using ZiTech.App.UI.Effects;
using ZiTech.Core.Model;
using ZiTech.Storage;

namespace ZiTech.App.Views.Documents;

/// <summary>Строка окна хода: иконка «i» или «⚠» и текст.</summary>
public sealed record GenerateMessageItem(string Text, bool IsWarning, bool IsError = false)
{
    public SymbolRegular Icon => IsError ? SymbolRegular.ErrorCircle20 : IsWarning ? SymbolRegular.Warning20 : SymbolRegular.Info20;
    public Brush Brush => IsError ? Theme.Brush("Zs.Error") : IsWarning ? Theme.Brush("Zs.Warning") : Theme.Brush("Zs.Accent");
}

/// <summary>
/// Окно хода «Печать комплекта документов» (§1.5): сообщения (информация/предупреждения), полоса хода, «Отмена»;
/// по завершении — «Открыть», «Печать», «Папка». Модальное; закрытие окна во время работы = отмена.
/// </summary>
public partial class GenerateWindow : FluentWindow
{
    private readonly CancellationTokenSource _cts = new();
    private readonly TechProcess _snapshot;
    private readonly ZitAssets _assets;
    private readonly AppSettings _settings;
    private readonly string _folder;
    private readonly ExportFormats _formats;
    private ExportResult? _result;
    private bool _running = true;

    public ObservableCollection<GenerateMessageItem> Messages { get; } = [];

    private GenerateWindow(TechProcess snapshot, ZitAssets assets, AppSettings settings, string folder, ExportFormats formats)
    {
        _snapshot = snapshot;
        _assets = assets;
        _settings = settings;
        _folder = folder;
        _formats = formats;
        DataContext = this;
        InitializeComponent();
        Loaded += async (_, _) => await RunAsync();
        Closing += (_, _) => { if (_running) _cts.Cancel(); };
    }

    /// <summary>Показать окно хода и сформировать комплект. Снимок ТП и ресурсов — из потока UI до вызова.</summary>
    public static ExportResult? ShowRun(Window? owner, TechProcess snapshot, ZitAssets assets, AppSettings settings, string folder, ExportFormats formats)
    {
        var w = new GenerateWindow(snapshot, assets, settings, folder, formats);
        if (owner is { IsVisible: true }) w.Owner = owner;
        else w.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        w.ShowDialog();
        return w._result;
    }

    private async Task RunAsync()
    {
        var progress = new Progress<ExportMessage>(m =>
        {
            Messages.Add(new GenerateMessageItem(m.Text, m.IsWarning));
            MessagesList.ScrollIntoView(Messages[^1]);
        });
        try
        {
            _result = await Task.Run(() => DocumentExporter.Export(_snapshot, _assets, _settings, _folder, _formats, progress, _cts.Token));
            Finish($"Создание отчета завершено. Листов: {_result.PageCount}");
        }
        catch (OperationCanceledException)
        {
            Messages.Add(new GenerateMessageItem("Формирование отменено", true));
            Finish("Отменено");
        }
        catch (Exception ex)
        {
            Messages.Add(new GenerateMessageItem($"Ошибка: {ex.Message}", true, true));
            Finish("Не удалось сформировать комплект");
        }
    }

    private void Finish(string status)
    {
        _running = false;
        Bar.IsIndeterminate = false;
        Bar.Value = _result is null ? 0 : 100;
        StatusText.Text = status;
        CancelButton.Content = "Закрыть";
        var ok = _result is { Files.Count: > 0 };
        OpenButton.IsEnabled = ok;
        PrintButton.IsEnabled = ok;
        FolderButton.IsEnabled = ok || Directory.Exists(_folder);
    }

    private string? FirstFile(string ext) => _result?.Files.FirstOrDefault(f => f.EndsWith(ext, StringComparison.OrdinalIgnoreCase)) ?? _result?.Files.FirstOrDefault();

    private void Launch(string path, string? verb = null)
    {
        try
        {
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true, Verb = verb ?? "" });
        }
        catch (Exception ex)
        {
            Messages.Add(new GenerateMessageItem($"Не удалось выполнить действие: {ex.Message}", true));
        }
    }

    private void OnOpen(object sender, RoutedEventArgs e)
    {
        if (_result is null) return;
        foreach (var f in _result.Files) Launch(f);
    }

    private void OnPrint(object sender, RoutedEventArgs e)
    {
        // Печать — через программу, назначенную для файла (Acrobat, Excel…); нет глагола «print» — просто открыть.
        var file = FirstFile(".pdf");
        if (file is not null) Launch(file, "print");
    }

    private void OnFolder(object sender, RoutedEventArgs e)
    {
        if (FirstFile(".pdf") is { } f && File.Exists(f)) Launch("explorer.exe", null, $"/select,\"{f}\"");
        else Launch(_folder);
    }

    private void Launch(string exe, string? verb, string args)
    {
        try { Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = true }); }
        catch (Exception ex) { Messages.Add(new GenerateMessageItem($"Не удалось открыть папку: {ex.Message}", true)); }
    }

    private void OnCancel(object sender, RoutedEventArgs e)
    {
        if (_running)
        {
            _cts.Cancel();
            CancelButton.IsEnabled = false;
            StatusText.Text = "Отмена…";
        }
        else Close();
    }
}
