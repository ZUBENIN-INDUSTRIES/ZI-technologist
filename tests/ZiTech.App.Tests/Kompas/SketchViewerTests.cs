using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ZiTech.App.ViewModels;
using ZiTech.App.Views.Kompas;
using ZiTech.App.Views.Sketches;
using ZiTech.App.Views.StepText;
using ZiTech.Core.Drawings;
using ZiTech.Core.Editing;
using ZiTech.Core.Model;
using ZiTech.Core.Text;
using ZiTech.Storage;

namespace ZiTech.App.Tests.Kompas;

/// <summary>
/// Просмотр эскиза (<see cref="SketchViewer"/>) на снимке настоящего чертежа: фикстуры <c>shaft-dims.emf</c> (EMF 1200 dpi)
/// и <c>shaft-dims.source.json</c> сняты с <c>shaft-dims.cdw</c> один раз (<see cref="KompasVectorTests"/>).
/// </summary>
[Collection(WpfCollection.Name)]
public sealed class SketchViewerTests(WpfApp wpf) : IDisposable
{
    private readonly DocumentViewModel _doc = new(TechProcess.CreateNew(), new ZitAssets(), null, null, null);
    private readonly LinkFakeKompas _kompas = new();
    private Operation _op = null!;
    private Step _step = null!;
    private LinkShell? _shell;
    private DrawingLinks? _links;

    public void Dispose() => _doc.Dispose();

    private static string Fixture(string name) => Path.Combine(Path.GetDirectoryName(KompasFixture.ShaftPath)!, name);
    private static byte[] Emf() => File.ReadAllBytes(Fixture("shaft-dims.emf"));

    private static SketchDrawingSource Source() =>
        JsonSerializer.Deserialize<SketchDrawingSource>(File.ReadAllText(Fixture("shaft-dims.source.json")), ZitFile.JsonOptions)!;

    /// <summary>Белая картинка размера экспорта КОМПАС: габарит + поле, 200 dpi.</summary>
    private static byte[] SheetPng(RectMm gabarit, double dpi = 200)
    {
        var k = dpi / 25.4;
        int w = (int)Math.Ceiling(gabarit.Width * k) + 8, h = (int)Math.Ceiling(gabarit.Height * k) + 8;
        var pixels = new byte[w * h];
        Array.Fill(pixels, (byte)255);
        return SketchImages.ToPng(BitmapSource.Create(w, h, 96, 96, PixelFormats.Gray8, null, pixels, w));
    }

    private DrawingLinks Links()
    {
        _shell ??= new LinkShell(_doc);
        return _links ??= new DrawingLinks(_kompas, _shell, new TextInsertService(_shell, new FakeInlineDialogs()));
    }

    /// <summary>ТП с операцией, переходом и эскизом чертежа; <paramref name="vector"/> — с векторным снимком.</summary>
    private Sketch AddSketch(bool vector = true, SketchDrawingSource? source = null)
    {
        source ??= Source();
        _op = new Operation { Name = "Токарная" };
        _doc.Execute(ProcessOps.AddOperation(_op));
        _step = new Step { Text = new RichText("Точить поверхность") };
        _doc.Execute(ProcessOps.AddStep(_op.Id, _step));
        var add = SketchOps.Add(_op.Id, SheetPng(source.DocumentGabarit), "png", new AssetsSketchStorage(_doc.Assets), vector: vector ? Emf() : null);
        add.Sketch.Source = source;
        Assert.True(_doc.Execute(add));
        return add.Sketch;
    }

    private SketchesViewModel Vm()
    {
        var links = Links();
        return new SketchesViewModel(_doc, _op, _shell!.Dialogs, new SketchFakePlatform(), _kompas, _shell.Log, a => a(), links);
    }

    /// <summary>Элемент создаётся и живёт в нити приложения.</summary>
    private void InWindow<T>(Func<T> create, Action<T> body, double width = 1000, double height = 700) where T : FrameworkElement
    {
        wpf.Run(() =>
        {
            var content = create();
            var host = new Window { Content = content is SketchViewer ? new Border { Background = Brushes.White, Child = content } : content, Width = width, Height = height, ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.Manual, Left = -4000, Top = 0 };
            host.Show();
            try
            {
                host.UpdateLayout();
                body(content);
            }
            finally { host.Close(); }
        });
    }

