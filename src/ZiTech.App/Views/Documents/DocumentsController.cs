using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Wpf.Ui.Controls;
using ZiTech.App.Shell;
using ZiTech.App.ViewModels;
using ZiTech.Core.Model;
using ZiTech.Documents;
using ZiTech.Storage;

namespace ZiTech.App.Views.Documents;

/// <summary>«Сформировать»: куда писать, снимок ТП, окно хода, сообщения в нижней панели.</summary>
public sealed class DocumentsController(IShell shell, AppSettings settings)
{
    /// <summary>Ключ в <see cref="AppSettings.Extra"/>: какие форматы выдавать по кнопке «Сформировать».</summary>
    public const string FormatsKey = "documents.formats";

    /// <summary>Форматы по умолчанию (настройка) — PDF, если не задано иное.</summary>
    public ExportFormats DefaultFormats
    {
        get
        {
            if (!settings.Extra.TryGetValue(FormatsKey, out var v)) return ExportFormats.Pdf;
            var f = ExportFormats.None;
            if (v.Contains("pdf", StringComparison.OrdinalIgnoreCase)) f |= ExportFormats.Pdf;
            if (v.Contains("xlsx", StringComparison.OrdinalIgnoreCase)) f |= ExportFormats.Xlsx;
            return f == ExportFormats.None ? ExportFormats.Pdf : f;
        }
    }

    /// <summary>Папка для файлов: рядом с .zit; у несохранённого ТП — по выбору пользователя (null — отмена).</summary>
    public string? ChooseFolder(DocumentViewModel doc)
    {
        if (doc.FilePath is { } path && Path.GetDirectoryName(path) is { Length: > 0 } dir) return dir;
        var initial = string.IsNullOrWhiteSpace(settings.DefaultFolder) ? null : settings.DefaultFolder;
        var file = shell.Dialogs.SaveFile("Комплект документов (*.pdf)|*.pdf", DocumentSetBuilder.DefaultFileName(doc.Process, ".pdf"), initial);
        return file is null ? null : Path.GetDirectoryName(file);
    }

    /// <summary>Сформировать комплект активного документа. Окно хода модальное.</summary>
    public void Generate(DocumentViewModel? doc, ExportFormats? formats = null)
    {
        if (doc is null) return;
        var f = formats ?? DefaultFormats;
        if (ChooseFolder(doc) is not { } folder) return;
        if (doc.Process.Cards.Cards.Count == 0)
        {
            shell.Dialogs.Info("В комплекте нет ни одной карты. Добавьте шаблон на вкладке «Комплект карт».");
            return;
        }
        settings.Extra[FormatsKey] = string.Join('+', new[] { f.HasFlag(ExportFormats.Pdf) ? "pdf" : null, f.HasFlag(ExportFormats.Xlsx) ? "xlsx" : null }.Where(x => x != null));
        var snapshot = DocumentExporter.Snapshot(doc.Process);
        var assets = DocumentExporter.Snapshot(doc.Assets);
        var result = GenerateWindow.ShowRun(Application.Current?.MainWindow, snapshot, assets, settings, folder, f);
        if (result is not null)
            shell.Log($"Комплект документов сформирован ({result.PageCount} л.): {string.Join(", ", result.Files.Select(Path.GetFileName))}");
    }
}

