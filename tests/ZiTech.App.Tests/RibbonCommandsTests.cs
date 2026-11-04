using System.IO;
using Microsoft.Extensions.DependencyInjection;
using ZiTech.App.Shell;
using ZiTech.App.ViewModels;
using ZiTech.App.Views.Calc;
using ZiTech.App.Views.Documents;
using ZiTech.App.Views.Help;
using ZiTech.Core.Editing;
using ZiTech.Core.Model;
using ZiTech.Storage;

namespace ZiTech.App.Tests;

/// <summary>Кнопки расчётов («Техпроцесс → Расчёт», контекстные «Режимы», «Нормирование»), «Справка» и «Предпросмотр» (F5) делают своё дело.</summary>
[Collection(WpfCollection.Name)]
public sealed class RibbonCommandsTests(WpfApp wpf) : IDisposable
{
    private readonly DocumentViewModel _doc = new(TechProcess.CreateNew(), new ZitAssets(), null, null, null);
    public void Dispose() => _doc.Dispose();

    private sealed class PanelShell(DocumentViewModel doc) : IShell
    {
        public bool RightPanelVisible { get; set; }
        public DocumentViewModel? ActiveDocument => doc;
        public event EventHandler? ActiveDocumentChanged { add { } remove { } }
        public IReadOnlyList<DocumentViewModel> Documents => [doc];
        public IDialogService Dialogs => throw new NotSupportedException();
        public DocumentViewModel NewDocument() => throw new NotSupportedException();
        public DocumentViewModel? OpenFile(string path) => null;
        public DocumentViewModel OpenProcess(TechProcess process, ZitAssets assets, string? path, bool markDirty) => throw new NotSupportedException();
        public bool Save(DocumentViewModel d) => false;
        public bool SaveAs(DocumentViewModel d) => false;
        public bool CloseDocument(DocumentViewModel d) => false;
        public void ShowHome() { }
        public void ShowToolTab(string id, string title, Func<System.Windows.FrameworkElement> create) { }
        public List<(string Text, MessageSeverity Severity)> Messages { get; } = [];
        public void Log(string text, MessageSeverity severity = MessageSeverity.Info) => Messages.Add((text, severity));
    }

    [Fact]
    public void Calc_buttons_open_modes_of_selected_step_and_norm_of_selected_node()
    {
        var op = new Operation();
        var step = new Step();
        var comment = new Comment();
        _doc.Execute(ProcessOps.AddOperation(op));
        _doc.Execute(ProcessOps.AddStep(op.Id, step));
        _doc.Execute(ProcessOps.AddComment(op.Id, comment));
        var shell = new PanelShell(_doc);
        var selected = new List<string>();
        var ribbon = new CalcRibbon(shell, [new ModesTabProvider(), new NormTabProvider()]) { SelectTab = t => { selected.Add(t); return true; } };
        var items = ribbon.GetItems().ToDictionary(i => i.Id);
        Assert.Equal(RibbonTabs.ContextStep, items["context.step.modes"].Tab);
        Assert.Equal(RibbonTabs.ContextOperation, items["context.operation.norm"].Tab);

        _doc.SelectedObject = step;
        Assert.True(items["context.step.modes"].Command.CanExecute(null));
        items["context.step.modes"].Command.Execute(null);
        items["context.operation.norm"].Command.Execute(null);
        Assert.Equal(["Режимы", "Трудовое нормирование"], selected);
        Assert.Same(step, _doc.SelectedObject);

        _doc.SelectedObject = comment;   // у комментария нет ни режимов, ни нормирования
        Assert.False(items["context.step.modes"].Command.CanExecute(null));
        items["context.operation.norm"].Command.Execute(null);
        Assert.Same(_doc.Process, _doc.SelectedObject);
        Assert.Equal("Трудовое нормирование", selected[^1]);
    }

    [Fact]
    public void Blank_and_kim_button_opens_source_data_and_resources_group_adds_to_the_selected_operation()
    {
        var op = new Operation { Name = "Токарная" };
        var step = new Step();
        _doc.Execute(ProcessOps.AddOperation(op));
        _doc.Execute(ProcessOps.AddStep(op.Id, step));
        var shell = new PanelShell(_doc);
        var selected = new List<string>();

        // «Техпроцесс → Расчёт → Заготовка»: «Исходные данные» ТП с таблицей материалов
        var calc = new CalcRibbon(shell, [new ModesTabProvider(), new NormTabProvider(),
            new ZiTech.App.Views.SourceData.SourceDataTabProvider(new ServiceCollection().BuildServiceProvider())])
        { SelectTab = t => { selected.Add(t); return true; } };
        var blank = calc.GetItems().Single(i => i.Id == "calc.blank");
        Assert.Equal((RibbonTabs.Process, "Расчёт", "Заготовка"), (blank.Tab, blank.Group, blank.Label));
        _doc.SelectedObject = step;
        blank.Command.Execute(null);
        Assert.Equal("Исходные данные", selected[^1]);
        Assert.Same(_doc.Process, _doc.SelectedObject);

        // «Техпроцесс → Ресурс»: оборудование, исполнитель, оснастка — к операции выбранного перехода, одной командой
        var ribbon = new ZiTech.App.Views.Navigator.ProcessRibbonContributor(shell, new ZiTech.App.Views.Navigator.NodeClipboard(useSystemClipboard: false));
        var items = ribbon.GetItems().Where(i => i.Tab == RibbonTabs.Process && i.Group == "Ресурс").ToDictionary(i => i.Id);
        Assert.Equal(["process.addEquipment", "process.addWorker", "process.addTooling"], items.Keys);
        foreach (var item in items.Values) Assert.NotNull(ZiTech.App.UI.Hints.UiHints.Get(item.HintKey!));

        _doc.SelectedObject = _doc.Process;
        Assert.False(items["process.addWorker"].Command.CanExecute(null));       // операции нет — некуда
        _doc.SelectedObject = step;
        Assert.True(items["process.addWorker"].Command.CanExecute(null));
        items["process.addEquipment"].Command.Execute(null);
        items["process.addWorker"].Command.Execute(null);
        items["process.addTooling"].Command.Execute(null);
        Assert.Equal((1, 1, 1), (op.Equipment.Count, op.Workers.Count, op.Tooling.Count));
        Assert.Same(op.Tooling[0], _doc.SelectedObject);                         // новый ресурс выбран — открыты его атрибуты
        _doc.Undo();
        Assert.Empty(op.Tooling);
    }

