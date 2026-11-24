using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Wpf.Ui.Controls;
using ZiTech.App.Shell;
using ZiTech.Kompas;

namespace ZiTech.App.Views.Kompas;

/// <summary>
/// Команды КОМПАС для активного документа. Работа с КОМПАС идёт в его потоке; модель меняется в UI-потоке
/// одной командой <see cref="ZiTech.Core.Editing.IEditCommand"/> через <see cref="ViewModels.DocumentViewModel.Execute"/>.
/// </summary>
public sealed class KompasController(IKompasBridge bridge, IShell shell)
{
    public const string FileFilter = "Документы КОМПАС-3D (*.m3d;*.cdw)|*.m3d;*.cdw|Деталь (*.m3d)|*.m3d|Чертёж (*.cdw)|*.cdw";

    public IKompasBridge Bridge => bridge;

    public bool HasDocument => shell.ActiveDocument is { IsReadOnly: false };

    public async Task<bool> ConnectAsync()
    {
        if (!CheckInstalled()) return false;
        shell.Log("КОМПАС: подключение…");
        var ok = await bridge.ConnectAsync(true);
        shell.Log(ok ? bridge.StatusText : $"КОМПАС: {bridge.LastError}", ok ? MessageSeverity.Info : MessageSeverity.Error);
        return ok;
    }

    /// <summary>«Взять данные из КОМПАС»: <paramref name="path"/> null — из активного документа КОМПАС.</summary>
    public async Task<bool> TakeDataAsync(string? path)
    {
        if (!CheckInstalled()) return false;
        var doc = shell.ActiveDocument;
        if (doc is null) return false;

        shell.Log(path is null ? "КОМПАС: чтение активного документа…" : $"КОМПАС: чтение {System.IO.Path.GetFileName(path)}…");
        var info = path is null ? await bridge.ReadActiveAsync() : await bridge.ReadFileAsync(path);
        if (info is null)
        {
            shell.Log($"КОМПАС: {bridge.LastError}", MessageSeverity.Error);
            shell.Dialogs.Error(bridge.LastError ?? "Не удалось прочитать документ КОМПАС.", "КОМПАС-3D");
            return false;
        }

        var plan = KompasImport.Plan(doc.Process, info);
        if (!plan.HasChanges)
        {
            shell.Dialogs.Info("Данные в ТП уже совпадают с документом КОМПАС.", "КОМПАС-3D");
            return false;
        }
        if (!shell.Dialogs.Confirm(Preview(plan), "Взять данные из КОМПАС")) return false;
        if (!doc.Execute(plan.Command)) return false;
        shell.Log($"КОМПАС: взяты данные из {System.IO.Path.GetFileName(info.Path)} ({plan.Changes.Count} пол.)");
        return true;
    }

    /// <summary>Текст предпросмотра: что заменится.</summary>
    public static string Preview(KompasImportPlan plan)
    {
        var sb = new StringBuilder();
        var name = string.IsNullOrEmpty(plan.Source.Path) ? "документа КОМПАС" : System.IO.Path.GetFileName(plan.Source.Path);
        sb.AppendLine($"Из {name} будут заполнены поля ТП:");
        sb.AppendLine();
        foreach (var c in plan.Changes)
            sb.AppendLine(c.OldValue.Length == 0 ? $"• {c.Field}: {c.NewValue}" : $"• {c.Field}: «{c.OldValue}» → «{c.NewValue}»");
        sb.AppendLine();
        sb.Append("Продолжить? Отменить можно через «Отменить» (Ctrl+Z).");
        return sb.ToString();
    }

    /// <summary>«Открыть в КОМПАС»: файл модели/чертежа из исходных данных ТП, иначе — выбор файла.</summary>
    public async Task OpenInKompasAsync()
    {
        if (!CheckInstalled()) return;
        var src = shell.ActiveDocument?.Process.Source;
        var path = src?.Models.Concat(src.Drawings).Select(a => a.OriginalPath)
            .FirstOrDefault(p => !string.IsNullOrWhiteSpace(p) && System.IO.File.Exists(p))
            ?? shell.Dialogs.OpenFile(FileFilter);
        if (path is null) return;
        await bridge.OpenInKompasAsync(path);
        if (bridge.LastError is { } err) shell.Log($"КОМПАС: {err}", MessageSeverity.Error);
        else shell.Log($"КОМПАС: открыт {System.IO.Path.GetFileName(path)}");
    }

    private bool CheckInstalled()
    {
        if (bridge.IsAvailable) return true;
        shell.Dialogs.Info("КОМПАС-3D не найден. Установите КОМПАС-3D, чтобы брать данные из моделей и чертежей; остальная программа работает без него.", "КОМПАС-3D");
        return false;
    }
}