/// <summary>
/// Группа «Карты» вкладки «Техпроцесс» (последняя): «Сформировать ▾» (Ctrl+P; меню — XLSX, PDF и XLSX), «Предпросмотр» (F5) («Комплект карт» — значок боковой панели);
/// «Сформировать карты (PDF)» — в панели быстрого доступа (на вкладке не повторяется).
/// </summary>
public sealed class DocumentsRibbon(IShell shell, DocumentsController controller, PreviewHub hub) : IRibbonContributor
{
    public IEnumerable<RibbonItem> GetItems()
    {
        const string tab = RibbonTabs.Process;
        var has = () => shell.ActiveDocument is not null;
        RibbonItem Item(string label, ExportFormats? f, string id, SymbolRegular icon) =>
            new(tab, "Карты", label, icon, new ShellCommand(() => controller.Generate(shell.ActiveDocument, f), has)) { Id = id };

        yield return Item("Сформировать карты (PDF)", ExportFormats.Pdf, "documents.generate.pdf", SymbolRegular.DocumentPdf24) with
        {
            QuickAccess = 20,
            ToolTip = "Сформировать комплект карт в PDF в папку ТП",
        };
        yield return new RibbonItem(tab, "Карты", "Сформировать", SymbolRegular.DocumentPdf24,
            new ShellCommand(() => controller.Generate(shell.ActiveDocument), has))
        {
            Id = "documents.generate",
            Order = 60,   // после «Поиска» (40) и «Расчёта» (50): группа «Карты» последняя
            Gesture = new KeyGesture(Key.P, ModifierKeys.Control),
            ToolTip = "Сформировать комплект карт в форматах прошлого раза (PDF по умолчанию) в папку ТП",
            MenuItems =
            [
                Item("XLSX (Excel)", ExportFormats.Xlsx, "documents.generate.xlsx", SymbolRegular.DocumentTable24),
                Item("PDF и XLSX", ExportFormats.Pdf | ExportFormats.Xlsx, "documents.generate.both", SymbolRegular.DocumentMultiple24),
            ],
        };
        yield return new RibbonItem(tab, "Карты", "Предпросмотр", SymbolRegular.Eye24,
            new ShellCommand(ShowPreview, has))
        {
            Id = "documents.preview",
            Order = 61,
            Gesture = new KeyGesture(Key.F5),
            KeyOnly = true,   // кнопки нет: вкладка «Предпросмотр карт» уже в редакторе
            ToolTip = "Открыть вкладку «Предпросмотр карт», обновить её и показать лист выбранного объекта",
        };
    }

    /// <summary>Открыть вкладку «Предпросмотр карт» (нет окна — правую панель на «Документации») и сразу пересобрать листы активного документа.</summary>
    internal void ShowPreview()
    {
        if (shell.ActiveDocument is not { } doc) return;
        var shown = Application.Current is { } app && app.CheckAccess() && app.MainWindow is MainWindow { IsVisible: true } main && main.ShowsDocument(doc)
                    && EditorTabSelector.SelectInMainWindow(PreviewTabProvider.TabTitle);
        if (!shown) shell.ShowRightPanel(PreviewPanelProvider.PanelId);
        hub.Refresh(doc);
    }
}

/// <summary>Вкладка «Комплект карт» на корне ТП: «Карты», «Применяемость», «Лист согласования».</summary>
public sealed class CardSetTabProvider(DocumentsController controller) : IEditorTabProvider
{
    public string Id => "process.cards";
    public string Title => "Комплект карт";
    public int Order => 30;
    public bool AppliesTo(object target) => target is TechProcess;

    public FrameworkElement Create(EditorContext context)
    {
        var vm = new CardSetViewModel(context.Document, context.Shell);
        vm.Cards.Generate = () => controller.Generate(context.Document);
        var tabs = new TabControl { DataContext = vm, Style = (Style)Application.Current.FindResource("ZsPanelTabs") };
        var cards = new CardsPage { DataContext = vm.Cards };
        vm.Cards.PickTemplate = () => TemplatePickerWindow.Pick(Window.GetWindow(cards));
        tabs.Items.Add(new TabItem { Header = "Карты", Content = cards });
        tabs.Items.Add(new TabItem { Header = "Применяемость", Content = new ApplicabilityPage(vm.Applicability) });
        tabs.Items.Add(new TabItem { Header = "Лист согласования", Content = new ApprovalPage { DataContext = vm.Approval } });
        return tabs;
    }
}

/// <summary>Модели трёх подвкладок; освобождаются вместе с вкладкой.</summary>
public sealed class CardSetViewModel : IDisposable
{
    public CardSetViewModel(DocumentViewModel doc, IShell shell)
    {
        Cards = new CardsViewModel(doc, shell);
        Applicability = new ApplicabilityViewModel(doc);
        Approval = new ApprovalViewModel(doc);
    }

    public CardsViewModel Cards { get; }
    public ApplicabilityViewModel Applicability { get; }
    public ApprovalViewModel Approval { get; }

    public void Dispose()
    {
        Cards.Dispose();
        Applicability.Dispose();
        Approval.Dispose();
    }
}
