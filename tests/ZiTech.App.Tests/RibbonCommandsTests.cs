using System.IO;
using ZiTech.App.Shell;
using ZiTech.App.ViewModels;
using ZiTech.App.Views.Calc;
using ZiTech.App.Views.Documents;
using ZiTech.App.Views.Help;
using ZiTech.Core.Editing;
using ZiTech.Core.Model;
using ZiTech.Storage;

namespace ZiTech.App.Tests;

/// <summary>Кнопки вкладок «Расчёты», «Справка» и «Предпросмотр» (F5) делают своё дело.</summary>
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
        public void Log(string text, MessageSeverity severity = MessageSeverity.Info) { }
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
        Assert.Equal(RibbonTabs.Calculations, items["calc.modes"].Tab);

        _doc.SelectedObject = step;
        Assert.True(items["calc.modes"].Command.CanExecute(null));
        items["calc.modes"].Command.Execute(null);
        items["calc.norm"].Command.Execute(null);
        Assert.Equal(["Режимы", "Трудовое нормирование"], selected);
        Assert.Same(step, _doc.SelectedObject);

        _doc.SelectedObject = comment;   // у комментария нет ни режимов, ни нормирования
        Assert.False(items["calc.modes"].Command.CanExecute(null));
        items["calc.norm"].Command.Execute(null);
        Assert.Same(_doc.Process, _doc.SelectedObject);
        Assert.Equal("Трудовое нормирование", selected[^1]);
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
