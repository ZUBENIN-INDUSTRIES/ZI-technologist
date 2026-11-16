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

/// <summary>Главное окно по макету: лента с контекстной вкладкой, дерево с ресурсами и статусами, строка пути, поиск Ctrl+K.</summary>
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
            window.Ribbon.Select(RibbonTabs.Process);
            // У «Операция» кнопок нет (эскизы и нормирование — вкладки карточки): пустая вкладка не показывается.
            doc.SelectedObject = op;
            Assert.DoesNotContain("Операция", window.Ribbon.VisibleTabs);
            Assert.Equal(RibbonTabs.Process, window.Ribbon.SelectedTab);

            doc.SelectedObject = step;
            Assert.Equal("Переход", window.Ribbon.VisibleTabs[^1]);
            Assert.Equal(RibbonTabs.Process, window.Ribbon.SelectedTab);

            // Выбрана контекстная вкладка и она исчезла — переход на появившуюся контекстную.
            window.Ribbon.Select("Переход");
            doc.SelectedObject = machine;
            Assert.Equal("Ресурс", window.Ribbon.SelectedTab);

            // Контекстных не осталось — на последнюю обычную.
            doc.SelectedObject = doc.Process;
            Assert.DoesNotContain("Ресурс", window.Ribbon.VisibleTabs);
            Assert.Equal(RibbonTabs.Process, window.Ribbon.SelectedTab);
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

    private static string? SelectedHeader(TabControl tabs) => (tabs.SelectedItem as TabItem)?.Header as string;

    private static void SelectHeader(TabControl tabs, string header) =>
        tabs.SelectedItem = tabs.Items.Cast<TabItem>().Single(t => (string)t.Header == header);

    [Fact]
    public void Card_preview_stays_selected_when_object_type_changes()
    {
        WithWindow((window, _, doc, _) =>
        {
            var (op, step, _) = Fill(doc);
            var view = Descendants(window).OfType<DocumentView>().Single();

            doc.SelectedObject = step;
            SelectHeader(view.EditorTabs, "Предпросмотр карт");
            doc.SelectedObject = op;
            Assert.Equal("Предпросмотр карт", SelectedHeader(view.EditorTabs));
            doc.SelectedObject = doc.Process;
            Assert.Equal("Предпросмотр карт", SelectedHeader(view.EditorTabs));
            doc.SelectedObject = step;
            Assert.Equal("Предпросмотр карт", SelectedHeader(view.EditorTabs));
        });
    }

    [Fact]
    public void Step_opens_on_step_text_after_other_objects_and_keeps_tab_from_step_to_step()
    {
        WithWindow((window, _, doc, _) =>
        {
            var (op, step, machine) = Fill(doc);
            var step2 = new Step { Number = "2" };
            doc.Execute(ZiTech.Core.Ops.ResourceOps.Add(op.Children, (ProcessNode)step2));
            var material = new MaterialRow { Grade = "Сталь 45" };
            doc.Process.Source.Materials.Add(material);
            var view = Descendants(window).OfType<DocumentView>().Single();

            // Операция на «Карточке» (она есть и у перехода) → переход открывается на «Текст перехода».
            doc.SelectedObject = op;
            Assert.Equal("Карточка", SelectedHeader(view.EditorTabs));
            doc.SelectedObject = step;
            Assert.Equal("Текст перехода", SelectedHeader(view.EditorTabs));

            // Переход → переход: выбранная вкладка остаётся.
            SelectHeader(view.EditorTabs, "Режимы");
            doc.SelectedObject = step2;
            Assert.Equal("Режимы", SelectedHeader(view.EditorTabs));

            // ТП, ресурс, материал, операция — на вкладке, которая есть и у перехода, → переход всё равно на «Текст перехода».
            foreach (var other in new object[] { doc.Process, machine, material, op })
            {
                doc.SelectedObject = other;
                var shared = view.EditorTabs.Items.Cast<TabItem>().Select(t => (string)t.Header).FirstOrDefault(h => h is "Карточка" or "Исходные данные");
                if (shared is not null) SelectHeader(view.EditorTabs, shared);
                doc.SelectedObject = step;
                Assert.Equal("Текст перехода", SelectedHeader(view.EditorTabs));
            }

            // Явный выбор после пересборки побеждает.
            doc.SelectedObject = op;
            doc.SelectedObject = step2;
            Assert.True(EditorTabSelector.Select(view, "Нормирование"));
            Assert.Equal("Нормирование", SelectedHeader(view.EditorTabs));
        });
    }

    [Fact]
    public void Right_panel_shows_sketch_and_documentation_remembers_tab_and_f5_opens_documentation()
    {
        WithWindow((window, vm, doc, sp) =>
        {
            var (op, step, machine) = Fill(doc);
            var view = Descendants(window).OfType<DocumentView>().Single();
            Assert.Null(vm.Settings.Layout.RightPanelTab);                     // первый запуск — «Документация»
            vm.RightPanelVisible = true;
            window.UpdateLayout();
            var tabs = Assert.IsType<TabControl>(view.RightPanelTabs);
            Assert.Equal(["Эскиз", "Документация"], tabs.Items.Cast<TabItem>().Select(t => (string)t.Header));
            Assert.Equal(["sketch.panel", "documents.preview"], tabs.Items.Cast<TabItem>().Select(t => (string)t.Tag));
            Assert.Equal("Документация", SelectedHeader(tabs));

            SelectHeader(tabs, "Эскиз");
            Assert.Equal("sketch.panel", vm.Settings.Layout.RightPanelTab);
            var sketch = Assert.IsType<ZiTech.App.Views.Sketches.SketchPanelView>(((TabItem)tabs.SelectedItem).Content);
            doc.SelectedObject = op;
            Assert.Same(op, sketch.ShownOperation);
            Assert.Equal("", sketch.Caption);
            doc.SelectedObject = step;
            Assert.Same(op, sketch.ShownOperation);
            Assert.StartsWith("эскиз операции", sketch.Caption);
            doc.SelectedObject = machine;
            Assert.True(sketch.IsNoTarget);
            Assert.Same(sketch, ((TabItem)tabs.SelectedItem).Content);           // вкладка не пересоздаётся

            // F5 без вкладки «Предпросмотр карт» в главном окне — правая панель на «Документации».
            vm.RightPanelVisible = false;
            var main = Application.Current.MainWindow;
            Application.Current.MainWindow = null;                             // окна с вкладкой «Предпросмотр карт» нет
            try { sp.GetServices<IRibbonContributor>().OfType<ZiTech.App.Views.Documents.DocumentsRibbon>().Single().ShowPreview(); }
            finally { Application.Current.MainWindow = main; }
            Assert.True(vm.RightPanelVisible);
            Assert.Equal("Документация", SelectedHeader(tabs));
            Assert.Equal("documents.preview", vm.Settings.Layout.RightPanelTab);
        });
    }

    [Fact]
    public void Old_settings_without_right_panel_tab_open_on_documentation()
    {
        Directory.CreateDirectory(_dir);
        var path = Path.Combine(_dir, "old.json");
        File.WriteAllText(path, """{ "Layout": { "RightPanelVisible": true, "RightPanelWidth": 400 } }""");
        var settings = ZiTech.Storage.AppSettings.Load(path);
        Assert.Null(settings.Layout.RightPanelTab);
        Assert.True(settings.Layout.RightPanelVisible);
        settings.Layout.RightPanelTab = "sketch.panel";
        settings.Save();
        Assert.Equal("sketch.panel", ZiTech.Storage.AppSettings.Load(path).Layout.RightPanelTab);
    }

    [Fact]
    public void No_left_icon_strip_bottom_panels_follow_the_mockup_and_global_search_is_in_the_ribbon()
    {
        WithWindow((window, vm, _, sp) =>
        {
            Assert.NotNull(window.SearchBox);

            // Левой полосы значков нет: Настройки и Справочники — кнопки «Сервиса», «Дерево ТП» — тумблер «Сервис → Вид»
            Assert.Null(window.FindName("Sidebar"));
            Assert.DoesNotContain(Descendants(window).OfType<Button>(),
                b => System.Windows.Automation.AutomationProperties.GetAutomationId(b).StartsWith("sidebar.", StringComparison.Ordinal));

            var bottom = Descendants(window).OfType<DocumentView>().Single();
            var panelTabs = Descendants(bottom).OfType<TabControl>().Last().Items.Cast<TabItem>().Select(t => ((string)t.Header).Split(' ')[0]).ToList();
            Assert.Equal(["Проверка", "Сообщения", "Связь"], panelTabs);
        });
    }
}
