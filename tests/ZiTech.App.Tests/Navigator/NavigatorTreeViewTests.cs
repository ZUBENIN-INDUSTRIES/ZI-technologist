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
}
