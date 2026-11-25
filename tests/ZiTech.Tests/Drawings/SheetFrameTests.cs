using System.Text.Json;
using ZiTech.Core.Drawings;
using ZiTech.Storage;

namespace ZiTech.Tests.Drawings;

/// <summary>«Без рамки»: оформление листа (рамка, всё вне неё, основная надпись, графа 26) не выводится никогда.</summary>
public sealed class SheetFrameTests
{
    private static readonly RectMm A3 = new(0, 0, 420, 297);

    private static IEnumerable<(double X, double Y)> Points(VectorItem i) => i switch
    {
        VectorLine l => Enumerable.Range(0, l.Points.Length / 2).Select(j => (l.Points[2 * j], l.Points[2 * j + 1])),
        VectorText t => [(t.X, t.Y)],
        VectorFill { Rects.Length: > 0 } f => Enumerable.Range(0, f.Rects.Length / 4)
            .Select(j => ((f.Rects[4 * j] + f.Rects[4 * j + 2]) / 2, (f.Rects[4 * j + 1] + f.Rects[4 * j + 3]) / 2)),
        _ => [],
    };

    private static bool InDecor(SheetFrame f, double x, double y) =>
        !SheetFrame.Contains(f.Allowed, x, y) || f.Blocks.Any(b => SheetFrame.Contains(SheetFrame.Grow(b, -1e-6), x, y));

    private static VectorText Text(string s, double x, double y) =>
        new(s, x, y, 1, 0, 0, 1, new VectorFont("GOST type A", -3.5, 0, true, 400), true, 0);

    [Fact]
    public void Gost_geometry_of_a3_frame_title_block_and_column_26()
    {
        var f = SheetFrame.ForSheet(A3, 420, 297)!;
        Assert.Equal(new RectMm(20, 5, 415, 292), f.Inner);
        Assert.Equal(new RectMm(230, 5, 415, 60), f.Stamp);
        Assert.Equal(new RectMm(20, 278, 90, 292), f.TopLeft);
        Assert.Equal(new RectMm(230, 5, 415, 20), SheetFrame.ForSheet(A3, 297, 420, 15)!.Stamp);    // форма 2а, ориентация любая
        Assert.Null(SheetFrame.ForSheet(new RectMm(0, 0, 840, 297), 420, 297));                       // два листа — не распознан
        Assert.True(f.IsDecor(10, 100) && f.IsDecor(20, 100) && f.IsDecor(300, 30) && f.IsDecor(50, 285));
        Assert.False(f.IsDecor(100, 100));
    }

    [Fact]
    public void Fixture_without_frame_has_nothing_in_frame_or_title_block_and_all_18_dimensions()
    {
        var full = SheetVectorTests.Shaft(out var source);
        var frame = SheetFrame.ForSheet(source.DocumentGabarit, 420, 297)!;
        Assert.Contains(full.Items, i => Points(i).Any(p => InDecor(frame, p.X, p.Y)));
        Assert.Contains(full.Items.OfType<VectorText>(), t => SheetFrame.Contains(frame.Stamp, t.X, t.Y));

        source.Frame = frame;
        var v = source.ReadVector(File.ReadAllBytes(SheetVectorTests.Fixture("shaft-dims.emf")));
        Assert.DoesNotContain(v.Items, i => Points(i).Any(p => InDecor(frame, p.X, p.Y)));
        Assert.Equal(18, source.Dimensions.Count);
        var texts = v.Items.OfType<VectorText>().ToList();
        Assert.All(source.Dimensions, d => Assert.Contains(texts, t =>
            SheetFrame.Contains(SheetFrame.Grow(d.Rect, 1.5), t.X, t.Y)));
        // Чертёж (линии видов) на месте: длинная осевая и контур вала
        Assert.True(v.Items.OfType<VectorLine>().Count() > full.Items.OfType<VectorLine>().Count() / 3);
    }

