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