    private static (byte[] Pixels, int Width, int Height) Render(FrameworkElement e)
    {
        e.UpdateLayout();
        int w = (int)Math.Ceiling(e.ActualWidth), h = (int)Math.Ceiling(e.ActualHeight);
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, w, h));
            dc.DrawRectangle(new VisualBrush(e) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top }, null, new Rect(0, 0, w, h));
        }
        var bmp = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(visual);
        var pixels = new byte[w * h * 4];
        bmp.CopyPixels(pixels, w * 4, 0);
        if (Environment.GetEnvironmentVariable("ZITECH_SHOT_DIR") is { Length: > 0 } dir)
        {
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(bmp));
            using var f = File.Create(Path.Combine(dir, $"viewer-{DateTime.Now:HHmmss-fff}.png"));
            enc.Save(f);
        }
        return (pixels, w, h);
    }

    /// <summary>
    /// Толщина линии, пересекающей отрезок снимка поперёк: сумма «закрашенности» пикселей (сглаживание делит линию между
    /// соседними пикселями) вдоль столбца (<paramref name="vertical"/>) или строки через точку.
    /// </summary>
    private static double Thickness((byte[] Pixels, int Width, int Height) img, Point at, bool vertical, int reach = 6)
    {
        double sum = 0;
        int x0 = (int)Math.Floor(at.X), y0 = (int)Math.Floor(at.Y);
        for (var d = -reach; d <= reach; d++)
        {
            int x = vertical ? x0 : x0 + d, y = vertical ? y0 + d : y0;
            if (x < 0 || y < 0 || x >= img.Width || y >= img.Height) continue;
            var i = (y * img.Width + x) * 4;
            // самый тёмный канал: основная линия КОМПАС синяя (R = 51), тонкая — чёрная
            var darkest = Math.Min(img.Pixels[i], Math.Min(img.Pixels[i + 1], img.Pixels[i + 2]));
            sum += (255 - darkest) / 255.0;
        }
        return sum;
    }

    // Отрезки чертежа (мм листа): основная линия контура — горизонталь y = 205,05, x 100…137 (левее 120 поверх неё лежит выносная);
    // тонкая выносная — вертикаль x = 69,98, y 153…180.
    private static readonly (double X, double Y) OnThick = (125, 205.05);
    private static readonly (double X, double Y) OnThin = (69.98, 160);

    [Fact]
    public void Vector_sheet_draws_each_line_with_its_own_constant_pixel_width_at_any_zoom()
    {
        var sketch = AddSketch();
        var source = sketch.Source!;
        InWindow(() => new SketchViewer(), viewer =>
        {
            viewer.Show(sketch, null, EmfSheetReader.Read(Emf(), source.DocumentGabarit, source.VectorDpi));
            Assert.True(viewer.IsVector);
            Assert.True(viewer.IsFit);
            Assert.Equal([1.0, 2.0], viewer.Drawing!.ScreenWidths);
            var counts = viewer.Drawing.Counts;
            Assert.True(counts.Lines > 0 && counts.Fills > 0 && counts.Texts > 0, counts.ToString());

            // основная линия синяя (R = 51): полностью закрашенный пиксель даёт 204/255
            double Thick() => Thickness(Render(viewer), viewer.SheetToScreen(OnThick.X, OnThick.Y)!.Value, vertical: true) * 255 / 204;
            double Thin() => Thickness(Render(viewer), viewer.SheetToScreen(OnThin.X, OnThin.Y)!.Value, vertical: false);
            (double Thick, double Thin) Near()
            {
                viewer.CenterOnSheet(OnThick.X, OnThick.Y);
                var thick = Thick();
                viewer.CenterOnSheet(OnThin.X, OnThin.Y);
                return (thick, Thin());
            }

            var fit = (Thick(), Thin());
            var fitScale = viewer.View.Scale;
            viewer.ZoomBy(6);
            Near();
            viewer.ZoomBy(5);
            Assert.Equal(30, viewer.View.Scale / fitScale, 3);
            var far = Near();

            foreach (var (thick, thin) in new[] { fit, far })
            {
                Assert.InRange(thick, 1.7, 2.3);        // основная — 2 px
                Assert.InRange(thin, 0.8, 1.2);         // тонкая — 1 px
            }
        });
    }

    [Fact]
    public void Hit_test_and_highlight_follow_zoom_and_pan()
    {
        var sketch = AddSketch();
        var source = sketch.Source!;
        var picked = new List<long>();
        InWindow(() => new SketchViewer(), viewer =>
        {
            viewer.Picked += (_, id) => picked.Add(id);
            viewer.Show(sketch, null, EmfSheetReader.Read(Emf(), source.DocumentGabarit, source.VectorDpi));
            Assert.Null(viewer.HitAt(new Point(300, 300)));          // режим выключен — мимо
            viewer.IsActive = true;
            Assert.Equal(18, viewer.ShownRects);
            Render(viewer);
            Assert.Equal(18, viewer.DrawnRects);

            void AllHit()
            {
                foreach (var d in source.Dimensions)
                    Assert.Equal(d.Id, viewer.HitAt(viewer.CenterOf(d.Id)!.Value));
            }
            AllHit();

            var target = source.Dimensions[3];
            var before = viewer.CenterOf(target.Id)!.Value;
            viewer.ZoomAt(before, 8);
            Assert.False(viewer.IsFit);
            var after = viewer.CenterOf(target.Id)!.Value;
            Assert.Equal(before.X, after.X, 6);                       // точка под курсором осталась на месте
            Assert.Equal(before.Y, after.Y, 6);
            AllHit();

            viewer.PanBy(new Vector(-37, 21));
            var moved = viewer.CenterOf(target.Id)!.Value;
            Assert.Equal(after.X - 37, moved.X, 6);
            Assert.Equal(after.Y + 21, moved.Y, 6);
            AllHit();

            viewer.Hover(moved);
            Assert.Equal(target.Id, viewer.Hovered);
            Assert.Equal(System.Windows.Input.Cursors.Hand, viewer.Cursor);
            Assert.True(viewer.Click(moved));
            Assert.Equal([target.Id], picked);
            // рядом с надписью при большом масштабе — уже мимо (запас в мм листа, а не в пикселях)
            var r = target.Rect;
            var outside = viewer.SheetToScreen(Math.Max(r.X1, r.X2) + 3, (r.Y1 + r.Y2) / 2)!.Value;
            if (viewer.HitAt(outside) is null) Assert.False(viewer.Click(outside));

            viewer.Fit();
            Assert.True(viewer.IsFit);
            Assert.Equal(before.X, viewer.CenterOf(target.Id)!.Value.X, 6);
        });
    }

    [Fact]
    public void Zoom_and_pan_live_in_the_view_and_never_touch_the_document()
    {
        AddSketch();
        Links();
        var dirty = _doc.IsDirty;
        var undo = _doc.History.CanUndo;
        var changes = 0;
        _doc.Changed += (_, _) => changes++;
        InWindow(() => new SketchesView(Vm()), view =>
        {
            var viewer = view.PickLayer;
            Assert.True(viewer.IsVector);
            Assert.True(view.ViewModel.FitToWindow);
            viewer.ZoomAt(new Point(200, 150), 4);
            viewer.PanBy(new Vector(15, -10));
            Assert.False(view.ViewModel.FitToWindow);                 // кнопки и подпись знают про колесо
            Assert.Equal(viewer.Zoom, view.ViewModel.Zoom, 9);

            view.ViewModel.ZoomInCommand.Execute(null);               // «+» продолжает от того, что на экране
            Assert.Equal(view.ViewModel.Zoom, viewer.Zoom, 9);
            view.ViewModel.FitCommand.Execute(null);
            Assert.True(viewer.IsFit);
            view.ViewModel.ZoomActualCommand.Execute(null);
            Assert.Equal(96 / 25.4, viewer.View.Scale, 6);            // 100 % — лист как на бумаге
            view.ViewModel.Dispose();
        });
        Assert.Equal(dirty, _doc.IsDirty);
        Assert.Equal(undo, _doc.History.CanUndo);
        Assert.Equal(0, changes);
    }

    [Fact]
    public void Pick_mode_is_on_by_default_and_panel_has_fit_button()
    {
        AddSketch();
        var links = Links();
        Assert.True(links.PickMode);
        _doc.SelectedObject = _op;
        InWindow(() => new SketchPanelView(_doc, _shell!, new SketchFakePlatform(), _kompas, open: () => true, post: a => a(), links: links), panel =>
        {
            var viewer = panel.PickLayer!;
            Assert.True(viewer.IsVector);
            Assert.True(viewer.IsActive);                              // без нажатий: наведение подсвечивает, щелчок вставляет
            Assert.Equal(18, viewer.ShownRects);
            Assert.True(panel.PickToggle!.IsChecked);
            Assert.Equal("operation.sketch.fit", ZiTech.App.UI.Hints.Hint.GetKey(panel.FitButton!));

            viewer.ZoomAt(new Point(50, 50), 5);
            Assert.False(viewer.IsFit);
            panel.FitButton!.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            Assert.True(viewer.IsFit);

            panel.PickToggle.IsChecked = false;                        // значок выключает режим
            Assert.False(links.PickMode);
            Assert.False(viewer.IsActive);
            panel.Dispose();
        }, 520, 700);
    }

    [Fact]
    public void Click_inserts_link_from_saved_snapshot_without_kompas()
    {
        var sketch = AddSketch();
        var links = Links();
        _kompas.IsAvailable = false;                                    // КОМПАС не установлен
        _kompas.Snapshot = null;
        _doc.SelectedObject = _step;
        var saved = sketch.Source!.Details!.First(d => d.Tolerance == "k6");      // Ø30k6
        Assert.True(links.PickAsync(_doc, sketch, saved.Id).GetAwaiter().GetResult());
        Assert.Equal(0, _kompas.Reads);
        var dim = Assert.Single(_step.Text.Objects.OfType<DimensionObj>());
        Assert.Equal((30.0, true, "k", 6), (dim.Nominal, dim.Diameter, dim.Deviation, dim.Grade));
        Assert.Equal((saved.Id, sketch.Id, DrawingLinkStatus.Ok), (dim.Link!.ObjectId, dim.Link.SketchId, dim.Link.Status));
        Assert.Equal(sketch.Source.ReadAtUtc, dim.Link.CheckedAtUtc);
        Assert.Empty(_shell!.DialogsFake.Errors);
        Assert.True(_doc.History.CanUndo);
        _doc.Undo();
        Assert.Empty(_step.Text.Objects.OfType<DimensionObj>());
    }

    [Fact]
    public void Old_sketch_without_snapshot_and_vector_shows_bitmap_and_reads_kompas_on_click()
    {
        // Эскиз, каким его писала прежняя версия: только Id и прямоугольники надписей.
        var old = Source();
        old.Details = null;
        old.ReadAtUtc = null;
        old.VectorDpi = 0;
        var full = Source();
        var sketch = AddSketch(vector: false, source: old);
        Assert.Equal("", sketch.VectorFileName);
        var links = Links();
        InWindow(() => new SketchesView(Vm()), view =>
        {
            var viewer = view.PickLayer;
            Assert.False(viewer.IsVector);
            Assert.NotNull(viewer.Bitmap);
            Assert.True(viewer.IsActive);
            Assert.Equal(18, viewer.ShownRects);
            viewer.ZoomAt(new Point(100, 100), 3);                    // картинку тоже можно приблизить
            foreach (var d in old.Dimensions)
                Assert.Equal(d.Id, viewer.HitAt(viewer.CenterOf(d.Id)!.Value));
            view.ViewModel.Dispose();                                 // дальше документ правится из нити теста
        });

        _doc.SelectedObject = _step;
        var id = full.Details!.First(d => d.Tolerance == "h7").Id;
        _kompas.Snapshot = new DrawingSnapshot(old.CdwPath, old.DocumentGabarit, full.Details!, DateTime.UtcNow);
        Assert.True(links.PickAsync(_doc, sketch, id).GetAwaiter().GetResult());
        Assert.Equal(1, _kompas.Reads);                                 // старому эскизу нужен КОМПАС
        Assert.Equal(40, Assert.Single(_step.Text.Objects.OfType<DimensionObj>()).Nominal);
    }

    [Fact]
    public void Automation_peer_exposes_zoom_as_range_value_and_position_as_scroll()
    {
        var sketch = AddSketch();
        var source = sketch.Source!;
        InWindow(() => new SketchViewer(), viewer =>
        {
            viewer.Show(sketch, null, EmfSheetReader.Read(Emf(), source.DocumentGabarit, source.VectorDpi));
            var peer = UIElementAutomationPeer.CreatePeerForElement(viewer);
            var zoom = Assert.IsAssignableFrom<IRangeValueProvider>(peer.GetPattern(PatternInterface.RangeValue));
            var scroll = Assert.IsAssignableFrom<IScrollProvider>(peer.GetPattern(PatternInterface.Scroll));
            Assert.Equal(100, zoom.Value, 6);
            Assert.False(scroll.HorizontallyScrollable);

            var fit = viewer.View.Scale;
            zoom.SetValue(800);
            Assert.Equal(fit * 8, viewer.View.Scale, 6);
            scroll.SetScrollPercent(25, 60);
            Assert.Equal(25, scroll.HorizontalScrollPercent, 6);
            Assert.Equal(60, scroll.VerticalScrollPercent, 6);
            var center = viewer.ScreenToSheet(new Point(viewer.ActualWidth / 2, viewer.ActualHeight / 2))!.Value;
            Assert.Equal(-0.5 + 421 * 0.25, center.X, 6);              // снимок — габарит 420 × 297 с полем 0,5 мм
            Assert.Equal(297.5 - 298 * 0.60, center.Y, 6);

            zoom.SetValue(100);
            Assert.True(viewer.IsFit);
        });
    }

    [Fact]
    public void Resync_replaces_png_vector_and_snapshot_together_and_undo_returns_them()
    {
        var sketch = AddSketch();
        var links = Links();
        _doc.SelectedObject = _step;
        var source = sketch.Source!;
        var k6 = source.Details!.First(d => d.Tolerance == "k6");
        Assert.True(links.PickAsync(_doc, sketch, k6.Id).GetAwaiter().GetResult());
        var (oldPng, oldEmf) = (_doc.Assets.Get(sketch.FileName), _doc.Assets.Get(sketch.VectorFileName));

        // В чертеже Ø30k6 стал Ø32k6; мост отдаёт новый лист — без вектора (подставной мост его не умеет).
        _kompas.Snapshot = new DrawingSnapshot(source.CdwPath, source.DocumentGabarit,
            source.Details!.Select(d => d.Id == k6.Id ? d with { Nominal = 32, NominalText = "32" } : d).ToList(), DateTime.UtcNow);
        _kompas.Png = SheetPng(source.DocumentGabarit, 100);
        var outcome = links.SyncAsync(_doc).GetAwaiter().GetResult()!;
        Assert.True(outcome.Applied);
        Assert.Equal(1, outcome.Sketches);
        Assert.Equal(32, sketch.Source!.Find(k6.Id)!.Nominal);          // снимок размеров обновился вместе с картинкой
        Assert.Equal("", sketch.VectorFileName);                       // старый вектор не от этой картинки — убран
        Assert.Equal(0, sketch.Source.VectorDpi);
        Assert.Same(_kompas.Png, _doc.Assets.Get(sketch.FileName));

        _doc.Undo();
        Assert.Same(oldPng, _doc.Assets.Get(sketch.FileName));
        Assert.Same(oldEmf, _doc.Assets.Get(sketch.VectorFileName));
        Assert.Equal(30, sketch.Source!.Find(k6.Id)!.Nominal);
        Assert.Equal(DrawingLinks.VectorDpi, sketch.Source.VectorDpi);
    }

    /// <summary>Чертёж без рамки — объединённый габарит надписей размеров фикстуры (виды вала).</summary>
    private static RectMm ContentOf(SketchDrawingSource s) => new(
        s.Dimensions.Min(d => Math.Min(d.Rect.X1, d.Rect.X2)), s.Dimensions.Min(d => Math.Min(d.Rect.Y1, d.Rect.Y2)),
        s.Dimensions.Max(d => Math.Max(d.Rect.X1, d.Rect.X2)), s.Dimensions.Max(d => Math.Max(d.Rect.Y1, d.Rect.Y2)));

    private static void AssertHitsAll(SketchDrawingSource source, byte[] png)
    {
        var bmp = SketchImages.Decode(png)!;
        var map = source.CreateMap(bmp.PixelWidth, bmp.PixelHeight);
        Assert.InRange(Math.Abs(map.OffsetX), 0, 1e-6);                     // вырезка ровно по пикселям: сдвига нет
        Assert.InRange(Math.Abs(map.OffsetY), 0, 1e-6);
        foreach (var (id, r) in source.Dimensions)
        {
            var (px, py) = map.ToPixel((r.X1 + r.X2) / 2, (r.Y1 + r.Y2) / 2);
            Assert.InRange(px, 0, bmp.PixelWidth);
            Assert.InRange(py, 0, bmp.PixelHeight);
            Assert.Equal(id, map.HitTest(px, py, source.Dimensions));
        }
    }

    [Fact]
    public void No_frame_capture_crops_png_to_drawing_and_hit_test_stays_on_labels()
    {
        var full = Source();
        _kompas.Snapshot = new DrawingSnapshot(full.CdwPath, full.DocumentGabarit, full.Details!, DateTime.UtcNow, ContentOf(full));
        _kompas.Png = SheetPng(full.DocumentGabarit);
        var links = Links();
        links.NoFrame = true;
        wpf.Run(() =>
        {
            var cap = links.CaptureAsync(full.CdwPath).GetAwaiter().GetResult()!;
            var src = cap.Source!;
            Assert.True(src.NoFrame);
            var crop = src.Crop!.Value;
            Assert.True(crop.Width < full.DocumentGabarit.Width - 20 && crop.Height < full.DocumentGabarit.Height - 20);
            var content = ContentOf(full);
            Assert.InRange(content.X1 - Math.Min(crop.X1, crop.X2), SheetCrop.MarginMm - 0.2, SheetCrop.MarginMm + 0.2);
            var bmp = SketchImages.Decode(cap.Png)!;
            Assert.Equal(Math.Round(crop.Width * 200 / 25.4), bmp.PixelWidth, 0);
            AssertHitsAll(src, cap.Png);

            // Вектор хранится целиком, режется при чтении — та же рамка, что у картинки
            src.VectorDpi = full.VectorDpi;
            var v = src.ReadVector(Emf());
            Assert.Equal(crop, v.Extent);

            links.NoFrame = false;                                           // тумблер выкл. — лист целиком
            var whole = links.CaptureAsync(full.CdwPath).GetAwaiter().GetResult()!;
            Assert.Null(whole.Source!.Crop);
            Assert.False(whole.Source.NoFrame);
            Assert.Same(_kompas.Png, whole.Png);
        });
    }

    [Fact]
    public void Resync_keeps_no_frame_mode_of_the_sketch_whatever_the_toggle()
    {
        var full = Source();
        full.NoFrame = true;
        var sketch = AddSketch(source: full);
        var links = Links();
        links.NoFrame = false;
        _doc.SelectedObject = _step;
        var k6 = full.Details!.First(d => d.Tolerance == "k6");
        Assert.True(links.PickAsync(_doc, sketch, k6.Id).GetAwaiter().GetResult());

        _kompas.Snapshot = new DrawingSnapshot(full.CdwPath, full.DocumentGabarit,
            full.Details!.Select(d => d.Id == k6.Id ? d with { Nominal = 32, NominalText = "32" } : d).ToList(), DateTime.UtcNow, ContentOf(full));
        _kompas.Png = SheetPng(full.DocumentGabarit);
        wpf.Run(() =>
        {
            Assert.True(links.SyncAsync(_doc).GetAwaiter().GetResult()!.Applied);
            Assert.True(sketch.Source!.NoFrame);
            Assert.NotNull(sketch.Source.Crop);
            AssertHitsAll(sketch.Source, _doc.Assets.Get(sketch.FileName)!);
        });
    }
}
