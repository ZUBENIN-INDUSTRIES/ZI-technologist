using System.Windows;
using System.Windows.Input;
using Wpf.Ui.Controls;
using ZiTech.App.Shell;
using ZiTech.Core.Model;

namespace ZiTech.App.Tests;

/// <summary>
/// Пример вкладчика для модулей: кнопки на вкладке «Техпроцесс» и «Сервис», одна заменяет встроенную «Домой».
/// Так подключает свою ленту любой таск: класс + <c>services.AddSingleton&lt;IRibbonContributor, …&gt;()</c>.
/// </summary>
internal sealed class SampleContributor : IRibbonContributor
{
    public static readonly ShellCommand Noop = new(() => { });

    public IEnumerable<RibbonItem> GetItems()
    {
        yield return new RibbonItem(RibbonTabs.Service, "Нумерация", "Перенумеровать", SymbolRegular.NumberSymbol24, Noop) { Order = 1 };
        yield return new RibbonItem(RibbonTabs.Process, "Структура", "Удалить", SymbolRegular.Delete24, Noop) { Order = 5, Gesture = new KeyGesture(Key.Delete, ModifierKeys.Control) };
        yield return new RibbonItem(RibbonTabs.Process, "Структура", "Добавить операцию", SymbolRegular.Add24, Noop) { Order = 1 };
        yield return new RibbonItem(RibbonTabs.Process, "Перемещение", "Вверх", SymbolRegular.ArrowUp24, Noop) { Order = 10, Large = false };
        yield return new RibbonItem(RibbonTabs.Home, "Файл", "Домой (модуль)", SymbolRegular.Home24, Noop) { Id = "home.home" };
    }
}

internal sealed class BuiltInContributor : IRibbonContributor
{
    public IEnumerable<RibbonItem> GetItems()
    {
        yield return new RibbonItem(RibbonTabs.Home, "Файл", "Создать", SymbolRegular.DocumentAdd24, SampleContributor.Noop) { Id = "home.new", Order = 0, Gesture = new KeyGesture(Key.N, ModifierKeys.Control) };
        yield return new RibbonItem(RibbonTabs.Home, "Файл", "Домой", SymbolRegular.Home24, SampleContributor.Noop) { Id = "home.home", Order = 3 };
    }
}

internal sealed class FakeTab(string id, int order, Func<object, bool> applies) : IEditorTabProvider
{
    public string Id => id;
    public string Title => id;
    public int Order => order;
    public bool AppliesTo(object target) => applies(target);
    public FrameworkElement Create(EditorContext context) => throw new NotSupportedException();
}

public class RibbonAndProvidersTests
{
    [Fact]
    public void Ribbon_tabs_follow_standard_order_empty_tabs_hidden_and_groups_sorted()
    {
        var tabs = RibbonModel.Build([new SampleContributor(), new BuiltInContributor()]);

        Assert.Equal(["Главная", "Техпроцесс", "Сервис"], tabs.Select(t => t.Name));
        var process = tabs[1];
        Assert.Equal(["Структура", "Перемещение"], process.Groups.Select(g => g.Name));
        Assert.Equal(["Добавить операцию", "Удалить"], process.Groups[0].Items.Select(i => i.Label));
        Assert.Equal("Удалить (Ctrl+Del)", process.Groups[0].Items[1].FullToolTip.Replace("Delete", "Del"));
    }

    [Fact]
    public void Item_with_same_id_registered_later_replaces_earlier_in_place()
    {
        var tabs = RibbonModel.Build([new BuiltInContributor(), new SampleContributor()]);
        var file = tabs.Single(t => t.Name == RibbonTabs.Home).Groups.Single();
        Assert.Equal(["Создать", "Домой (модуль)"], file.Items.Select(i => i.Label));
        Assert.Equal(2, RibbonModel.WithGestures(tabs).Count());
    }

    [Fact]
    public void Editor_tabs_filtered_by_target_ordered_and_overridable_by_id()
    {
        var registered = new IEditorTabProvider[]
        {
            new FakeTab("process.info", 0, t => t is TechProcess),
            new FakeTab("op.sketches", 20, t => t is Operation),
            new FakeTab("op.info", 0, t => t is Operation),
            new FakeTab("op.sketches", 5, t => t is Operation),   // модуль заменил встроенную вкладку
        };

        Assert.Equal(["op.info", "op.sketches"], ProviderSet.EditorTabs(registered, new Operation()).Select(p => p.Id));
        Assert.Equal(5, ProviderSet.EditorTabs(registered, new Operation())[1].Order);
        Assert.Equal(["process.info"], ProviderSet.EditorTabs(registered, TechProcess.CreateNew()).Select(p => p.Id));
        Assert.Empty(ProviderSet.EditorTabs(registered, new Comment()));
    }

    private sealed class ContextContributor : IRibbonContributor, IRibbonContextContributor
    {
        public IEnumerable<RibbonContextTab> GetContextTabs() =>
        [
            new(RibbonTabs.ContextStep, "Переход", o => o is Step, 20),
            new(RibbonTabs.ContextOperation, "Операция", o => o is Operation, 10),
            new("context.empty", "Пустая", _ => true, 30),
        ];

        public IEnumerable<RibbonItem> GetItems()
        {
            yield return new RibbonItem(RibbonTabs.File, "Файл", "Открыть", SymbolRegular.FolderOpen24, SampleContributor.Noop) { Id = "file.open" };
            yield return new RibbonItem(RibbonTabs.ContextStep, "Переход", "Режимы", SymbolRegular.Gauge24, SampleContributor.Noop)
            { Id = "ctx.modes", Gesture = new KeyGesture(Key.M, ModifierKeys.Control | ModifierKeys.Alt) };
            yield return new RibbonItem(RibbonTabs.ContextOperation, "Операция", "Добавить переход", SymbolRegular.Add24, SampleContributor.Noop) { Id = "ctx.addStep" };
        }
    }

    [Fact]
    public void File_tab_goes_first_and_context_tab_buttons_stay_off_regular_tabs()
    {
        var c = new ContextContributor();
        var contexts = RibbonModel.ContextTabs([c]);
        var tabs = RibbonModel.Build([new BuiltInContributor(), c], contexts);
        Assert.Equal(["Файл", "Главная"], tabs.Select(t => t.Name));

        var ctx = RibbonModel.BuildContext([new BuiltInContributor(), c], contexts);
        Assert.Equal(["Операция", "Переход"], ctx.Select(t => t.Tab.Title));            // по Order, пустая не показана
        Assert.True(ctx[0].Tab.AppliesTo(new Operation()));
        Assert.False(ctx[0].Tab.AppliesTo(new Step()));
        Assert.Equal("ctx.modes", Assert.Single(RibbonModel.WithGestures(ctx.SelectMany(t => t.Groups))).Id);
    }

    [Fact]
    public void Ribbon_item_hint_key_defaults_to_ribbon_id_and_can_be_set()
    {
        var item = new RibbonItem(RibbonTabs.Home, "Файл", "Создать", SymbolRegular.Add24, SampleContributor.Noop) { Id = "home.new" };
        Assert.Equal("ribbon.home.new", item.HintKey);
        Assert.Equal("my.key", (item with { HintKey = "my.key" }).HintKey);
    }
}
