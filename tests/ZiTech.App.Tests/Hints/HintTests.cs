using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Automation.Peers;
using Microsoft.Extensions.DependencyInjection;
using ZiTech.App.Shell;
using ZiTech.App.UI.Hints;
using ZiTech.App.ViewModels;
using ZiTech.App.Views.Attributes;
using ZiTech.Core.Model;
using ZiTech.Storage;

namespace ZiTech.App.Tests.Hints;

/// <summary>Подсказки при наведении (таск 09: R02, R03, G03).</summary>
[Collection(WpfCollection.Name)]
public sealed class HintTests(WpfApp wpf)
{
    [Fact]
    public void UiHints_reads_title_body_example_and_unit_from_embedded_json()
    {
        var t = UiHints.Get("operation.code");
        Assert.NotNull(t);
        Assert.False(string.IsNullOrWhiteSpace(t!.Title));
        Assert.False(string.IsNullOrWhiteSpace(t.Body));
        Assert.False(string.IsNullOrWhiteSpace(t.Example));
        Assert.Null(UiHints.Get("no.such.key"));
        Assert.False(string.IsNullOrWhiteSpace(UiHints.Get("part.length")?.Unit));   // единицы у числового поля
    }

    [Fact]
    public void Key_builds_tooltip_with_delay_automation_id_and_name()
    {
        wpf.Run(() =>
        {
            var box = new TextBox();
            Hint.SetKey(box, "operation.code");
            var view = Hint.Describe(box)!;
            Assert.Equal(UiHints.Get("operation.code")!.Title, view.Title);
            Assert.Equal("operation.code", AutomationProperties.GetAutomationId(box));
            Assert.Equal(view.Title, AutomationProperties.GetName(box));
            Assert.Equal(400, ToolTipService.GetInitialShowDelay(box));
            Assert.NotNull(box.ToolTip);

            var named = new Button();
            AutomationProperties.SetName(named, "Своя подпись");
            Hint.SetKey(named, "operation.code");
            Assert.Equal("Своя подпись", AutomationProperties.GetName(named));   // заданное имя не затирается
        });
    }

    [Fact]
    public void Truncated_text_shows_full_value_and_short_text_does_not()
    {
        wpf.Run(() =>
        {
            var box = new TextBox { Width = 80, Text = "Токарно-винторезная операция с ЧПУ повышенной точности" };
            Hint.SetKey(box, "operation.name");
            var host = new Window { Content = box, Width = 300, Height = 200 };
            host.Show();
            try
            {
                host.UpdateLayout();
                Assert.Equal(box.Text, Hint.Describe(box)!.FullValue);
                box.Text = "Токарная";
                box.Width = 200;
                host.UpdateLayout();
                Assert.Null(Hint.Describe(box)!.FullValue);
            }
            finally { host.Close(); }
        });
    }

    [Fact]
    public void Tooltip_content_shows_title_body_example_unit_and_shortcut()
    {
        wpf.Run(() =>
        {
            var b = new Button();
            Hint.SetKey(b, "operation.code");
            Hint.SetShortcut(b, "Ctrl+S");
            var tip = Assert.IsType<ToolTip>(b.ToolTip);
            Hint.Refresh(b);   // то же, что делает ToolTipOpening
            var texts = TextsOf(tip.Content);
            Assert.Contains(UiHints.Get("operation.code")!.Title, texts);
            Assert.Contains(texts, s => s.StartsWith("Пример:"));
            Assert.Contains("Ctrl+S", string.Join("|", texts));
        });
    }

    [Fact]
    public void Editor_fields_are_found_by_automation_name_and_automation_id()
    {
        using var doc = new DocumentViewModel(TechProcess.CreateNew(), new ZitAssets(), null, null, null);
        var op = new Operation { Name = "Токарная", Workshop = "2" };
        doc.Process.Children.Add(op);
        var services = new ServiceCollection();
        services.AddSingleton<IShell>(new FakeShellStub());
        services.AddAttributes();
        using var sp = services.BuildServiceProvider();
        var tab = ProviderSet.EditorTabs(sp.GetServices<IEditorTabProvider>(), op).First(t => t.Id == "attributes");
        wpf.Run(() =>
        {
            var view = (AttributeGrid)tab.Create(new EditorContext(doc, op, new FakeShellStub()));
            var host = new Window { Content = view, Width = 900, Height = 700 };
            host.Show();
            try
            {
                host.UpdateLayout();
                var peers = HintAudit.Walk(view).OfType<TextBox>().Select(b => UIElementAutomationPeer.CreatePeerForElement(b)).ToList();
                var byName = peers.Single(p => p.GetName() == "Номер цеха");               // по подписи поля
                Assert.Equal("operation.workshop", byName.GetAutomationId());              // и его AutomationId
                var byId = peers.Single(p => p.GetAutomationId() == "operation.name");
                Assert.Equal("Операция", byId.GetName());
                Assert.Equal("2", ((IValueProvider)byName.GetPattern(PatternInterface.Value)).Value);
            }
            finally { host.Close(); (view.DataContext as IDisposable)?.Dispose(); }
        });
    }

    internal static List<string> TextsOf(object? content)
    {
        var list = new List<string>();
        void Walk(object? o)
        {
            if (o is TextBlock tb) list.Add(tb.Text);
            else if (o is Panel p) foreach (var c in p.Children) Walk(c);
            else if (o is Border br) Walk(br.Child);
            else if (o is ContentControl cc) Walk(cc.Content);
        }
        Walk(content);
        return list;
    }
}
