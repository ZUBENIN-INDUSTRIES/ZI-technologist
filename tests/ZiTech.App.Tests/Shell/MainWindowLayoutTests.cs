using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Extensions.DependencyInjection;
using ZiTech.App.Shell;
using ZiTech.App.ViewModels;
using ZiTech.App.Views.Document;
using ZiTech.App.Views.Navigator;
using ZiTech.Core.Editing;
using ZiTech.Core.Model;
using ZiTech.Core.Text;

namespace ZiTech.App.Tests.Shell;

/// <summary>Главное окно по макету: лента с контекстной вкладкой, дерево с ресурсами и статусами, строка пути, компоновка, Ctrl+K.</summary>
[Collection(WpfCollection.Name)]
public sealed class MainWindowLayoutTests(WpfApp wpf) : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "zitech-mw-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try { Directory.Delete(_dir, true); } catch (IOException) { }
    }

    private sealed class QuietDialogs : IDialogService
    {
        public SaveChoice AskSave(string documentTitle) => SaveChoice.Discard;
        public bool Confirm(string text, string title = "") => true;
        public void Info(string text, string title = "") { }
        public void Error(string text, string title = "") { }
        public string? OpenFile(string filter, string? initialFolder = null) => null;
        public string? SaveFile(string filter, string defaultName, string? initialFolder = null) => null;
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        yield return root;
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            foreach (var d in Descendants(VisualTreeHelper.GetChild(root, i))) yield return d;
    }

    private void WithWindow(Action<MainWindow, MainViewModel, DocumentViewModel, ServiceProvider> test)
    {
        Directory.CreateDirectory(_dir);
        wpf.Run(() =>
        {
            var services = new ServiceCollection();
            App.ConfigureServices(services, Path.Combine(_dir, "settings.json"));
            services.AddSingleton<IDialogService, QuietDialogs>();
            using var sp = services.BuildServiceProvider();
            var window = sp.GetRequiredService<MainWindow>();
            window.Left = -20000;
            window.ShowActivated = false;
            window.Show();
            try
            {
                var vm = sp.GetRequiredService<MainViewModel>();
                var doc = vm.NewDocument();
                window.UpdateLayout();
                WpfApp.PumpUntil(() => Descendants(window).OfType<DocumentView>().Any(), TimeSpan.FromSeconds(5));
                test(window, vm, doc, sp);
            }
            finally { window.Close(); }
        });
    }

    private static (Operation Op, Step Step, Equipment Machine) Fill(DocumentViewModel doc)
    {
        var step = new Step { Number = "1" };
        var machine = new Equipment { Name = "Станок", Model = "16К20" };
        var op = new Operation { Number = "005", Name = "Токарная", Children = { step }, Equipment = { machine } };
        doc.Execute(ZiTech.Core.Ops.ResourceOps.Add(doc.Process.Children, (ProcessNode)op));
        return (op, step, machine);
    }

    private static NavTreeItem TreeItem(Window w, object target) =>
        Descendants(w).OfType<ProcessNavigator>().Single().Items().First(i => ReferenceEquals(i.Target, target));

    [Fact]
    public void Ribbon_starts_with_file_and_shows_context_tab_of_selected_object()
    {
        WithWindow((window, _, doc, _) =>
        {
            var (op, step, machine) = Fill(doc);
            Assert.Equal(RibbonTabs.File, window.Ribbon.VisibleTabs[0]);
            Assert.DoesNotContain("Операция", window.Ribbon.VisibleTabs);

            // Выбор узла только показывает контекстную вкладку: текущая обычная остаётся выбранной.
            window.Ribbon.Select(RibbonTabs.Home);
            doc.SelectedObject = op;
            Assert.Equal("Операция", window.Ribbon.VisibleTabs[^1]);
            Assert.Equal(RibbonTabs.Home, window.Ribbon.SelectedTab);

            doc.SelectedObject = step;
            Assert.Equal(RibbonTabs.Home, window.Ribbon.SelectedTab);
            Assert.Contains("Переход", window.Ribbon.VisibleTabs);
            Assert.DoesNotContain("Операция", window.Ribbon.VisibleTabs);

            // Выбрана контекстная вкладка и она исчезла — переход на появившуюся контекстную.
            window.Ribbon.Select("Переход");
            doc.SelectedObject = machine;
            Assert.Equal("Ресурс", window.Ribbon.SelectedTab);

            // Контекстных не осталось — на последнюю обычную.
            doc.SelectedObject = doc.Process;
            Assert.DoesNotContain("Ресурс", window.Ribbon.VisibleTabs);
            Assert.Equal(RibbonTabs.Home, window.Ribbon.SelectedTab);
        });
    }

    [Fact]
    public void Tree_resource_node_selects_resource_and_status_icon_follows_edits()
    {
        WithWindow((window, _, doc, _) =>
        {
            var (op, step, machine) = Fill(doc);
            WpfApp.PumpUntil(() => Descendants(window).OfType<ProcessNavigator>().Single().Items().Any(i => ReferenceEquals(i.Target, machine)), TimeSpan.FromSeconds(5));

            var machineItem = TreeItem(window, machine);
            Assert.Equal(NavItemKind.Equipment, machineItem.Kind);
            Assert.Same(op, ((NavTreeItem)machineItem.Parent).Target);
            machineItem.IsSelected = true;
            Assert.Same(machine, doc.SelectedObject);
            Assert.True(machineItem.IsNew);                               // создан в этом сеансе

            Assert.Equal(NodeStatus.Incomplete, TreeItem(window, step).Status);   // пустой текст перехода
            doc.Execute(ProcessOps.SetProperty(step, nameof(Step.Text), new RichText("Точить поверхность")));
            Assert.True(WpfApp.PumpUntil(() => TreeItem(window, step).Status == NodeStatus.Ok, TimeSpan.FromSeconds(5)));
        });
    }

    [Fact]
    public void Path_bar_is_clickable_and_object_tabs_include_technology_text_and_persistent_preview()
    {
        WithWindow((window, _, doc, _) =>
        {
            var (op, step, _) = Fill(doc);
            doc.SelectedObject = step;
            var view = Descendants(window).OfType<DocumentView>().Single();
            Assert.Equal(["ТП", "005 Токарная", "1. Переход"], view.CurrentPath.Select(s => s.Label));
            var headers = view.EditorTabs.Items.Cast<TabItem>().Select(t => (string)t.Header).ToList();
            Assert.Contains("Текст технологии", headers);
            Assert.Equal("Предпросмотр карт", headers[^1]);
            var preview = view.EditorTabs.Items.Cast<TabItem>().Last();

            window.UpdateLayout();
            var link = Descendants(view).OfType<Button>().First(b => ReferenceEquals(b.Tag, op));
            link.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            Assert.Same(op, doc.SelectedObject);
            Assert.Same(preview, view.EditorTabs.Items.Cast<TabItem>().Last());     // предпросмотр не пересоздан
        });
    }

    [Fact]
    public void Layout_presets_switch_panels_and_global_search_opens_with_ctrl_k()
    {
        WithWindow((window, vm, _, sp) =>
        {
            var layout = sp.GetRequiredService<ShellLayout>();
            layout.Apply(LayoutPreset.WideEditor);
            Assert.False(vm.BottomPanelVisible);
            layout.Apply(LayoutPreset.Review);
            Assert.True(vm.BottomPanelVisible);

            Assert.NotNull(window.SearchBox);
            var registry = sp.GetRequiredService<RibbonRegistry>();
            Assert.Equal(System.Windows.Input.Key.K, registry.Find("catalogs.globalSearch")?.Gesture?.Key);

            var sidebar = Descendants(window).OfType<Button>()
                .Select(b => System.Windows.Automation.AutomationProperties.GetAutomationId(b)).Where(id => id.StartsWith("sidebar.")).ToList();
            Assert.Equal(["sidebar.tree", "sidebar.source", "sidebar.cards", "sidebar.catalogs", "sidebar.search", "sidebar.settings"], sidebar);

            var bottom = Descendants(window).OfType<DocumentView>().Single();
            var panelTabs = Descendants(bottom).OfType<TabControl>().Last().Items.Cast<TabItem>().Select(t => ((string)t.Header).Split(' ')[0]).ToList();
            Assert.Equal(["Проверка", "Сообщения", "Связь"], panelTabs);
        });
    }
}
