using System.IO;
using System.Text.Json;
using Xunit.Abstractions;
using ZiTech.App.Views.Kompas;
using ZiTech.Core.Drawings;
using ZiTech.Core.Editing;
using ZiTech.Core.Model;
using ZiTech.Core.Text;
using ZiTech.Kompas;
using ZiTech.Storage;

namespace ZiTech.App.Tests.Kompas;

/// <summary>
/// Векторный снимок листа на живом КОМПАС. Заодно — источник фикстур (один раз, вручную):
/// <c>ZITECH_WRITE_FIXTURES=1</c> — пишет <c>tests/fixtures/kompas/shaft-dims.emf</c> и <c>shaft-dims.source.json</c>;
/// <c>ZITECH_DEMO_ZIT=путь.zit</c> — пишет ТП с эскизом этого чертежа (для снимков окна).
/// </summary>
[Collection(KompasCollection.Name)]
public class KompasVectorTests(KompasFixture kompas, ITestOutputHelper output)
{
    [KompasFact]
    public async Task Capture_gives_vector_snapshot_whose_texts_lie_in_dimension_rects()
    {
        if (!kompas.Ready) return;
        var cap = await SketchCaptures.CaptureAsync(kompas.Bridge, KompasFixture.ShaftPath);
        Assert.True(cap is not null, kompas.Bridge.LastError);
        var source = cap!.Source!;
        Assert.NotNull(cap.Vector);
        Assert.Equal(DrawingLinks.VectorDpi, source.VectorDpi);
        Assert.Equal(18, source.Details!.Count);
        output.WriteLine($"PNG {cap.Png.Length} байт, EMF {cap.Vector!.Length} байт");

        var vector = EmfSheetReader.Read(cap.Vector, source.DocumentGabarit, source.VectorDpi);
        Assert.Equal(new RectMm(0, 0, 420, 297), vector.Gabarit);
        var texts = vector.Items.OfType<VectorText>().ToList();
        Assert.All(source.Dimensions, d =>
            Assert.Contains(texts, t => Inside(d.Rect, t.X, t.Y, 1.5)));

        if (Environment.GetEnvironmentVariable("ZITECH_WRITE_FIXTURES") == "1")
        {
            var dir = Path.GetDirectoryName(KompasFixture.ShaftPath)!;
            File.WriteAllBytes(Path.Combine(dir, "shaft-dims.emf"), cap.Vector);
            source.CdwPath = @"C:\cad\shaft-dims.cdw";
            File.WriteAllText(Path.Combine(dir, "shaft-dims.source.json"), JsonSerializer.Serialize(source, ZitFile.JsonOptions));
            output.WriteLine("фикстуры записаны: " + dir);
        }
        if (Environment.GetEnvironmentVariable("ZITECH_DEMO_ZIT") is { Length: > 0 } zit)
        {
            source.CdwPath = KompasFixture.ShaftPath;
            var p = TechProcess.CreateNew();
            var op = new Operation { Number = "005", Name = "Токарная" };
            op.Children.Add(new Step { Number = "1", Text = new RichText("Точить поверхность, выдерживая размер ") });
            p.Children.Add(op);
            var assets = new ZitAssets();
            var add = SketchOps.Add(op.Id, cap.Png, "png", new MemoryStorage(assets), vector: cap.Vector);
            add.Sketch.Source = source;
            add.Do(p);
            ZitFile.Save(zit, p, assets);
            output.WriteLine("ТП записан: " + zit);
        }
    }