    [Fact]
    public void Technical_requirements_above_title_block_stay_title_block_and_frame_go()
    {
        var frame = SheetFrame.ForSheet(A3, 420, 297)!;
        var tt = new RectMm(235, 62, 410, 100);
        frame.Keep.Add(tt);
        var v = new SheetVector(A3, 0.5,
        [
            new VectorLine([20, 5, 20, 292, 415, 292, 415, 5, 20, 5], 0.6, 0),       // внутренняя рамка
            new VectorLine([0, 0, 420, 0], 0.2, 0),                                  // край листа
            new VectorLine([230, 60, 415, 60], 0.6, 0),                              // верх основной надписи
            new VectorLine([230, 40, 300, 40], 0.2, 0),                              // графа основной надписи
            new VectorLine([200, 50, 260, 50], 0.6, 0),                              // линия вида заходит в штамп
            Text("Д", 300, 30), Text("М", 320, 12),                                  // наименование, масштаб
            Text("К", 8, 150),                                                       // доп. графа в поле подшивки
            Text("Т", 30, 285),                                                      // графа 26
            Text("1", 240, 95), Text("2", 240, 80), Text("3", 240, 64),              // ТТ над штампом
            new VectorFill([300, 20, 302, 22], [], 0),                               // заливка в штампе
            Text("Ø", 236, 58),                                                      // надпись размера, залезшая в штамп
        ]);
        var dim = new RectMm(235, 56, 240, 59.5);
        var c = v.WithoutFrame(frame, [dim]);

        Assert.DoesNotContain(c.Items.OfType<VectorText>(), t => t.Text is "Д" or "М" or "К" or "Т");
        Assert.Equal(["1", "2", "3", "Ø"], c.Items.OfType<VectorText>().Select(t => t.Text));
        Assert.DoesNotContain(c.Items, i => i is VectorFill);
        var lines = c.Items.OfType<VectorLine>().ToList();
        var line = Assert.Single(lines);                                             // рамка и штамп выброшены, линия вида обрезана
        Assert.Equal(200, line.Points[0], 9);
        Assert.Equal(230 - SheetFrame.PadMm, line.Points[2], 9);
    }

    [Fact]
    public void Far_roughness_sign_moves_to_corner_or_above_the_drawing_near_one_stays()
    {
        var content = new RectMm(40, 70, 360, 240);
        var sign = new RectMm(340, 270, 405, 285);
        var corner = SheetFrame.PlaceSign(content, sign, 10, _ => true)!.Value;
        Assert.Equal(new RectMm(295, 225, 360, 240), corner);
        var above = SheetFrame.PlaceSign(content, sign, 10, _ => false)!.Value;
        Assert.Equal((295, 242, 360, 257), (above.X1, above.Y1, above.X2, above.Y2));
        Assert.Null(SheetFrame.PlaceSign(content, new RectMm(340, 245, 405, 260), 10, _ => true));
    }

    [Fact]
    public void Moved_sign_is_shifted_in_vector_and_frame_round_trips_json()
    {
        var frame = SheetFrame.ForSheet(A3, 420, 297)!;
        frame.Keep.Add(new RectMm(340, 270, 405, 285));
        frame.Moved = new RectMm(340, 270, 405, 285);
        frame.MoveDx = -45;
        frame.MoveDy = -45;
        var v = new SheetVector(A3, 0.5, [new VectorLine([341, 275, 345, 271], 0.2, 0), Text("R", 350, 276), Text("x", 100, 100)]);
        var c = v.WithoutFrame(frame);
        Assert.Equal([296, 230, 300, 226], Assert.IsType<VectorLine>(c.Items[0]).Points);
        Assert.Equal((305, 231), (((VectorText)c.Items[1]).X, ((VectorText)c.Items[1]).Y));
        Assert.Equal((100, 100), (((VectorText)c.Items[2]).X, ((VectorText)c.Items[2]).Y));

        var src = new SketchDrawingSource { DocumentGabarit = A3, Frame = frame };
        var back = JsonSerializer.Deserialize<SketchDrawingSource>(JsonSerializer.Serialize(src, ZitFile.JsonOptions), ZitFile.JsonOptions)!;
        Assert.Equal(frame.Stamp, back.Frame!.Stamp);
        Assert.Equal(frame.Moved, back.Frame.Moved);
        Assert.Equal(-45, back.Frame.MoveDx);
        Assert.Single(back.Frame.Keep);
        Assert.Null(JsonSerializer.Deserialize<SketchDrawingSource>("{\"CdwPath\":\"a.cdw\"}", ZitFile.JsonOptions)!.Frame);
    }
}
