using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ZiTech.App.Shell;
using ZiTech.App.ViewModels;
using ZiTech.App.Views.Kompas;
using ZiTech.App.Views.Settings;
using ZiTech.App.Views.Sketches;
using ZiTech.App.Views.StepText;
using ZiTech.Core.Drawings;
using ZiTech.Core.Editing;
using ZiTech.Core.Model;
using ZiTech.Core.Text;
using ZiTech.Kompas;
using ZiTech.Storage;

namespace ZiTech.App.Tests.Kompas;

/// <summary>Подставной мост: снимок чертежа, выделенный размер и лист задаются тестом.</summary>
internal sealed class LinkFakeKompas : IKompasBridge
{
    public bool IsAvailable { get; set; } = true;
    public bool IsConnected => IsAvailable;
    public string StatusText => "КОМПАС: подключён";
    public string? LastError { get; set; }
    public event EventHandler? StateChanged { add { } remove { } }

    /// <summary>Что вернёт чтение чертежа; null — «не отвечает».</summary>
    public DrawingSnapshot? Snapshot { get; set; }
    public (string Path, DrawingDimension Dimension)? Selected { get; set; }
    public byte[] Png { get; set; } = [];
    public int Reads { get; private set; }
    public int Exports { get; private set; }

    public Task<bool> ConnectAsync(bool startIfNotRunning) => Task.FromResult(IsAvailable);
    public Task<KompasDocInfo?> ReadActiveAsync() => Task.FromResult<KompasDocInfo?>(null);
    public Task<KompasDocInfo?> ReadFileAsync(string path) => Task.FromResult<KompasDocInfo?>(null);
    public Task<byte[]?> ExportSheetPngAsync(string cdwPath, int dpi = 200) => Task.FromResult<byte[]?>(Png);
    public Task OpenInKompasAsync(string path) => Task.CompletedTask;

    public Task<(byte[] Png, RectMm Gabarit, double Dpi)?> ExportSheetAsync(string cdwPath, int dpi = 200)
    {
        Exports++;
        return Task.FromResult<(byte[] Png, RectMm Gabarit, double Dpi)?>(Snapshot is null ? null : (Png, Snapshot.DocumentGabarit, dpi));
    }

    public Task<DrawingSnapshot?> ReadDrawingAsync(string cdwPath, bool withTextRects)
    {
        Reads++;
        if (Snapshot is null) { LastError = "КОМПАС не отвечает"; return Task.FromResult<DrawingSnapshot?>(null); }
        var s = Snapshot with
        {
            Path = cdwPath,
            Dimensions = Snapshot.Dimensions.Select(d => withTextRects ? d : d with { TextRect = null }).ToList(),
        };
        return Task.FromResult<DrawingSnapshot?>(s);
    }

    public Task<(string Path, DrawingDimension Dimension)?> ReadSelectedDimensionAsync() =>
        Task.FromResult(Selected);
}

/// <summary>Оболочка с активным документом и записью сообщений.</summary>
internal sealed class LinkShell(DocumentViewModel doc) : IShell
{
    public SketchDialogs DialogsFake { get; } = new();
    public List<(string Text, MessageSeverity Severity)> Messages { get; } = [];
    public string? RightPanel { get; private set; }
    public DocumentViewModel? ActiveDocument => doc;
    public event EventHandler? ActiveDocumentChanged { add { } remove { } }
    public IReadOnlyList<DocumentViewModel> Documents => [doc];
    public IDialogService Dialogs => DialogsFake;
    public DocumentViewModel NewDocument() => throw new NotSupportedException();
    public DocumentViewModel? OpenFile(string path) => null;
    public DocumentViewModel OpenProcess(TechProcess process, ZitAssets assets, string? path, bool markDirty) => throw new NotSupportedException();
    public bool Save(DocumentViewModel d) => false;
    public bool SaveAs(DocumentViewModel d) => false;
    public bool CloseDocument(DocumentViewModel d) => false;
    public void ShowHome() { }
    public void ShowToolTab(string id, string title, Func<FrameworkElement> create) { }
    public void ShowRightPanel(string panelId) => RightPanel = panelId;
    public void Log(string text, MessageSeverity severity = MessageSeverity.Info) => Messages.Add((text, severity));
}

[Collection(WpfCollection.Name)]
public sealed class DrawingLinksTests(WpfApp wpf) : IDisposable
{
    private const string Cdw = @"C:\cad\shaft-dims.cdw";
    private static readonly RectMm Gabarit = new(0, 0, 100, 60);
    private static readonly DateTime T0 = new(2026, 11, 16, 10, 0, 0, DateTimeKind.Utc);