    [KompasFact]
    public async Task No_frame_capture_has_no_frame_or_title_block_and_keeps_all_dimensions()
    {
        if (!kompas.Ready) return;
        var cap = await SketchCaptures.CaptureAsync(kompas.Bridge, KompasFixture.ShaftPath, DrawingLinks.Dpi, noFrame: true);
        Assert.True(cap is not null, kompas.Bridge.LastError);
        var source = cap!.Source!;
        var content = cap.Snapshot!.Content;
        output.WriteLine($"чертёж {content}, вырезка {source.Crop}");
        Assert.True(source.NoFrame);
        var crop = Assert.NotNull(source.Crop);
        var c = Assert.NotNull(content);
        // A3 420×297: внутренняя рамка 20…415 × 5…292, основная надпись 230…415 × 5…60
        Assert.True(crop.Width < 400 && crop.Height < 280, $"{crop}");
        Assert.True(c.X1 > 20 && c.X2 < 415 && c.Y1 > 5 && c.Y2 < 292, $"{c}");
        Assert.True(c.X2 < 230 || c.Y1 > 60, $"чертёж заходит на основную надпись: {c}");
        Assert.Equal(18, source.Dimensions.Count);
        Assert.All(source.Dimensions, d => Assert.True(Inside(crop, (d.Rect.X1 + d.Rect.X2) / 2, (d.Rect.Y1 + d.Rect.Y2) / 2, 0), $"{d.Id}"));

        // Картинка = вырезка; надписи под своими прямоугольниками; по краю (поле) — ни одной тёмной точки рамки
        var bmp = new System.Windows.Media.Imaging.FormatConvertedBitmap(
            ZiTech.App.Views.Sketches.SketchImages.Decode(cap.Png), System.Windows.Media.PixelFormats.Gray8, null, 0);
        var map = source.CreateMap(bmp.PixelWidth, bmp.PixelHeight);
        Assert.InRange(Math.Abs(map.OffsetX) + Math.Abs(map.OffsetY), 0, 1e-6);
        foreach (var (id, r) in source.Dimensions)
        {
            var (px, py) = map.ToPixel((r.X1 + r.X2) / 2, (r.Y1 + r.Y2) / 2);
            Assert.Equal(id, map.HitTest(px, py, source.Dimensions));
        }
        var pixels = new byte[bmp.PixelWidth * bmp.PixelHeight];
        bmp.CopyPixels(pixels, bmp.PixelWidth, 0);
        var band = (int)(2 * map.PixelsPerMm);
        var dark = 0;
        for (var y = 0; y < bmp.PixelHeight; y++)
            for (var x = 0; x < bmp.PixelWidth; x++)
                if ((x < band || y < band || x >= bmp.PixelWidth - band || y >= bmp.PixelHeight - band) && pixels[y * bmp.PixelWidth + x] < 128) dark++;
        Assert.Equal(0, dark);

        // Вектор — по той же вырезке; знаков основной надписи нет
        Assert.NotNull(cap.Vector);
        var full = EmfSheetReader.Read(cap.Vector!, source.DocumentGabarit, source.VectorDpi);
        var cut = source.ReadVector(cap.Vector!);
        Assert.Equal(crop, cut.Extent);
        var stampTexts = full.Items.OfType<VectorText>().Count(t => t.X > 230 && t.Y < 60);
        output.WriteLine($"вектор: {full.Items.Count} → {cut.Items.Count}, знаков в основной надписи {stampTexts}");
        Assert.True(stampTexts > 0);
        Assert.DoesNotContain(cut.Items.OfType<VectorText>(), t => t.X > 230 && t.Y < 60);
        var texts = cut.Items.OfType<VectorText>().ToList();
        Assert.All(source.Dimensions, d => Assert.Contains(texts, t => Inside(d.Rect, t.X, t.Y, 1.5)));

        if (Environment.GetEnvironmentVariable("ZITECH_DEMO_ZIT") is { Length: > 0 } zit)
        {
            source.CdwPath = KompasFixture.ShaftPath;
            var p = TechProcess.CreateNew();
            var op = new Operation { Number = "005", Name = "Токарная" };
            op.Children.Add(new Step { Number = "1", Text = new RichText("Точить поверхность, выдерживая размер ") });
            p.Children.Add(op);
            var assets = new ZitAssets();
            var add = SketchOps.Add(op.Id, cap.Png, "png", new MemoryStorage(assets), vector: cap.Vector);
            add.Sketch.Source = source;
            add.Do(p);
            ZitFile.Save(Path.ChangeExtension(zit, null) + "-noframe.zit", p, assets);
        }
    }

