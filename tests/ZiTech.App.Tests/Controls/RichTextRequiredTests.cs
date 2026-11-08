using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ZiTech.App.UI.Controls;
using ZiTech.App.ViewModels;
using ZiTech.App.Views.StepText;
using ZiTech.Core.Editing;
using ZiTech.Core.Model;
using ZiTech.Core.Text;
using ZiTech.Storage;

namespace ZiTech.App.Tests.Controls;

/// <summary>Пустой текст перехода помечен «обязательно», как пустое поле (G01).</summary>
[Collection(WpfCollection.Name)]
public sealed class RichTextRequiredTests(WpfApp wpf) : IDisposable
{
    private readonly DocumentViewModel _doc = new(TechProcess.CreateNew(), new ZitAssets(), null, null, null);
    private readonly FakeInlineDialogs _dialogs = new();
    public void Dispose() => _doc.Dispose();

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        yield return root;
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            foreach (var d in Descendants(VisualTreeHelper.GetChild(root, i))) yield return d;
    }

    private static Color Zs(string key) => ((SolidColorBrush)Application.Current.Resources["Zs." + key]).Color;

    private (Step Step, Operation Op) AddStep(RichText text)
    {
        var op = new Operation { Name = "Токарная" };
        _doc.Execute(ProcessOps.AddOperation(op));
        var step = new Step { Text = text };
        _doc.Execute(ProcessOps.AddStep(op.Id, step));
        return (step, op);
    }

    [Fact]
    public void Empty_step_text_shows_warning_border_and_mark_and_typing_clears_them()
    {
        var (step, _) = AddStep(new RichText());
        wpf.Run(() =>
        {
            var shell = new StepTextTests.SelectedDocShell(_doc);
            var hub = new TextInsertService(shell, _dialogs);
            var view = new NodeTextView(new NodeTextSession(_doc, step, _dialogs), hub, false);
            var host = new Window { Content = view, Width = 900, Height = 500, Left = -20000, ShowActivated = false };
            host.Show();
            try
            {
                host.UpdateLayout();
                var box = view.Editor.TextBox;
                var mark = Descendants(view.Editor).OfType<TextBlock>().Single(t => t.Text == "обязательно");
                Assert.True(Required.GetIsMissing(box));
                Assert.True(mark.IsVisible, "пометка «обязательно» не видна");
                Assert.Equal(Zs("Warning"), ((SolidColorBrush)box.BorderBrush).Color);
                Assert.Equal(Zs("Warning"), ((SolidColorBrush)mark.Foreground).Color);

                box.AppendText("Точить");
                host.UpdateLayout();
                Assert.False(Required.GetIsMissing(box));
                Assert.False(mark.IsVisible);
                Assert.Equal(Zs("Border"), ((SolidColorBrush)box.BorderBrush).Color);
            }
            finally { host.Close(); view.Dispose(); }
        });
    }

    [Fact]
    public void Filled_step_text_and_comment_text_are_not_marked()
    {
        var (step, op) = AddStep(new RichText("Точить"));
        var comment = new Comment();
        _doc.Execute(ProcessOps.AddComment(op.Id, comment));
        wpf.Run(() =>
        {
            var shell = new StepTextTests.SelectedDocShell(_doc);
            var hub = new TextInsertService(shell, _dialogs);
            foreach (var node in new ProcessNode[] { step, comment })
            {
                var view = new NodeTextView(new NodeTextSession(_doc, node, _dialogs), hub, false);
                var host = new Window { Content = view, Width = 900, Height = 500, Left = -20000, ShowActivated = false };
                host.Show();
                try
                {
                    host.UpdateLayout();
                    Assert.False(Required.GetIsMissing(view.Editor.TextBox), node.GetType().Name);
                }
                finally { host.Close(); view.Dispose(); }
            }
        });
    }
}
