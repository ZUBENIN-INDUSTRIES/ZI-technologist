using System.Windows.Threading;
using ZiTech.App.Tests;
using ZiTech.App.ViewModels;
using ZiTech.App.Views.Navigator;
using ZiTech.Core.Editing;
using ZiTech.Core.Model;
using ZiTech.Storage;

namespace ZiTech.App.Tests.Navigator;

[Collection(WpfCollection.Name)]
public sealed class NavigatorTreeViewTests(WpfApp wpf)
{
    private readonly ConfirmDialogs _dialogs = new();
    private readonly NodeClipboard _clip = new(useSystemClipboard: false);

    [Fact]
    public void Navigator_keeps_group_expansion_across_rebuilds_and_selecting_group_selects_operation()
    {
        wpf.Run(() =>
        {
        using var d = new DocumentViewModel(TechProcess.CreateNew(), new ZitAssets(), null, null, null);
        var op = new Operation { Number = "005", Name = "Токарная", Equipment = { new Equipment { Name = "Станок" } } };
        d.Execute(ProcessOps.AddOperation(op));
        using var nav = new ProcessNavigator(d, _dialogs, _clip);
        var group = nav.Items().Single(i => i.Kind == NavItemKind.Group);
        Assert.False(group.IsExpanded);

        group.IsExpanded = true;
        d.Execute(ProcessOps.SetProperty(op, nameof(Operation.Name), "Фрезерная"));
        Dispatcher.CurrentDispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.Background);
        Assert.True(nav.Items().Single(i => i.Kind == NavItemKind.Group).IsExpanded);

        d.SelectedObject = d.Process;
        nav.Items().Single(i => i.Kind == NavItemKind.Group).IsSelected = true;
        Assert.Same(op, d.SelectedObject);
        });
    }

    [Fact]
    public void Clipboard_and_move_keys_on_resources_group_do_not_touch_the_operation()
    {
        wpf.Run(() =>
        {
        using var d = new DocumentViewModel(TechProcess.CreateNew(), new ZitAssets(), null, null, null);
        var first = new Operation { Number = "005", Name = "Заготовительная" };
        var op = new Operation { Number = "010", Name = "Токарная", Equipment = { new Equipment { Name = "Станок" } } };
        d.Execute(ProcessOps.AddOperation(first));
        d.Execute(ProcessOps.AddOperation(op));
        using var nav = new ProcessNavigator(d, _dialogs, _clip);
        nav.Items().Single(i => i.Kind == NavItemKind.Group).IsSelected = true;
        Assert.Same(op, d.SelectedObject);
        var undo = d.History.CanUndo;

        foreach (var key in new[] { System.Windows.Input.Key.X, System.Windows.Input.Key.C, System.Windows.Input.Key.Up, System.Windows.Input.Key.Down, System.Windows.Input.Key.Delete })
            Assert.True(nav.HandleKey(key, ctrl: true), key + " на группе не погашена");

        Assert.Equal([first, op], d.Process.Children.Cast<Operation>());
        Assert.False(_clip.HasContent, "Ctrl+C/Ctrl+X на группе скопировали операцию");
        Assert.Equal(2, d.Process.Children.Count);
        Assert.Equal(undo, d.History.CanUndo);
        });
    }

    private static IEnumerable<System.Windows.DependencyObject> Walk(System.Windows.DependencyObject root)
    {
        yield return root;
        for (var i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(root); i++)
            foreach (var d in Walk(System.Windows.Media.VisualTreeHelper.GetChild(root, i))) yield return d;
    }

    [Fact]
    public void Status_marks_of_long_nodes_stay_left_of_the_vertical_scroll_bar()
    {
        wpf.Run(() =>
        {
            using var d = new DocumentViewModel(TechProcess.CreateNew(), new ZitAssets(), null, null, null);
            for (var i = 1; i <= 20; i++)
                d.Execute(ProcessOps.AddOperation(new Operation { Number = (i * 5).ToString("000"), Name = "Токарная с очень длинным названием операции номер " + i }));
            using var nav = new ProcessNavigator(d, _dialogs, _clip);
            var host = new System.Windows.Window { Content = nav, Width = 320, Height = 400, Left = -20000, ShowActivated = false };
            host.Show();
            try
            {
                Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.Background);
                host.UpdateLayout();
                var tree = Walk(nav).OfType<System.Windows.Controls.TreeView>().Single();
                var bar = Walk(tree).OfType<System.Windows.Controls.Primitives.ScrollBar>()
                    .Single(b => b.Orientation == System.Windows.Controls.Orientation.Vertical && b.IsVisible);
                var barLeft = bar.TransformToAncestor(tree).Transform(new System.Windows.Point(0, 0)).X;
                var marks = Walk(tree).OfType<Wpf.Ui.Controls.SymbolIcon>()
                    .Where(i => i.IsVisible && i.Symbol is Wpf.Ui.Controls.SymbolRegular.Warning16 or Wpf.Ui.Controls.SymbolRegular.Checkmark16 or Wpf.Ui.Controls.SymbolRegular.ErrorCircle16)
                    .ToList();
                Assert.NotEmpty(marks);
                foreach (var m in marks)
                {
                    var right = m.TransformToAncestor(tree).TransformBounds(new System.Windows.Rect(0, 0, m.ActualWidth, m.ActualHeight)).Right;
                    Assert.True(right <= barLeft, $"значок до {right:0.#}, полоса прокрутки с {barLeft:0.#}");
                }
            }
            finally { host.Close(); }
        });
    }
}
