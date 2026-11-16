using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Extensions.DependencyInjection;
using ZiTech.App.Shell;
using ZiTech.App.ViewModels;
using ZiTech.App.Views.Sketches;
using ZiTech.Core.Editing;
using ZiTech.Core.Model;
using ZiTech.Kompas;
using ZiTech.Storage;

namespace ZiTech.App.Tests;

internal sealed class SketchDialogs : IDialogService
{
    public bool ConfirmAnswer { get; set; } = true;
    public string? OpenPath { get; set; }
    public string? SavePath { get; set; }
    public List<string> Errors { get; } = [];
    public List<string> Infos { get; } = [];
    public SaveChoice AskSave(string documentTitle) => SaveChoice.Cancel;
    public bool Confirm(string text, string title = "") => ConfirmAnswer;
    public void Info(string text, string title = "") => Infos.Add(text);
    public void Error(string text, string title = "") => Errors.Add(text);
    public string? OpenFile(string filter, string? initialFolder = null) => OpenPath;
    public string? SaveFile(string filter, string defaultName, string? initialFolder = null) => SavePath;
}

internal sealed class SketchFakePlatform : ISketchPlatform
{
    public byte[]? Clipboard { get; set; }
    public string? Launched { get; private set; }
    public byte[]? ClipboardImagePng() => Clipboard;
    public bool Launch(string path) { Launched = path; return true; }
}

internal sealed class SketchFakeKompas(byte[]? png) : IKompasBridge
{
    public bool IsAvailable => true;
    public bool IsConnected => true;
    public string StatusText => "КОМПАС: подключён";
    public string? LastError => "нет листа";
    public event EventHandler? StateChanged { add { } remove { } }
    public string? ExportedPath { get; private set; }
    public Task<bool> ConnectAsync(bool startIfNotRunning) => Task.FromResult(true);
    public Task<KompasDocInfo?> ReadActiveAsync() => Task.FromResult<KompasDocInfo?>(null);
    public Task<KompasDocInfo?> ReadFileAsync(string path) => Task.FromResult<KompasDocInfo?>(null);
    public Task<byte[]?> ExportSheetPngAsync(string cdwPath, int dpi = 200) { ExportedPath = cdwPath; return Task.FromResult(png); }
    public Task OpenInKompasAsync(string path) => Task.CompletedTask;
}

[Collection(WpfCollection.Name)]
public class SketchesUiTests : IDisposable
{
    private readonly DocumentViewModel _doc = new(TechProcess.CreateNew(), new ZitAssets(), null, null, null);
    private readonly SketchDialogs _dialogs = new();
    private readonly SketchFakePlatform _platform = new();
    private readonly Operation _op = new() { Name = "Токарная" };
    private readonly List<string> _temp = [];
    private readonly WpfApp _wpf;

    public SketchesUiTests(WpfApp wpf)
    {
        _wpf = wpf;
        _doc.Execute(ProcessOps.AddOperation(_op));
    }

    public void Dispose()
    {
        _doc.Dispose();
        foreach (var f in _temp) { try { File.Delete(f); } catch (IOException) { } }
    }

    private SketchesViewModel Vm(Operation? op = null, IKompasBridge? kompas = null) =>
        new(_doc, op ?? _op, _dialogs, _platform, kompas ?? new NullKompasBridge(), post: a => a());