    [Fact]
    public void Recalculate_all_button_recalculates_in_one_undo_step_and_logs_skipped_steps()
    {
        var op = new Operation { Name = "Токарная" };
        var full = new Step { Number = "1" };
        full.Mode.Kind = ZiTech.Core.Calc.ModeKinds.Turning;
        foreach (var (k, v) in new[] { ("D", 40.0), ("n", 500.0), ("So", 0.2), ("L", 97.0), ("l1", 3.0), ("i", 1.0) })
            ZiTech.Core.Calc.CuttingCalculator.Set(full.Mode, k, v);
        var empty = new Step { Number = "2" };
        empty.Mode.Kind = ZiTech.Core.Calc.ModeKinds.Turning;
        _doc.Execute(ProcessOps.AddOperation(op));
        _doc.Execute(ProcessOps.AddStep(op.Id, full));
        _doc.Execute(ProcessOps.AddStep(op.Id, empty));
        var shell = new PanelShell(_doc);
        var button = new CalcRibbon(shell, []).GetItems().Single(i => i.Id == "process.recalcAll");
        Assert.Equal((RibbonTabs.Process, "Расчёт", "Пересчитать всё"), (button.Tab, button.Group, button.Label));
        Assert.NotNull(ZiTech.App.UI.Hints.UiHints.Get("ribbon.process.recalcAll"));

        button.Command.Execute(null);

        // Sм = 0,2·500 = 100 мм/мин; То = (97 + 3)·1 / 100 = 1 мин
        Assert.Equal(1.0, ZiTech.Core.Calc.CuttingCalculator.Get(full.Mode, "To"));
        var warning = Assert.Single(shell.Messages, m => m.Severity == MessageSeverity.Warning);
        Assert.Contains(op.Number, warning.Text);   // номер дала автонумерация
        Assert.Contains("переход 2", warning.Text);
        _doc.Undo();
        Assert.Null(ZiTech.Core.Calc.CuttingCalculator.Get(full.Mode, "To"));
        _doc.Undo();   // следующий шаг отмены — уже добавление перехода, не часть пересчёта
        Assert.Single(op.Children);
    }

    [Fact]
    public void Editor_tab_selector_picks_tab_by_header_in_visible_tab_control()
    {
        wpf.Run(() =>
        {
            var tabs = new System.Windows.Controls.TabControl();
            tabs.Items.Add(new System.Windows.Controls.TabItem { Header = "Свойства", Content = new System.Windows.Controls.TextBlock() });
            var target = new System.Windows.Controls.TabItem { Header = "Режимы", Content = new System.Windows.Controls.TextBlock() };
            tabs.Items.Add(target);
            var host = new System.Windows.Window { Content = tabs, Width = 400, Height = 300 };
            host.Show();
            try
            {
                host.UpdateLayout();
                Assert.True(EditorTabSelector.Select(host, "Режимы"));
                Assert.Same(target, tabs.SelectedItem);
                Assert.False(EditorTabSelector.Select(host, "Нет такой"));
            }
            finally { host.Close(); }
        });
    }

    [Fact]
    public void About_text_has_version_and_manual_path()
    {
        var dir = Path.Combine(Path.GetTempPath(), "zitech-about-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var readme = Path.Combine(dir, "README.txt");
            File.WriteAllText(readme, "руководство");
            var text = AboutInfo.Text(dir);
            Assert.Contains("ZI-технолог " + AboutInfo.Version, text);
            Assert.Matches(@"\d+\.\d+", AboutInfo.Version);
            Assert.Contains(readme, text);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task Preview_button_F5_opens_right_panel_and_rebuilds_now()
    {
        var shell = new PanelShell(_doc);
        var hub = new PreviewHub();
        using var vm = new PreviewViewModel(_doc, new AppSettings(), TimeSpan.FromSeconds(30));
        hub.Register(vm);
        var before = vm.LastBuild;
        var item = new DocumentsRibbon(shell, new DocumentsController(shell, new AppSettings()), hub)
            .GetItems().Single(i => i.Id == "documents.preview");
        Assert.Equal(System.Windows.Input.Key.F5, item.Gesture?.Key);

        item.Command.Execute(null);
        Assert.True(shell.RightPanelVisible);
        Assert.NotSame(before, vm.LastBuild);
        // Сборка без паузы (пауза задана 30 с): листы готовы почти сразу.
        await vm.LastBuild.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.NotEmpty(vm.Pages);
    }
}
