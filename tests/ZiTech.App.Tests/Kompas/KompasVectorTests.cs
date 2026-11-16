using System.IO;
using System.Text.Json;
using Xunit.Abstractions;
using ZiTech.App.Views.Kompas;
using ZiTech.Core.Drawings;
using ZiTech.Core.Editing;
using ZiTech.Core.Model;
using ZiTech.Core.Text;
using ZiTech.Storage;

namespace ZiTech.App.Tests.Kompas;

/// <summary>
/// Векторный снимок листа на живом КОМПАС. Заодно — источник фикстур (один раз, вручную):
/// <c>ZITECH_WRITE_FIXTURES=1</c> — пишет <c>tests/fixtures/kompas/shaft-dims.emf</c> и <c>shaft-dims.source.json</c>;
/// <c>ZITECH_DEMO_ZIT=путь.zit</c> — пишет ТП с эскизом этого чертежа (для снимков окна).
/// </summary>
public class KompasVectorTests(KompasFixture kompas, ITestOutputHelper output) : IClassFixture<KompasFixture>
{
    [KompasFact]
    public async Task Capture_gives_vector_snapshot_whose_texts_lie_in_dimension_rects()
    {
        if (!kompas.Ready) return;
        var cap = await DrawingLinks.CaptureAsync(kompas.Bridge, KompasFixture.ShaftPath);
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