    /// <summary>Настоящий PNG: однотонная картинка заданного размера.</summary>
    private static byte[] Png(int w, int h, byte shade)
    {
        var pixels = new byte[w * h * 4];
        Array.Fill(pixels, shade);
        var bmp = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, pixels, w * 4);
        return SketchImages.ToPng(bmp);
    }

    private string TempFile(string name, byte[] data)
    {
        var path = Path.Combine(Path.GetTempPath(), $"sketch-ui-{Guid.NewGuid():N}-{name}");
        File.WriteAllBytes(path, data);
        _temp.Add(path);
        return path;
    }

    [Fact]
    public void Add_from_file_creates_numbered_sketch_selects_it_and_is_undoable()
    {
        var vm = Vm();
        Assert.True(vm.AddFromFile(TempFile("a.png", Png(4, 2, 10))));
        Assert.True(vm.AddFromFile(TempFile("b.bmp", Png(2, 2, 20))));
        Assert.Equal(["Эскиз 1", "Эскиз 2"], _op.Sketches.Select(s => s.Title));
        Assert.Same(_op.Sketches[1], vm.Selected!.Sketch);
        Assert.True(_doc.IsDirty);
        Assert.NotNull(vm.Preview);

        _doc.History.Undo();
        Assert.Single(vm.Items);
        Assert.Single(_doc.Assets.Names);
    }

    [Fact]
    public void Add_from_file_rejects_non_image()
    {
        var vm = Vm();
        Assert.False(vm.AddFromFile(TempFile("x.png", [1, 2, 3])));
        Assert.False(vm.AddFromFile(TempFile("x.txt", [1, 2, 3])));
        Assert.Empty(_op.Sketches);
        Assert.Equal(2, _dialogs.Errors.Count);
    }

    [Fact]
    public void Add_from_clipboard_uses_platform_image_and_reports_empty_clipboard()
    {
        var vm = Vm();
        Assert.False(vm.AddFromClipboard());
        Assert.Single(_dialogs.Infos);
        _platform.Clipboard = Png(3, 3, 5);
        Assert.True(vm.AddFromClipboard());
        Assert.Single(_op.Sketches);
    }

    [Fact]
    public void Copy_from_other_operation_makes_independent_file()
    {
        var other = new Operation { Name = "Фрезерная" };
        _doc.Execute(ProcessOps.AddOperation(other));
        var vmOther = Vm(other);
        vmOther.AddFromFile(TempFile("o.png", Png(2, 2, 1)));
        var vm = Vm();
        var offered = Assert.Single(vm.OtherSketches());

        Assert.True(vm.AddFromOperation(offered));
        var copy = Assert.Single(_op.Sketches);
        Assert.NotEqual(other.Sketches[0].FileName, copy.FileName);
        Assert.Equal(_doc.Assets.Get(other.Sketches[0].FileName), _doc.Assets.Get(copy.FileName));
    }

    [Fact]
    public async Task Kompas_button_is_disabled_without_kompas_and_exports_sheet_with_it()
    {
        var none = Vm();
        Assert.False(none.AddKompasCommand.CanExecute(null));

        var fake = new SketchFakeKompas(Png(5, 5, 7));
        var vm = Vm(kompas: fake);
        Assert.True(vm.AddKompasCommand.CanExecute(null));
        Assert.True(await vm.AddFromKompasAsync(@"C:\cad\detail.cdw"));
        Assert.Equal(@"C:\cad\detail.cdw", fake.ExportedPath);
        Assert.Single(_op.Sketches);

        var failing = Vm(kompas: new SketchFakeKompas(null));
        Assert.False(await failing.AddFromKompasAsync(@"C:\cad\none.cdw"));
        Assert.Contains("нет листа", _dialogs.Errors);
    }

    [Fact]
    public void Rename_remove_and_reorder_are_undoable()
    {
        var vm = Vm();
        vm.AddFromFile(TempFile("a.png", Png(2, 2, 1)));
        vm.AddFromFile(TempFile("b.png", Png(2, 2, 2)));
        var first = _op.Sketches[0];

        vm.Selected = vm.Items[0];
        vm.SelectedTitle = "Схема наладки";
        Assert.Equal("Схема наладки", first.Title);
        _doc.History.Undo();
        Assert.Equal("Эскиз 1", first.Title);

        vm.Selected = vm.Items[0];
        vm.MoveSelected(1);
        Assert.Equal(first, _op.Sketches[1]);
        _doc.History.Undo();
        Assert.Equal(first, _op.Sketches[0]);

        vm.Selected = vm.Items[0];
        vm.RemoveSelected();
        Assert.Single(_op.Sketches);
        _doc.History.Undo();
        Assert.Equal(2, _op.Sketches.Count);
        Assert.True(_doc.Assets.Contains(first.FileName));
    }

    [Fact]
    public void Remove_asks_first_and_cancel_keeps_sketch()
    {
        var vm = Vm();
        vm.AddFromFile(TempFile("a.png", Png(2, 2, 1)));
        _dialogs.ConfirmAnswer = false;
        vm.RemoveSelected();
        Assert.Single(_op.Sketches);
    }

    [Fact]
    public void Save_as_writes_sketch_bytes_to_disk()
    {
        var vm = Vm();
        var png = Png(3, 2, 9);
        vm.AddFromFile(TempFile("a.png", png));
        _dialogs.SavePath = TempFile("saved.png", []);
        vm.SaveSelectedAs();
        Assert.Equal(png, File.ReadAllBytes(_dialogs.SavePath));
    }

    [Fact]
    public void External_edit_picks_up_saved_file_and_update_is_undoable()
    {
        var vm = Vm();
        var original = Png(4, 4, 11);
        vm.AddFromFile(TempFile("a.png", original));
        vm.EditDebounce = TimeSpan.FromMilliseconds(50);

        var path = vm.EditExternally();
        Assert.Equal(path, _platform.Launched);
        Assert.Equal(original, File.ReadAllBytes(path!));

        var edited = Png(6, 6, 200);
        File.WriteAllBytes(path!, edited);
        var sketch = _op.Sketches[0];
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (DateTime.UtcNow < deadline && !_doc.Assets.Get(sketch.FileName).SequenceEqual(edited)) Thread.Sleep(50);
        Assert.Equal(edited, _doc.Assets.Get(sketch.FileName));

        _doc.History.Undo();
        Assert.Equal(original, _doc.Assets.Get(sketch.FileName));

        vm.Dispose();
        Assert.False(File.Exists(path));
    }

    [Fact]
    public void Step_tab_shows_sketches_of_its_operation_and_kompas_is_inactive_without_it()
    {
        var step = new Step();
        _doc.Execute(ProcessOps.AddStep(_op.Id, step));
        Vm().AddFromFile(TempFile("a.png", Png(2, 2, 1)));

        var provider = new StepSketchesTabProviderProbe();
        Assert.True(provider.AppliesToStep(step));
        Assert.Same(_op, provider.OperationOf(_doc.Process, step));
        Assert.Equal("Эскизы", provider.Title);

        var vm = Vm();
        Assert.False(vm.KompasAvailable);
        Assert.Equal("КОМПАС-3D не найден", vm.KompasToolTip);
    }

    [Fact]
    public void Providers_are_registered_by_AddSketches_with_stable_ids()
    {
        var services = new Microsoft.Extensions.DependencyInjection.ServiceCollection();
        services.AddSketches();
        services.AddSingleton<IKompasBridge>(new NullKompasBridge());
        using var sp = Microsoft.Extensions.DependencyInjection.ServiceCollectionContainerBuilderExtensions.BuildServiceProvider(services);
        var tabs = sp.GetServices<IEditorTabProvider>().ToList();
        Assert.Contains(tabs, t => t.Id == "operation.sketches" && t.Title == "Эскизы" && t.AppliesTo(_op));
        Assert.Contains(tabs, t => t.Id == "step.sketches" && t.Title == "Эскизы" && t.AppliesTo(new Step()));
    }

    [Fact]
    public void View_builds_on_sta_thread()
    {
        _wpf.Run(() =>
        {
            var vm = Vm();
            vm.AddFromFile(TempFile("a.png", Png(8, 8, 1)));
            var view = new SketchesView(vm);
            view.Measure(new Size(900, 600));
            view.Arrange(new Rect(0, 0, 900, 600));
            vm.ZoomInCommand.Execute(null);
            view.Measure(new Size(900, 600));
            Assert.False(vm.FitToWindow);
            Assert.Equal("125%", vm.ZoomText);
        });
    }

    private SketchPanelView Panel(Func<bool> open) =>
        new(_doc, new FakeShellStub(), _platform, new NullKompasBridge(), open, post: a => a());

    [Fact]
    public void Operation_card_has_no_side_panel_and_sketch_is_a_right_panel_tab()
    {
        _wpf.Run(() =>
        {
            var services = new ServiceCollection();
            services.AddSingleton<IShell>(new FakeShellStub());
            services.AddSingleton<IKompasBridge>(new NullKompasBridge());
            services.AddAttributes();
            services.AddSketches();
            using var sp = services.BuildServiceProvider();
            var panel = sp.GetServices<IRightPanelProvider>().Single();
            Assert.Equal(("sketch.panel", "Эскиз", 5), (panel.Id, panel.Title, panel.Order));

            // «Карточка» операции — только разделы, эскиза в ней нет.
            var tab = sp.GetServices<IEditorTabProvider>().Single(t => t.Id == "attributes" && t.AppliesTo(_op));
            var grid = (ZiTech.App.Views.Attributes.AttributeGrid)tab.Create(new EditorContext(_doc, _op, new FakeShellStub()));
            var host = new Window { Content = grid, Width = 900, Height = 600, Left = -20000 };
            host.Show();
            try
            {
                host.UpdateLayout();
                Assert.Empty(ZiTech.App.Tests.Hints.HintAudit.Walk(grid).OfType<System.Windows.Controls.Button>()
                    .Where(b => ZiTech.App.UI.Hints.Hint.GetKey(b)?.StartsWith("operation.sketch.") == true));
            }
            finally { host.Close(); (grid.DataContext as IDisposable)?.Dispose(); }
        });
    }

    [Fact]
    public void Sketch_panel_follows_selection_pages_sketches_and_invites_to_add_when_empty()
    {
        _wpf.Run(() =>
        {
            var step = new Step { Number = "1" };
            _doc.Execute(ZiTech.Core.Ops.ResourceOps.Add(_op.Children, (ProcessNode)step));
            var opened = 0;
            _doc.SelectedObject = _doc.Process;
            var view = Panel(() => { opened++; return true; });
            var host = new Window { Content = view, Width = 380, Height = 700, Left = -20000 };
            host.Show();
            try
            {
                host.UpdateLayout();
                Assert.True(view.IsNoTarget);                                  // ТП — «Выберите операцию или переход»
                Assert.Null(view.ShownOperation);

                _doc.SelectedObject = _op;
                host.UpdateLayout();
                Assert.False(view.IsNoTarget);
                Assert.True(view.IsEmptyState);                                // «Эскиза нет · Добавить эскиз / Из КОМПАС»
                var keys = ZiTech.App.Tests.Hints.HintAudit.Walk(view).OfType<System.Windows.Controls.Button>()
                    .Where(b => b.IsVisible).Select(b => ZiTech.App.UI.Hints.Hint.GetKey(b)).ToList();
                Assert.Equal(["operation.sketch.add", "operation.sketch.kompas"], keys);

                var vm = view.ViewModel!;
                vm.AddFromFile(TempFile("a.png", Png(4, 2, 10)));
                vm.AddFromFile(TempFile("b.png", Png(2, 2, 20)));
                vm.Selected = vm.Items[0];
                host.UpdateLayout();
                Assert.False(view.IsEmptyState);
                Assert.Equal("1 из 2", view.Counter);
                view.Step(1);
                Assert.Equal(("2 из 2", vm.Items[1]), (view.Counter, vm.Selected));
                view.Step(1);                                                  // дальше последнего не листает
                Assert.Equal("2 из 2", view.Counter);
                var buttons = ZiTech.App.Tests.Hints.HintAudit.Walk(view).OfType<System.Windows.Controls.Button>().Where(b => b.IsVisible).ToList();
                Assert.Equal(["operation.sketch.prev", "operation.sketch.next", "operation.sketch.fit", "operation.sketch.add", "operation.sketch.open"],
                    buttons.Select(b => ZiTech.App.UI.Hints.Hint.GetKey(b)));
                Assert.True(buttons[0].IsEnabled);
                Assert.False(buttons[1].IsEnabled);
                buttons[4].RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                Assert.Equal(1, opened);

                // Переход: эскизы его операции с подписью; та же модель, листание не сброшено.
                _doc.SelectedObject = step;
                host.UpdateLayout();
                Assert.Same(_op, view.ShownOperation);
                Assert.Same(vm, view.ViewModel);
                Assert.StartsWith("эскиз операции", view.Caption);
                Assert.Equal("2 из 2", view.Counter);

                _doc.History.Undo();                                           // эскиз убран — счётчик следит за моделью
                Assert.Equal("1 из 1", view.Counter);

                _doc.SelectedObject = _op.Equipment.FirstOrDefault() ?? (object)_doc.Process;
                Assert.True(view.IsNoTarget);
            }
            finally { host.Close(); view.Dispose(); }
        });
    }

}

/// <summary>Доступ к публичным свойствам провайдера перехода без запуска UI.</summary>
internal sealed class StepSketchesTabProviderProbe
{
    private readonly IEditorTabProvider _inner = new SketchesModuleAccess().Step();
    public string Title => _inner.Title;
    public bool AppliesToStep(Step s) => _inner.AppliesTo(s);
    public Operation? OperationOf(TechProcess p, Step s) => p.Operations().FirstOrDefault(o => o.Children.Contains(s));
}

internal sealed class SketchesModuleAccess
{
    public IEditorTabProvider Step()
    {
        var services = new Microsoft.Extensions.DependencyInjection.ServiceCollection();
        services.AddSketches();
        services.AddSingleton<IKompasBridge>(new NullKompasBridge());
        using var sp = Microsoft.Extensions.DependencyInjection.ServiceCollectionContainerBuilderExtensions.BuildServiceProvider(services);
        return sp.GetServices<IEditorTabProvider>().Single(t => t.Id == "step.sketches");
    }
}