    private readonly DocumentViewModel _doc = new(TechProcess.CreateNew(), new ZitAssets(), null, null, null);
    private readonly FakeInlineDialogs _inline = new();
    private readonly LinkFakeKompas _kompas = new();
    private LinkShell? _shell;
    private DrawingLinks? _links;
    private Operation _op = null!;
    private Step _step = null!;

    public void Dispose() => _doc.Dispose();

    private static DrawingDimension Shaft30(double nominal = 30, long id = 1) =>
        new(id, 1, DrawingDimensionKind.Linear, 1, nominal, nominal.ToString(System.Globalization.CultureInfo.InvariantCulture), "k6",
            null, null, "", "", "a1", new RectMm(10, 40, 20, 45));

    private static DrawingDimension Angle45() =>
        new(2, 1, DrawingDimensionKind.Angular, 0, 45, "45°", "", null, null, "", "", "a2", new RectMm(60, 20, 70, 25));

    private static DrawingDimension Len50(long id = 3) =>
        new(id, 2, DrawingDimensionKind.Linear, 0, 50, "50", "", 0.2, -0.2, "", "", "a3", new RectMm(40, 10, 50, 15));

    private static DrawingSnapshot Snap(params DrawingDimension[] dims) => new(Cdw, Gabarit, dims, T0);