    /// <summary>
    /// Копия вала во временной папке с ТТ над основной надписью и знаком «√ Ra 12,5 (√)» в углу рамки — обычная
    /// компоновка, при которой прямоугольник «видов + ТТ» накрывал штамп. Файл пользователя не меняется.
    /// </summary>
    private string CopyWithTechnicalRequirements(string dir)
    {
        var copy = Path.Combine(dir, "shaft-dims-tt.cdw");
        File.Copy(KompasFixture.ShaftPath, copy, true);
        var app = typeof(KompasBridge).GetField("_app7", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
            .GetValue(kompas.Bridge)!;
        var docs = ComLate.Get(app, "Documents")!;
        var doc = ComLate.Call(docs, "Open", copy, false, false)!;
        try
        {
            var drawing = new Guid("c2214318-5c89-40f8-a25c-c87d08b490f4");      // IDrawingDocument
            var tt = ComLate.CallAs(doc, drawing, "TechnicalDemand", true)!;
            var text = ComLate.Get(tt, "Text")!;
            foreach (var s in new[] { "1. *Размеры для справок.", "2. Неуказанные предельные отклонения размеров: H14, h14, ±IT14/2.", "3. Острые кромки притупить." })
                ComLate.Set(ComLate.Call(text, "Add")!, "Str", s);
            try
            {
                ComLate.Set(tt, "AutoPlacement", false);
                ComLate.Set(tt, "BlocksGabarits", new double[] { 232, 64, 413, 100 });      // над основной надписью A3 (230…415 × 5…60)
            }
            catch (Exception e) when (e is System.Runtime.InteropServices.COMException or System.Reflection.TargetInvocationException or MissingMethodException)
            {
                output.WriteLine("ТТ: размещение не задано — " + e.GetBaseException().Message);
            }
            ComLate.Call(tt, "Update");
            var rough = ComLate.CallAs(doc, drawing, "SpecRough", true)!;
            ComLate.Set(rough, "Text", "Ra 12,5");
            ComLate.Set(rough, "AddSign", true);
            ComLate.Call(rough, "Update");
            ComLate.Call(doc, "Save");
        }
        finally { ComLate.Call(doc, "Close", 0); ComLate.Release(doc); ComLate.Release(docs); }
        return copy;
    }

    [KompasFact]
    public async Task No_frame_capture_with_technical_requirements_above_title_block_drops_title_block_keeps_tt()
    {
        if (!kompas.Ready) return;
        var dir = Environment.GetEnvironmentVariable("ZITECH_NOFRAME_DIR") is { Length: > 0 } keep ? keep
            : Directory.CreateTempSubdirectory("zitech-noframe-").FullName;
        try
        {
            var cdw = CopyWithTechnicalRequirements(dir);
            var cap = await SketchCaptures.CaptureAsync(kompas.Bridge, cdw, DrawingLinks.Dpi, noFrame: true);
            Assert.True(cap is not null, kompas.Bridge.LastError);
            var source = cap!.Source!;
            Assert.NotNull(source.Frame);
            var frame = source.Frame!;
            var crop = Assert.NotNull(source.Crop);
            var tt = frame.Keep.Where(r => cap.Snapshot!.Rough is not { } s || r != s).ToList();
            output.WriteLine($"ТТ {string.Join("; ", tt)}, знак {cap.Snapshot!.Rough}, сдвиг {frame.MoveDx:F1};{frame.MoveDy:F1}, вырезка {crop}");
            Assert.NotEmpty(tt);
            Assert.Equal(new RectMm(230, 5, 415, 60), frame.Stamp);
            Assert.Equal(18, source.Dimensions.Count);

            // Вектор: ни одного знака основной надписи и ничего в рамке; ТТ и все размеры — на месте
            var full = EmfSheetReader.Read(cap.Vector!, source.DocumentGabarit, source.VectorDpi);
            var cut = source.ReadVector(cap.Vector!);
            Assert.Contains(full.Items.OfType<VectorText>(), t => SheetFrame.Contains(frame.Stamp, t.X, t.Y));
            Assert.DoesNotContain(cut.Items.OfType<VectorText>(), t => SheetFrame.Contains(frame.Stamp, t.X, t.Y)
                && !source.Dimensions.Any(d => Inside(d.Rect, t.X, t.Y, 1)));
            Assert.DoesNotContain(cut.Items.OfType<VectorLine>(), l =>
                Enumerable.Range(0, l.Points.Length / 2).Any(j => !SheetFrame.Contains(SheetFrame.Grow(frame.Inner, -0.5), l.Points[2 * j], l.Points[2 * j + 1])));
            var ttTexts = cut.Items.OfType<VectorText>().Count(t => tt.Any(r => Inside(r, t.X, t.Y, 1)));
            output.WriteLine($"вектор: {full.Items.Count} → {cut.Items.Count}, знаков ТТ {ttTexts}");
            Assert.True(ttTexts > 20, $"знаков ТТ {ttTexts}");
            var texts = cut.Items.OfType<VectorText>().ToList();
            Assert.All(source.Dimensions, d => Assert.Contains(texts, t => Inside(d.Rect, t.X, t.Y, 1.5)));

            // Картинка: края вырезки чистые, в области штампа (вне ТТ и размеров) — ни одной тёмной точки
            var bmp = new System.Windows.Media.Imaging.FormatConvertedBitmap(
                ZiTech.App.Views.Sketches.SketchImages.Decode(cap.Png), System.Windows.Media.PixelFormats.Gray8, null, 0);
            var map = source.CreateMap(bmp.PixelWidth, bmp.PixelHeight);
            var pixels = new byte[bmp.PixelWidth * bmp.PixelHeight];
            bmp.CopyPixels(pixels, bmp.PixelWidth, 0);
            int edge = 0, stamp = 0, ttDark = 0;
            var band = (int)(1.5 * map.PixelsPerMm);
            for (var y = 0; y < bmp.PixelHeight; y++)
                for (var x = 0; x < bmp.PixelWidth; x++)
                {
                    if (pixels[y * bmp.PixelWidth + x] >= 128) continue;
                    if (x < band || y < band || x >= bmp.PixelWidth - band || y >= bmp.PixelHeight - band) edge++;
                    var (mx, my) = map.ToMm(x + 0.5, y + 0.5);
                    if (tt.Any(r => Inside(r, mx, my, 1))) ttDark++;
                    else if (Inside(frame.Stamp, mx, my, 0.6) && !source.Dimensions.Any(d => Inside(d.Rect, mx, my, 1))) stamp++;
                }
            output.WriteLine($"PNG {bmp.PixelWidth}×{bmp.PixelHeight}: тёмных у края {edge}, в штампе {stamp}, в ТТ {ttDark}");
            Assert.Equal(0, edge);
            Assert.Equal(0, stamp);
            Assert.True(ttDark > 100);

            if (Environment.GetEnvironmentVariable("ZITECH_DEMO_ZIT") is { Length: > 0 } zit)
            {
                source.CdwPath = cdw;
                var p = TechProcess.CreateNew();
                var op = new Operation { Number = "005", Name = "Токарная" };
                op.Children.Add(new Step { Number = "1", Text = new RichText("Точить поверхность, выдерживая размер ") });
                p.Children.Add(op);
                var assets = new ZitAssets();
                var add = SketchOps.Add(op.Id, cap.Png, "png", new MemoryStorage(assets), vector: cap.Vector);
                add.Sketch.Source = source;
                add.Do(p);
                ZitFile.Save(zit, p, assets);
                File.WriteAllBytes(Path.ChangeExtension(zit, ".png"), cap.Png);
            }
        }
        finally
        {
            if (Environment.GetEnvironmentVariable("ZITECH_NOFRAME_DIR") is not { Length: > 0 })
                try { Directory.Delete(dir, true); } catch (IOException) { /* КОМПАС ещё держит файл */ }
        }
    }

    internal static bool Inside(RectMm r, double x, double y, double pad) =>
        x >= Math.Min(r.X1, r.X2) - pad && x <= Math.Max(r.X1, r.X2) + pad
        && y >= Math.Min(r.Y1, r.Y2) - pad && y <= Math.Max(r.Y1, r.Y2) + pad;

    private sealed class MemoryStorage(ZitAssets assets) : ISketchStorage
    {
        public void Put(string fileName, byte[] data) => assets.Set(fileName, data);
        public void Remove(string fileName) => assets.Remove(fileName);
        public byte[]? TryGet(string fileName) => assets.Contains(fileName) ? assets.Get(fileName) : null;
    }
}
