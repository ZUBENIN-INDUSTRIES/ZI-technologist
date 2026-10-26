using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Media;
using ZiTech.App.Shell;
using ZiTech.App.ViewModels;
using ZiTech.App.Views.Check;
using ZiTech.App.Views.Navigator;
using ZiTech.Catalogs;
using ZiTech.Core.Model;
using ZiTech.Storage;
using WpfButton = System.Windows.Controls.Button;

namespace ZiTech.App.Tests;

/// <summary>Советы «после этой операции обычно следует…» (история 21): панель проверки и меню «Добавить операцию».</summary>
[Collection(WpfCollection.Name)]
public sealed class AdviceTests(WpfApp wpf) : IDisposable
{
    private readonly EmbeddedStandardCatalog _standard = new();
    private readonly List<DocumentViewModel> _docs = [];
    private readonly string _dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "zitech-advice-" + Guid.NewGuid().ToString("N"))).FullName;

    private INextOperationAdvisor Advisor => new NextOperationAdvisor(_standard);

    public void Dispose()
    {
        foreach (var d in _docs) d.Dispose();
        Directory.Delete(_dir, true);
    }

    private (DocumentViewModel Doc, Operation Hardening) NewDoc()
    {
        var p = TechProcess.CreateNew();
        var op = new Operation { Name = "Закалка" };
        p.Children.Add(op);
        var d = new DocumentViewModel(p, new ZitAssets(), null, null, null);
        _docs.Add(d);
        return (d, op);
    }

    private CheckViewModel Vm(DocumentViewModel d, Action<string>? title = null) => new(d, title, Advisor, _standard);

    [Fact]
    public void Advice_is_a_separate_group_and_not_counted_as_issues()
    {
        var (doc, _) = NewDoc();
        var titles = new List<string>();
        using var plain = new CheckViewModel(doc);
        using var vm = Vm(doc, titles.Add);

        Assert.Equal(plain.Items.Count, vm.Items.Count);
        Assert.Equal(plain.Summary, vm.Summary);
        Assert.Contains(vm.Advice, a => a.Advice.Hint.Name == "Отпуск");
        Assert.Equal($"Советы ({vm.Advice.Count})", vm.AdviceTitle);
        Assert.Equal($"Проверка ТП ({vm.Items.Count})", titles[^1]);
        Assert.Equal("После «Закалка» обычно следует «Отпуск» — отпуск снимает закалочные напряжения и снижает хрупкость",
            vm.Advice.First(a => a.Advice.Hint.Name == "Отпуск").Message);
        Assert.DoesNotContain(vm.Items, i => i.Message.Contains("обычно следует"));
    }

    [Fact]
    public void Add_inserts_operation_after_with_code_and_profession_in_one_command_and_advice_goes_away()
    {
        var (doc, hardening) = NewDoc();
        var tail = new Operation { Name = "Упаковка" };
        doc.Process.Children.Add(tail);
        using var vm = Vm(doc);
        var row = vm.Advice.First(a => a.Advice.Hint.Name == "Отпуск");

        Assert.True(vm.AddAdvice(row));

        var added = Assert.IsType<Operation>(doc.Process.Children[1]);
        Assert.Same(hardening, doc.Process.Children[0]);
        Assert.Same(tail, doc.Process.Children[2]);
        Assert.Equal("Отпуск", added.Name);
        Assert.Equal("5050", added.Code);
        var worker = Assert.Single(added.Workers);
        Assert.Equal("19100", worker.ProfessionCode);
        Assert.Equal("Термист", worker.Profession);
        Assert.DoesNotContain(vm.Advice, a => a.Advice.Hint.Name == "Отпуск");

        doc.Undo();   // одна команда: одна отмена возвращает всё
        Assert.Equal(new ProcessNode[] { hardening, tail }, doc.Process.Children);
        Assert.Contains(vm.Advice, a => a.Advice.Hint.Name == "Отпуск");
    }

    [Fact]
    public void Dismiss_hides_advice_by_command_marks_dirty_and_survives_reopen()
    {
        var (doc, hardening) = NewDoc();
        using var vm = Vm(doc);
        var row = vm.Advice.First(a => a.Advice.Hint.Name == "Отпуск");
        Assert.False(doc.IsDirty);

        Assert.True(vm.DismissAdvice(row));

        Assert.True(doc.IsDirty);
        Assert.Contains($"{hardening.Id}:Отпуск", doc.Process.DismissedAdvice);
        Assert.DoesNotContain(vm.Advice, a => a.Advice.Hint.Name == "Отпуск");
        Assert.Contains(vm.Advice, a => a.Advice.Hint.Name == "Шлифовальная");   // остальные советы на месте

        var path = Path.Combine(_dir, "a.zit");
        ZitFile.Save(path, doc.Process, doc.Assets);
        var reopened = ZitFile.Load(path, out var assets);
        var doc2 = new DocumentViewModel(reopened, assets, path, null, null);
        _docs.Add(doc2);
        using var vm2 = Vm(doc2);
        Assert.DoesNotContain(vm2.Advice, a => a.Advice.Hint.Name == "Отпуск");

        doc.Undo();
        Assert.Contains(vm.Advice, a => a.Advice.Hint.Name == "Отпуск");
    }

    [Fact]
    public void Add_operation_menu_starts_with_what_usually_follows_and_inserts_with_name_and_code()
    {
        var (doc, hardening) = NewDoc();
        doc.SelectedObject = hardening;
        var actions = new ProcessActions(doc, new ConfirmDialogs(), new NodeClipboard(useSystemClipboard: false), Advisor, _standard);

        var suggested = actions.SuggestedAfter();
        Assert.Equal(Advisor.After(hardening).Select(h => h.Name), suggested.Select(h => h.Name));
        Assert.Equal("Отпуск", suggested[0].Name);

        actions.AddSuggested(suggested[0]);
        var added = Assert.IsType<Operation>(doc.Process.Children[1]);
        Assert.Equal(("Отпуск", "5050"), (added.Name, added.Code));
        Assert.Same(added, doc.SelectedObject);
        doc.Undo();
        Assert.Single(doc.Process.Children);
    }

    [Fact]
    public void Without_advisor_the_menu_and_panel_are_the_same_as_before()
    {
        var (doc, hardening) = NewDoc();
        doc.SelectedObject = hardening;
        var actions = new ProcessActions(doc, new ConfirmDialogs(), new NodeClipboard(useSystemClipboard: false));
        Assert.Empty(actions.SuggestedAfter());

        using var noAdvisor = new CheckViewModel(doc);
        Assert.Empty(noAdvisor.Advice);
        Assert.Equal("", noAdvisor.AdviceTitle);
    }

    [Fact]
    public void Panel_shows_group_with_add_and_dismiss_buttons_that_work()
    {
        var (doc, _) = NewDoc();
        wpf.Run(() =>
        {
            var root = new CheckPanelProvider(Advisor, _standard).Create(new PanelContext(doc, null!, _ => { }));
            var window = new Window { Content = root, Width = 700, Height = 400 };
            window.Show();
            try
            {
                window.UpdateLayout();
                List<WpfButton> Buttons(string id) =>
                    Descendants<WpfButton>(root).Where(b => AutomationProperties.GetAutomationId(b) == id).ToList();
                var adds = Buttons("check.advice.add");
                Assert.NotEmpty(adds);
                Assert.Equal(adds.Count, Buttons("check.advice.dismiss").Count);

                Buttons("check.advice.dismiss")[0].RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                Assert.Single(doc.Process.DismissedAdvice);
                window.UpdateLayout();
                var before = doc.Process.Children.Count;
                Buttons("check.advice.add")[0].RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                Assert.Equal(before + 1, doc.Process.Children.Count);
            }
            finally { window.Close(); }
        });
    }

    private static IEnumerable<T> Descendants<T>(DependencyObject d) where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(d); i++)
        {
            var c = VisualTreeHelper.GetChild(d, i);
            if (c is T t) yield return t;
            foreach (var x in Descendants<T>(c)) yield return x;
        }
    }
}