    /// <summary>PNG, как его выдаёт КОМПАС: габарит документа + поле 0,5 мм, 200 dpi.</summary>
    private static byte[] SheetPng(byte shade = 255)
    {
        var ppm = 200 / 25.4;
        int w = (int)Math.Round((Gabarit.Width + 1) * ppm), h = (int)Math.Round((Gabarit.Height + 1) * ppm);
        var pixels = new byte[w * h * 4];
        Array.Fill(pixels, shade);
        return SketchImages.ToPng(BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, pixels, w * 4));
    }

    private DrawingLinks Links()
    {
        _shell ??= new LinkShell(_doc);
        return _links ??= new DrawingLinks(_kompas, _shell, new TextInsertService(_shell, _inline)) { UtcNow = () => T0.AddMinutes(10) };
    }

    private void AddStep(RichText? text = null)
    {
        _op = new Operation { Name = "Токарная" };
        _doc.Execute(ProcessOps.AddOperation(_op));
        _step = new Step { Text = text ?? new RichText("Точить поверхность") };
        _doc.Execute(ProcessOps.AddStep(_op.Id, _step));
    }

    /// <summary>Эскиз из КОМПАС через «Из КОМПАС…» вкладки «Эскизы».</summary>
    private Sketch AddSketch(SketchesViewModel vm)
    {
        _kompas.Snapshot = Snap(Shaft30(), Angle45(), Len50());
        _kompas.Png = SheetPng();
        Assert.True(vm.AddFromKompasAsync(Cdw).GetAwaiter().GetResult());
        return _op.Sketches.Single();
    }

    private SketchesViewModel Vm() => new(_doc, _op, _shell!.Dialogs, new SketchFakePlatform(), _kompas, _shell.Log, a => a(), Links());

    private DimensionObj Linked() => Assert.Single(_step.Text.Objects.OfType<DimensionObj>(), d => d.Link is not null);

    [Fact]
    public void Kompas_sketch_gets_drawing_source_and_old_bridge_gives_plain_sketch()
    {
        AddStep();
        Links();
        var vm = Vm();
        var sketch = AddSketch(vm);
        Assert.NotNull(sketch.Source);
        Assert.Equal(Cdw, sketch.Source!.CdwPath);
        Assert.Equal(200, sketch.Source.Dpi);
        Assert.Equal([1L, 2L, 3L], sketch.Source.Dimensions.Select(d => d.Id));
        vm.Selected = vm.Items[0];
        Assert.True(vm.HasDrawingSource);

        // Мост без нового экспорта — эскиз как раньше, без источника.
        var old = new SketchesViewModel(_doc, _op, _shell!.Dialogs, new SketchFakePlatform(), new SketchFakeKompas(SheetPng(200)), post: a => a());
        Assert.True(old.AddFromKompasAsync(Cdw).GetAwaiter().GetResult());
        Assert.Null(_op.Sketches[1].Source);
    }

    [Fact]
    public void Click_on_sketch_point_inserts_linked_dimension_into_step_as_one_undo_step()
    {
        AddStep();
        Links();
        var vm = Vm();
        var sketch = AddSketch(vm);
        _doc.SelectedObject = _step;
        var before = _step.Text.ToPlain();
        wpf.Run(() =>
        {
            var view = new SketchesView(vm);
            var host = new Window { Content = view, Width = 1200, Height = 800 };
            host.Show();
            try
            {
                vm.PickDimensions = true;
                host.UpdateLayout();
                var layer = view.PickLayer;
                Assert.True(layer.IsActive);
                Assert.Equal(3, layer.ShownRects);
                var center = layer.CenterOf(1)!.Value;
                Assert.Equal(1L, layer.HitAt(center));
                layer.Hover(center);
                Assert.Equal(1L, layer.Hovered);
                Assert.Equal(System.Windows.Input.Cursors.Hand, layer.Cursor);
                Assert.Null(layer.HitAt(new Point(1, 1)));

                Assert.True(vm.PickAsync(sketch, layer.HitAt(center)!.Value).GetAwaiter().GetResult());
                Check(sketch, before);
            }
            finally { host.Close(); }
        });
    }

    private void Check(Sketch sketch, string before)
    {

        var d = Linked();
        Assert.True(d.Diameter);
        Assert.Equal(30, d.Nominal);
        Assert.Equal(("k", 6), (d.Deviation, d.Grade));
        Assert.Equal((1L, Cdw, sketch.Id), (d.Link!.ObjectId, d.Link.CdwPath, d.Link.SketchId));
        Assert.Equal(DrawingLinkStatus.Ok, d.Link.Status);
        Assert.StartsWith("Точить поверхность ⌀30k6", _step.Text.ToPlain());

        _doc.Undo();
        Assert.Equal(before, _step.Text.ToPlain());
        Assert.Single(_op.Sketches);      // отмена убрала только размер
    }

    [Fact]
    public void Angular_dimension_and_missing_step_give_messages_and_change_nothing()
    {
        AddStep();
        var links = Links();
        var sketch = AddSketch(Vm());
        _doc.SelectedObject = _step;
        Assert.False(links.PickAsync(_doc, sketch, 2).GetAwaiter().GetResult());
        Assert.Contains(DrawingLinks.AngularText, _shell!.DialogsFake.Infos);

        _doc.SelectedObject = _op;
        Assert.False(links.PickAsync(_doc, sketch, 1).GetAwaiter().GetResult());
        Assert.Contains(DrawingLinks.NoTargetText, _shell.DialogsFake.Infos);
        Assert.Empty(_step.Text.Objects);
    }

    [Fact]
    public void Selected_kompas_dimension_is_inserted_with_sketch_of_the_same_drawing()
    {
        AddStep();
        var links = Links();
        var sketch = AddSketch(Vm());
        _doc.SelectedObject = _step;
        _kompas.Selected = (Cdw.ToUpperInvariant(), Len50());
        Assert.True(links.InsertSelectedAsync().GetAwaiter().GetResult());
        var d = Linked();
        Assert.Equal(sketch.Id, d.Link!.SketchId);
        Assert.Equal("50±0,2", DimensionSync.Display(d));

        _kompas.Selected = null;
        _kompas.LastError = "Выделите размер в чертеже КОМПАС.";
        Assert.False(links.InsertSelectedAsync().GetAwaiter().GetResult());
        Assert.Contains("Выделите размер в чертеже КОМПАС.", _shell!.DialogsFake.Infos);
    }

    private void StepWithLink(Guid? sketchId = null)
    {
        var dim = LinkedDimensionFactory.Create(Shaft30(), Cdw, sketchId, T0)!;
        AddStep(new RichText { Segments = { new TextRun { Text = "Точить " }, dim } });
    }

    [Fact]
    public void Update_with_changed_drawing_changes_value_marks_it_resnaps_sketch_and_reports_in_one_undo_step()
    {
        StepWithLink();
        var links = Links();
        var sketch = AddSketch(Vm());
        var oldPng = _doc.Assets.Get(sketch.FileName);

        _kompas.Snapshot = Snap(Shaft30(32), Angle45(), Len50());
        _kompas.Png = SheetPng(128);
        var outcome = links.SyncAsync(_doc).GetAwaiter().GetResult()!;
        Assert.True(outcome.Applied);
        Assert.Equal((1, 0, 0, 1), (outcome.Updated, outcome.Lost, outcome.Relinked, outcome.Sketches));
        var d = Linked();
        Assert.Equal(32, d.Nominal);
        Assert.Equal(DrawingLinkStatus.Changed, d.Link!.Status);
        Assert.NotEqual(oldPng, _doc.Assets.Get(sketch.FileName));
        Assert.Equal("Обновить размеры из КОМПАС", _doc.History.UndoTitle);
        Assert.Contains(_shell!.Messages, m => m.Text.Contains("переход") && m.Text.Contains("⌀30k6") && m.Text.Contains("→ ⌀32k6"));
        Assert.Contains(_shell.Messages, m => m.Text.StartsWith("КОМПАС: размеры обновлены — изменено 1, перепривязано 0, потеряно 0"));
        Assert.Equal("было ⌀30k6(+0,015/+0,002) → стало ⌀32k6(+0,018/+0,002)", links.ChangeNote(d.Id));

        // Повтор — без изменений; по таймеру — тишина и документ не трогается.
        var said = _shell.Messages.Count;
        _doc.History.MarkSaved();
        Assert.False(links.SyncAsync(_doc, quiet: true).GetAwaiter().GetResult()!.Applied);
        Assert.Equal(said, _shell.Messages.Count);
        Assert.False(_doc.IsDirty);

        // «Принять изменения» снимает пометку; одна отмена обновления возвращает и значение, и картинку.
        Assert.True(links.Acknowledge(_doc));
        Assert.Equal(DrawingLinkStatus.Ok, d.Link.Status);
        _doc.Undo();
        Assert.Equal(DrawingLinkStatus.Changed, d.Link.Status);
        _doc.Undo();
        Assert.Equal(30, d.Nominal);
        Assert.Equal(DrawingLinkStatus.Ok, d.Link.Status);
        Assert.Equal(oldPng, _doc.Assets.Get(sketch.FileName));
    }

    [Fact]
    public void Removed_dimension_becomes_lost_and_relink_by_click_restores_it()
    {
        StepWithLink();
        var links = Links();
        var sketch = AddSketch(Vm());
        _kompas.Snapshot = Snap(Angle45(), Len50());
        var outcome = links.SyncAsync(_doc).GetAwaiter().GetResult()!;
        Assert.Equal(1, outcome.Lost);
        var d = Linked();
        Assert.Equal(DrawingLinkStatus.Lost, d.Link!.Status);
        Assert.Equal(30, d.Nominal);                    // последнее значение осталось
        Assert.Contains(_shell!.Messages, m => m.Severity == MessageSeverity.Warning && m.Text.Contains("ссылка потеряна"));

        _doc.SelectedObject = _step;
        links.PickMode = false;                         // по умолчанию включён; выключенный перепривязка включает на время
        links.BeginRelink(_doc, _step, d.Id);
        Assert.True(links.PickMode);
        Assert.Equal(SketchPanelProvider.PanelId, _shell.RightPanel);
        Assert.True(links.PickAsync(_doc, sketch, 3).GetAwaiter().GetResult());
        Assert.Equal((3L, DrawingLinkStatus.Ok, 50.0), (d.Link.ObjectId, d.Link.Status, d.Nominal));
        Assert.False(links.PickMode);                   // после щелчка — как было до перепривязки
        Assert.Null(links.PendingRelink);
        Assert.Single(_step.Text.Objects);              // перепривязка не вставляет новый размер
    }

    [Fact]
    public void Unavailable_kompas_warns_and_changes_nothing()
    {
        StepWithLink();
        var links = Links();
        _kompas.Snapshot = null;
        _doc.History.MarkSaved();
        var outcome = links.SyncAsync(_doc).GetAwaiter().GetResult()!;
        Assert.False(outcome.Applied);
        Assert.Equal(1, outcome.Unavailable);
        Assert.False(_doc.IsDirty);
        Assert.Contains(_shell!.Messages, m => m.Severity == MessageSeverity.Warning && m.Text.Contains("не прочитан"));

        _kompas.IsAvailable = false;
        Assert.Null(links.SyncAsync(_doc).GetAwaiter().GetResult());
        Assert.Equal(DrawingLinkStatus.Ok, Linked().Link!.Status);
    }

    [Fact]
    public void Editor_marks_changed_and_lost_links_and_redraws_after_update()
    {
        StepWithLink();
        var links = Links();
        _doc.SelectedObject = _step;
        wpf.Run(() =>
        {
            var hub = new TextInsertService(_shell!, _inline);
            var editor = new RichTextEditor(new NodeTextSession(_doc, _step, _inline), hub, links);
            var host = new Window { Content = editor, Width = 700, Height = 300 };
            host.Show();
            try
            {
                var id = Linked().Id;
                Assert.Contains("обновляется кнопкой", editor.ToolTipOf(id));
                var menu = editor.LinkMenuOf(id)!;
                Assert.Equal([DimensionLinkMarks.RelinkHeader, DimensionLinkMarks.AcceptHeader],
                    menu.Items.OfType<System.Windows.Controls.MenuItem>().Select(i => (string)i.Header));

                _kompas.Snapshot = Snap(Shaft30(32));
                links.SyncAsync(_doc).GetAwaiter().GetResult();
                Assert.Contains("было ⌀30k6(+0,015/+0,002) → стало ⌀32k6", editor.ToolTipOf(id));
                Assert.True(editor.LinkMenuOf(id)!.Items.OfType<System.Windows.Controls.MenuItem>().Last().IsEnabled);

                _kompas.Snapshot = Snap(Len50(7) with { Anchor = "other" });
                links.SyncAsync(_doc).GetAwaiter().GetResult();
                Assert.Contains("Ссылка потеряна", editor.ToolTipOf(id));
                editor.Dispose();
            }
            finally { host.Close(); }
        });
    }

    [Fact]
    public void Timer_with_zero_minutes_does_not_run_and_tick_skips_document_without_links()
    {
        AddStep();
        var links = Links();
        wpf.Run(() =>
        {
            var timer = new KompasSyncTimer(links, _shell!);
            timer.Apply(0);
            Assert.False(timer.IsRunning);
            timer.Apply(5);
            Assert.True(timer.IsRunning);
            Assert.Equal(TimeSpan.FromMinutes(5), timer.Interval);
            timer.Apply(0);
            Assert.False(timer.IsRunning);

            Assert.Null(timer.TickAsync().GetAwaiter().GetResult());     // ссылок нет — КОМПАС не спрашивается
            Assert.Equal(0, _kompas.Reads);
            timer.IsModal = () => true;
            Assert.Null(timer.TickAsync().GetAwaiter().GetResult());
            timer.Dispose();
        });
    }

    [Fact]
    public void Timer_tick_updates_quietly_only_when_something_changed()
    {
        StepWithLink();
        var links = Links();
        _kompas.Snapshot = Snap(Shaft30());
        wpf.Run(() =>
        {
            var timer = new KompasSyncTimer(links, _shell!) { IsModal = () => false };
            _doc.History.MarkSaved();
            Assert.False(timer.TickAsync().GetAwaiter().GetResult()!.Applied);
            Assert.Empty(_shell!.Messages);
            Assert.False(_doc.IsDirty);

            _kompas.Snapshot = Snap(Shaft30(31));
            Assert.True(timer.TickAsync().GetAwaiter().GetResult()!.Applied);
            Assert.Equal(31, Linked().Nominal);
            Assert.NotEmpty(_shell.Messages);
        });
    }

    [Fact]
    public void Sync_minutes_setting_reads_from_old_settings_file_and_round_trips()
    {
        var dir = Path.Combine(Path.GetTempPath(), "zitech-ksync-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var path = Path.Combine(dir, "settings.json");
            File.WriteAllText(path, """{ "UiTheme": "light", "KompasPath": "C:\\K\\kStudy.exe" }""");
            var old = AppSettings.Load(path);
            Assert.Equal(0, old.KompasSyncMinutes);

            old.KompasSyncMinutes = 7;
            SettingsApplier.Normalize(old);
            old.Save();
            Assert.Equal(7, AppSettings.Load(path).KompasSyncMinutes);

            File.WriteAllText(path, """{ "KompasSyncMinutes": -3 }""");
            Assert.Equal(0, AppSettings.Load(path).KompasSyncMinutes);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void No_frame_setting_is_off_in_old_settings_file_and_round_trips()
    {
        var dir = Path.Combine(Path.GetTempPath(), "zitech-noframe-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var path = Path.Combine(dir, "settings.json");
            File.WriteAllText(path, """{ "UiTheme": "light", "KompasPath": "C:\\K\\kStudy.exe", "KompasSyncMinutes": 5 }""");
            var old = AppSettings.Load(path);
            Assert.False(old.KompasNoFrame);
            var shell = new LinkShell(_doc);
            var links = new DrawingLinks(_kompas, shell, new TextInsertService(shell, _inline), old);
            Assert.False(links.NoFrame);
            links.NoFrame = true;
            Assert.True(old.KompasNoFrame);
            old.Save();
            Assert.True(AppSettings.Load(path).KompasNoFrame);
        }
        finally { Directory.Delete(dir, true); }
    }
}