/// <summary>Вкладка ленты «КОМПАС».</summary>
internal sealed class KompasRibbon(KompasController kompas, IShell shell, DrawingLinks links,
    ZiTech.App.Views.Settings.SettingsApplier? settings = null) : IRibbonContributor
{
    public IEnumerable<RibbonItem> GetItems()
    {
        const string tab = RibbonTabs.Kompas;
        if (!kompas.Bridge.IsAvailable)
        {
            yield return new RibbonItem(tab, "КОМПАС-3D", "КОМПАС-3D не найден", SymbolRegular.PlugDisconnected24,
                new ShellCommand(() => kompas.ConnectAsync().Forget(shell)))
            { Id = "kompas.notFound", ToolTip = "КОМПАС-3D не установлен — связь с ним недоступна" };
            yield break;
        }
        yield return new RibbonItem(tab, "Связь", "Подключить", SymbolRegular.PlugConnected24,
            new ShellCommand(() => kompas.ConnectAsync().Forget(shell)))
        { Id = "kompas.connect", Order = 0, ToolTip = "Подключиться к запущенному КОМПАС-3D или запустить его" };
        yield return new RibbonItem(tab, "Данные", "Из активного документа", SymbolRegular.ArrowDownload24,
            new ShellCommand(() => kompas.TakeDataAsync(null).Forget(shell), () => kompas.HasDocument))
        {
            Id = "kompas.takeActive", Order = 10,
            ToolTip = "Взять обозначение, наименование, материал и массу из открытой в КОМПАС детали или чертежа",
        };
        yield return new RibbonItem(tab, "Данные", "Из файла…", SymbolRegular.DocumentArrowDown24,
            new ShellCommand(() =>
            {
                var path = shell.Dialogs.OpenFile(KompasController.FileFilter);
                if (path is not null) kompas.TakeDataAsync(path).Forget(shell);
            }, () => kompas.HasDocument))
        {
            Id = "kompas.takeFile", Order = 11,
            ToolTip = "Взять обозначение, наименование, материал и массу из файла .m3d или .cdw",
        };
        yield return new RibbonItem(tab, "Размеры", "Размер из КОМПАС", SymbolRegular.Ruler24,
            new ShellCommand(() => links.InsertSelectedAsync().Forget(shell), () => kompas.HasDocument))
        {
            Id = "kompas.selectedDimension", Order = 15,
            ToolTip = "Вставить выделенный в КОМПАС размер в текст выбранного перехода — ссылкой на чертёж",
        };
        yield return new RibbonItem(tab, "Размеры", "Обновить из КОМПАС", SymbolRegular.ArrowSync24,
            new ShellCommand(() => { if (shell.ActiveDocument is { } d) links.SyncAsync(d).Forget(shell); }, () => kompas.HasDocument))
        {
            Id = "kompas.syncDimensions", Order = 16,
            ToolTip = "Сверить размеры-ссылки ТП с чертежами КОМПАС: обновить значения, отметить потерянные, переснять эскизы",
        };
        // Вставка эскиза — «Из КОМПАС» на эскизе операции/перехода; тумблер решает, брать ли рамку и основную надпись
        yield return new RibbonItem(tab, "Эскиз", "Без рамки", SymbolRegular.CropInterim24,
            new ShellCommand(() =>
            {
                if (settings is not null) settings.Change(s => s.KompasNoFrame = !s.KompasNoFrame);
                else links.NoFrame = !links.NoFrame;
                shell.Log(links.NoFrame ? "КОМПАС: эскиз из чертежа — без рамки и основной надписи." : "КОМПАС: эскиз из чертежа — лист целиком.", MessageSeverity.Info);
            }))
        {
            Id = "kompas.noFrame", Order = 17, IsToggle = true, IsChecked = () => links.NoFrame,
            ToolTip = "Эскиз из чертежа КОМПАС — только виды и технические требования, без рамки и основной надписи",
        };
        yield return new RibbonItem(tab, "Файл", "Открыть в КОМПАС", SymbolRegular.Open24,
            new ShellCommand(() => kompas.OpenInKompasAsync().Forget(shell)))
        { Id = "kompas.open", Order = 20, ToolTip = "Открыть модель или чертёж ТП в КОМПАС-3D" };
    }
}

/// <summary>«КОМПАС: подключён / не подключён / не найден» в строке состояния.</summary>
internal sealed class KompasStatusItem(IKompasBridge bridge) : IStatusBarItemProvider
{
    public string Id => "kompas.status";
    public int Order => 50;

    public FrameworkElement Create(IShell shell)
    {
        var dot = new Ellipse { Width = 8, Height = 8, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
        var text = new System.Windows.Controls.TextBlock();
        if (Application.Current?.TryFindResource("ZsStatusText") is Style st) text.Style = st;
        var panel = new StackPanel { Orientation = Orientation.Horizontal, Children = { dot, text } };

        void Update()
        {
            text.Text = bridge.StatusText;
            var key = bridge.IsConnected ? "Zs.Success" : bridge.IsAvailable ? "Zs.TextSecondary" : "Zs.Warning";
            dot.SetResourceReference(Shape.FillProperty, key);
            panel.ToolTip = bridge.LastError;
        }
        void OnChanged(object? s, EventArgs e) => panel.Dispatcher.BeginInvoke(Update);
        bridge.StateChanged += OnChanged;
        panel.Loaded += (_, _) => Update();
        Update();
        return panel;
    }
}

internal static class TaskExtensions
{
    /// <summary>Запустить без ожидания; неожиданная ошибка — в «Сообщения», а не крах окна.</summary>
    public static async void Forget(this Task task, IShell shell)
    {
        try { await task; }
        catch (Exception ex) { shell.Log($"КОМПАС: {ex.Message}", MessageSeverity.Error); }
    }
}
