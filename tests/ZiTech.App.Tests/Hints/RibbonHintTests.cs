using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Microsoft.Extensions.DependencyInjection;
using ZiTech.App.Shell;
using ZiTech.App.UI.Hints;
using ZiTech.App.UI.Ribbon;
using ZiTech.App.ViewModels;
using ZiTech.App.Views.Navigator;
using ZiTech.Catalogs;
using ZiTech.Core.Model;
using ZiTech.Storage;

namespace ZiTech.App.Tests.Hints;

/// <summary>Подсказки кнопок ленты и меню «Добавить операцию» (таск 09: R02, R15).</summary>
[Collection(WpfCollection.Name)]
public sealed class RibbonHintTests(WpfApp wpf) : IDisposable
{
    private readonly string _dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "zitech-rhint-" + Guid.NewGuid().ToString("N"))).FullName;
    public void Dispose() { try { Directory.Delete(_dir, true); } catch (IOException) { } }

    private (IReadOnlyList<RibbonTabModel> Tabs, IReadOnlyList<RibbonContextTabModel> Context) Compose() =>
        (Full().Tabs, Full().Context);

    private (IReadOnlyList<RibbonTabModel> Tabs, IReadOnlyList<RibbonContextTabModel> Context, IReadOnlyList<RibbonItem> Quick) Full()
    {
        IReadOnlyList<RibbonTabModel> tabs = [];
        IReadOnlyList<RibbonContextTabModel> context = [];
        IReadOnlyList<RibbonItem> quick = [];
        wpf.Run(() =>
        {
            var services = new ServiceCollection();
            App.ConfigureServices(services, Path.Combine(_dir, "settings.json"));
            using var sp = services.BuildServiceProvider();
            var ctx = RibbonModel.ContextTabs(sp.GetServices<IRibbonContextContributor>());
            var contributors = sp.GetServices<IRibbonContributor>().ToList();
            tabs = RibbonModel.Build(contributors, ctx);
            context = RibbonModel.BuildContext(contributors, ctx);
            quick = RibbonModel.QuickAccess(contributors);
        });
        return (tabs, context, quick);
    }

    [Fact]
    public void Every_ribbon_item_has_a_hint_text_that_is_not_just_its_label()
    {
        var (tabs, context, quick) = Full();
        var items = RibbonModel.AllItems(tabs.SelectMany(t => t.Groups).Concat(context.SelectMany(t => t.Groups))).Concat(quick).ToList();
        items.AddRange(items.Where(i => i.DynamicMenu is not null && i.Tab == RibbonTabs.Service).SelectMany(i => i.DynamicMenu!()).ToList());   // «▾» путей: «Сейчас», «По умолчанию»
        Assert.True(items.Count > 50);
        foreach (var item in items)
        {
            var text = UiHints.Get(item.HintKey!);
            Assert.True(text is not null, $"нет подсказки для {item.HintKey} («{item.Label}»)");
            Assert.False(string.IsNullOrWhiteSpace(text!.Title), item.HintKey);
            Assert.False(string.IsNullOrWhiteSpace(text.Body), item.HintKey);
            Assert.NotEqual(item.Label.TrimEnd('…'), text.Body.TrimEnd('.'), StringComparer.OrdinalIgnoreCase);
            Assert.True(text.Body.Length > item.Label.Length + 10, $"{item.HintKey}: текст короче подписи");
        }
        // и наоборот: нет текстов для кнопок, которых нет
        var known = items.Select(i => i.HintKey).ToHashSet();
        var extra = UiHints.All.Keys.Where(k => k.StartsWith("ribbon.", StringComparison.Ordinal)
            && !k.StartsWith("ribbon.tab", StringComparison.Ordinal) && k != "ribbon.more" && k != "ribbon.group" && k != "ribbon.process.addSuggested" && k != "ribbon.process.addBlankOperation" && !known.Contains(k)).ToList();
        Assert.Empty(extra);
    }

    [Fact]
    public void Ribbon_buttons_take_hint_key_and_shortcut_from_the_item()
    {
        var (tabs, context) = Compose();
        wpf.Run(() =>
        {
            var bar = new RibbonBar(tabs, context);
            var host = new Window { Content = bar, Width = 1400, Height = 300 };
            host.Show();
            try
            {
                host.UpdateLayout();
                bar.Select(RibbonTabs.File);
                host.UpdateLayout();
                var save = Walk(bar).OfType<Button>().First(b => Hint.GetKey(b) == "ribbon.file.saveAs");
                Assert.Equal("ribbon.file.saveAs", AutomationProperties.GetAutomationId(save));
                Assert.Equal("Ctrl+Shift+S", Hint.GetShortcut(save));
                Assert.Equal("Сохранить как", AutomationProperties.GetName(save));
                foreach (var tab in tabs.Select(t => t.Name))
                {
                    bar.Select(tab);
                    host.UpdateLayout();
                    foreach (var b in Walk(bar).OfType<ButtonBase>().Where(b => b.TemplatedParent is not ComboBox))   // стрелка списка — часть поля
                        Assert.True(Hint.GetKey(b) is not null, $"кнопка без ключа на вкладке {tab}: {AutomationProperties.GetName(b)}");
                }
            }
            finally { host.Close(); }
        });
    }

    [Fact]
    public void Context_tabs_buttons_have_hint_keys_too()
    {
        var (tabs, context) = Compose();
        wpf.Run(() =>
        {
            var bar = new RibbonBar(tabs, context);
            var host = new Window { Content = bar, Width = 1400, Height = 300 };
            host.Show();
            try
            {
                foreach (var ctx in context)
                {
                    bar.SetContext(ctx.Tab.Id switch
                    {
                        "context.operation" => new Operation(),
                        "context.step" => new Step(),
                        "context.resource" => new Equipment(),
                        _ => new MaterialRow(),
                    });
                    Assert.Contains(ctx.Tab.Title, bar.VisibleTabs);
                    bar.Select(ctx.Tab.Title);
                    host.UpdateLayout();
                    var buttons = Walk(bar).OfType<ButtonBase>().Where(b => b is Button && b.IsVisible).ToList();
                    Assert.True(buttons.Count >= ctx.Groups.Sum(g => g.Items.Count), ctx.Tab.Title);
                    foreach (var b in buttons.Where(b => AutomationProperties.GetName(b) != ctx.Tab.Title))
                        Assert.True(Hint.GetKey(b) is { } k && UiHints.Get(k) is not null, $"{ctx.Tab.Title}: {AutomationProperties.GetName(b)}");
                }
            }
            finally { host.Close(); }
        });
    }

    internal static IEnumerable<DependencyObject> Walk(DependencyObject root)
    {
        yield return root;
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            foreach (var c in Walk(VisualTreeHelper.GetChild(root, i))) yield return c;
    }

    private sealed class DocShell(DocumentViewModel doc) : IShell
    {
        public DocumentViewModel? ActiveDocument => doc;
        public event EventHandler? ActiveDocumentChanged { add { } remove { } }
        public IReadOnlyList<DocumentViewModel> Documents => [doc];
        public IDialogService Dialogs { get; } = new ConfirmDialogs();
        public DocumentViewModel NewDocument() => throw new NotSupportedException();
        public DocumentViewModel? OpenFile(string path) => null;
        public DocumentViewModel OpenProcess(TechProcess process, ZitAssets assets, string? path, bool markDirty) => throw new NotSupportedException();
        public bool Save(DocumentViewModel d) => false;
        public bool SaveAs(DocumentViewModel d) => false;
        public bool CloseDocument(DocumentViewModel d) => false;
        public void ShowHome() { }
        public void ShowToolTab(string id, string title, Func<FrameworkElement> create) { }
        public void Log(string text, MessageSeverity severity = MessageSeverity.Info) { }
    }

    [Fact]
    public void Add_operation_menu_is_built_on_open_and_starts_with_suggested_next_operations()
    {
        var p = TechProcess.CreateNew();
        var hardening = new Operation { Name = "Закалка" };
        p.Children.Add(hardening);
        using var doc = new DocumentViewModel(p, new ZitAssets(), null, null, null);
        doc.SelectedObject = hardening;
        var standard = new EmbeddedStandardCatalog();
        var contributor = new ProcessRibbonContributor(new DocShell(doc), new NodeClipboard(useSystemClipboard: false),
            new NextOperationAdvisor(standard), standard);
        var items = contributor.GetItems().ToDictionary(i => i.Id);
        foreach (var id in new[] { "process.addOperation" })
        {
            var menu = items[id].DynamicMenu!.Invoke();
            Assert.Contains("Отпуск", menu[0].Label);
            Assert.Contains("обычно после «Закалка»", menu[0].Label);
            Assert.Equal("ribbon.process.addSuggested", menu[0].HintKey);
            Assert.NotNull(UiHints.Get(menu[0].HintKey!));
            var before = p.Children.Count;
            menu[0].Command.Execute(null);
            Assert.Equal(before + 1, p.Children.Count);
            Assert.Equal("Отпуск", Assert.IsType<Operation>(p.Children[^1]).Name);
            doc.Undo();
            doc.SelectedObject = hardening;
        }
        // выбрали переход: меню строится заново и берёт операцию, в которую он входит
        var p2 = TechProcess.CreateNew();
        var turning = new Operation { Name = "Токарная" };
        var step = new Step();
        turning.Children.Add(step);
        p2.Children.Add(turning);
        using var doc2 = new DocumentViewModel(p2, new ZitAssets(), null, null, null);
        var c2 = new ProcessRibbonContributor(new DocShell(doc2), new NodeClipboard(useSystemClipboard: false), new NextOperationAdvisor(standard), standard);
        var add = c2.GetItems().First(i => i.Id == "process.addOperation");
        doc2.SelectedObject = turning;
        var m1 = add.DynamicMenu!.Invoke();
        Assert.Contains("обычно после «Токарная»", m1[0].Label);
        doc2.SelectedObject = doc2.Process;
        Assert.DoesNotContain(add.DynamicMenu!.Invoke(), i => i.Label.Contains("обычно после"));
    }
}
