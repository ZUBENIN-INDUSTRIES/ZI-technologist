using System.IO;
using ZiTech.App.Shell;
using ZiTech.App.ViewModels;
using ZiTech.Core.Model;
using ZiTech.Core.Text;
using ZiTech.Storage;

namespace ZiTech.App.Tests.Shell;

/// <summary>Части оболочки без окна: строка пути, компоновка.</summary>
public sealed class ShellPartsTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "zitech-shell-" + Guid.NewGuid().ToString("N"));

    public ShellPartsTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { Directory.Delete(_dir, true); } catch (IOException) { }
    }

    [Fact]
    public void Path_goes_from_process_through_operation_to_step_and_its_tool()
    {
        var p = TechProcess.CreateNew();
        var tool = new Tooling { Kind = ToolingKind.CuttingTool, Name = "Резец" };
        var step = new Step { Number = "1", Text = new RichText("Точить"), Tooling = { tool } };
        var machine = new Equipment { Name = "Станок", Model = "16К20" };
        var op = new Operation { Number = "010", Name = "Токарная", Children = { step }, Equipment = { machine } };
        p.Children.Add(op);

        var path = ObjectPath.For(p, tool);
        Assert.Equal(["ТП", "010 Токарная", "1. Точить", "Резец"], path.Select(s => s.Label));
        Assert.Same(p, path[0].Target);
        Assert.Same(op, path[1].Target);
        Assert.Same(step, path[2].Target);
        Assert.Same(tool, path[3].Target);

        Assert.Equal(["ТП", "010 Токарная", "Станок 16К20"], ObjectPath.For(p, machine).Select(s => s.Label));
        Assert.Equal(["ТП"], ObjectPath.For(p, p).Select(s => s.Label));
    }

    [Fact]
    public void Path_of_material_goes_through_source_data()
    {
        var p = TechProcess.CreateNew();
        var row = new MaterialRow { Name = "Сталь 45" };
        p.Source.Materials.Add(row);
        Assert.Equal(["ТП", "Исходные данные", "Сталь 45"], ObjectPath.For(p, row).Select(s => s.Label));
    }

    [Fact]
    public void Layout_preset_is_saved_in_settings_and_changes_panels()
    {
        var path = Path.Combine(_dir, "settings.json");
        var settings = AppSettings.Load(path);
        using var autosave = new AutosaveService(Path.Combine(_dir, "Recovery"));
        var shell = new MainViewModel(settings, new RecentFiles(settings), autosave, [], new ConfirmDialogs(), Path.Combine(_dir, "Locks"));
        var layout = new ShellLayout(settings, shell);
        Assert.Equal(LayoutPreset.Standard, layout.Preset);
        var changed = 0;
        layout.Changed += (_, _) => changed++;

        layout.Apply(LayoutPreset.WideEditor);
        Assert.False(shell.BottomPanelVisible);
        Assert.Equal(ShellLayout.NarrowNavigatorWidth, settings.Layout.NavigatorWidth);
        Assert.Equal(1, changed);

        var reloaded = AppSettings.Load(path);                      // между запусками
        Assert.Equal(LayoutPreset.WideEditor, new ShellLayout(reloaded, shell).Preset);

        layout.Apply(LayoutPreset.Review);
        Assert.True(shell.BottomPanelVisible);
        Assert.Equal(ShellLayout.ReviewBottomHeight, settings.Layout.BottomPanelHeight);
        Assert.Equal(LayoutPreset.Review, new ShellLayout(AppSettings.Load(path), shell).Preset);
    }
}
