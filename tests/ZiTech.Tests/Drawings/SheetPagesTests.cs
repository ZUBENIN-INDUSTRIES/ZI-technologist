using System.Text.Json;
using ZiTech.Core.Drawings;
using ZiTech.Core.Text;
using ZiTech.Storage;

namespace ZiTech.Tests.Drawings;

/// <summary>«Без рамки» на любых листах: ориентации, форматы, многолистовой чертёж, виды за краем листа, рамка из вектора.</summary>
public sealed class SheetPagesTests
{
    private static VectorText Text(string s, double x, double y) =>
        new(s, x, y, 1, 0, 0, 1, new VectorFont("GOST type A", -3.5, 0, true, 400), true, 0);

    /// <summary>Рамка листа, как её рисует КОМПАС: край листа тонкой, внутренняя рамка и верх штампа — основной.</summary>
    private static IEnumerable<VectorItem> Decor(SheetPage p)
    {
        var s = p.Sheet; var i = p.Inner; var st = p.Stamp; var g = p.Graph26Rect;
        yield return new VectorLine([s.X1, s.Y1, s.X2, s.Y1, s.X2, s.Y2, s.X1, s.Y2, s.X1, s.Y1], 0.1, 0);
        yield return new VectorLine([i.X1, i.Y1, i.X2, i.Y1, i.X2, i.Y2, i.X1, i.Y2, i.X1, i.Y1], 0.6, 0);
        yield return new VectorLine([st.X1, st.Y2, st.X2, st.Y2], 0.6, 0);
        yield return new VectorLine([st.X1, st.Y1, st.X1, st.Y2], 0.6, 0);
        yield return new VectorLine([g.X1, g.Y1, g.X2, g.Y1, g.X2, g.Y2, g.X1, g.Y2, g.X1, g.Y1], 0.6, 0);
        yield return Text("Д", st.X1 + 100, st.Y1 + 10);
        yield return Text("26", (g.X1 + g.X2) / 2, (g.Y1 + g.Y2) / 2);
        yield return Text("П", s.X1 + 10, s.Y1 + 40);                          // доп. графы в поле подшивки
    }

    private static IEnumerable<(double X, double Y)> Points(VectorItem i) => i switch
    {
        VectorLine l => Enumerable.Range(0, l.Points.Length / 2).Select(j => (l.Points[2 * j], l.Points[2 * j + 1])),
        VectorText t => [(t.X, t.Y)],
        _ => [],
    };

    [Fact]
    public void Graph_26_sits_where_gost_puts_it_for_each_format_and_orientation()
    {
        var a4 = SheetPage.Create(new RectMm(0, 0, 210, 297));
        Assert.Equal(Graph26Place.TopLeft, a4.Graph26);
        Assert.Equal(new RectMm(20, 278, 90, 292), a4.Graph26Rect);
        Assert.Equal(new RectMm(20, 5, 205, 60), a4.Stamp);                     // A4: основная надпись во всю ширину рамки

        var a2v = SheetPage.Create(new RectMm(0, 0, 420, 594));                 // вертикальный A2: графа 26 справа вверху, повёрнута
        Assert.Equal(Graph26Place.TopRight, a2v.Graph26);
        Assert.Equal(new RectMm(401, 519, 415, 589), a2v.Graph26Rect);
        Assert.Equal(Graph26Place.TopRight, SheetPage.Create(new RectMm(0, 0, 297, 420)).Graph26);  // A3 вертикальный
        Assert.Equal(Graph26Place.TopLeft, SheetPage.Create(new RectMm(0, 0, 420, 297)).Graph26);   // A3 горизонтальный
        Assert.Equal(Graph26Place.TopLeft, SheetPage.Create(new RectMm(0, 0, 841, 594)).Graph26);   // A1
        Assert.Equal(Graph26Place.TopLeft, SheetPage.Create(new RectMm(0, 0, 1189, 420)).Graph26);  // A3×4 горизонтальный
        Assert.Equal(new RectMm(1184 - 185, 5, 1184, 60), SheetPage.Create(new RectMm(0, 0, 1189, 420)).Stamp);
    }

    [Fact]
    public void Vertical_a4_and_a1_lose_frame_stamp_column_26_and_binding_field_keep_drawing()
    {
        foreach (var sheet in new[] { new RectMm(0, 0, 210, 297), new RectMm(0, 0, 841, 594), new RectMm(0, 0, 420, 594) })
        {
            var frame = SheetFrame.ForSheet(sheet, sheet.Width, sheet.Height)!;
            var page = frame.Pages[0];
            var view = new VectorLine([40, 100, 150, 100, 150, 200], 0.6, 0);
            var v = new SheetVector(sheet, 0.5, [.. Decor(page), view, Text("Ø", 60, 150)]);
            var c = v.WithoutFrame(frame);
            Assert.DoesNotContain(c.Items.OfType<VectorText>(), t => t.Text is "Д" or "26" or "П");
            Assert.Equal(view.Points, Assert.Single(c.Items.OfType<VectorLine>()).Points);
            Assert.Single(c.Items.OfType<VectorText>());
        }
    }

    [Fact]
    public void Two_sheet_drawing_drops_frames_of_both_sheets_and_keeps_views_outside_sheets()
    {
        // КОМПАС кладёт листы слева направо вплотную, низом на y = 0: A3 + A4 → габарит 630×297
        var pages = SheetFrame.Row([(420, 297, 55), (210, 297, 15)]);
        Assert.Equal(new RectMm(420, 0, 630, 297), pages[1].Sheet);
        var frame = SheetFrame.ForPages(pages)!;
        Assert.True(frame.FitsIn(new RectMm(0, 0, 630, 297)));
        Assert.True(frame.FitsIn(new RectMm(0, 0, 630, 723)));                  // виды над листами — габарит больше
        Assert.False(frame.FitsIn(new RectMm(0, 0, 420, 297)));
        Assert.Equal(new RectMm(440, 5, 625, 20), pages[1].Stamp);

        var view1 = new VectorLine([50, 100, 200, 100], 0.6, 0);
        var view2 = new VectorLine([470, 100, 600, 150], 0.6, 0);
        var above = new VectorLine([50, 400, 380, 400], 0.6, 0);                  // вид над листом — чертёж
        var cross = new VectorLine([100, 250, 100, 450], 0.6, 0);                 // линия вида через верх рамки
        var v = new SheetVector(new RectMm(0, 0, 630, 460), 0.5,
            [.. Decor(pages[0]), .. Decor(pages[1]), view1, view2, above, cross, Text("A", 200, 420)]);
        var c = v.WithoutFrame(frame);
        var lines = c.Items.OfType<VectorLine>().ToList();
        Assert.Contains(lines, l => l.Points.SequenceEqual(view1.Points));
        Assert.Contains(lines, l => l.Points.SequenceEqual(view2.Points));
        Assert.Contains(lines, l => l.Points.SequenceEqual(above.Points));
        Assert.Equal(2, lines.Count(l => l.Points[0] == 100));                   // разрезана рамкой: внутри и над листом
        Assert.Equal(["A"], c.Items.OfType<VectorText>().Select(t => t.Text));
        Assert.False(frame.IsDecor(200, 420));
        Assert.True(frame.IsDecor(500, 10) && frame.IsDecor(425, 100) && frame.IsDecor(630, 100));
    }

    [Fact]
    public void Roughness_sign_near_corner_is_kept_in_column_26_area_when_protected()
    {
        var frame = SheetFrame.ForSheet(new RectMm(0, 0, 420, 594), 420, 594)!;    // A2 вертикальный, графа 26 справа вверху
        var sign = new RectMm(395, 570, 414, 588);
        frame.Keep.Add(sign);
        var v = new SheetVector(frame.Sheet, 0.5, [Text("√", 405, 580), Text("26", 408, 540)]);
        var c = v.WithoutFrame(frame);
        Assert.Equal(["√"], c.Items.OfType<VectorText>().Select(t => t.Text));
    }

    [Fact]
    public void Frames_are_found_in_vector_when_kompas_did_not_name_sheets()
    {
        var a3 = SheetPage.Create(new RectMm(0, 0, 420, 297));
        var a4 = SheetPage.Create(new RectMm(420, 0, 630, 297), 15);
        var view = new VectorLine([60, 120, 300, 120, 300, 200, 60, 200, 60, 120], 0.6, 0);   // толстый контур вида — не рамка
        var v = new SheetVector(new RectMm(0, 0, 630, 297), 0.5, [.. Decor(a3), .. Decor(a4), view]);
        var f = SheetFrameDetector.Detect(v)!;
        Assert.Equal(2, f.Pages.Count);
        Assert.Equal(a3.Sheet, f.Pages[0].Sheet);
        Assert.Equal(55, f.Pages[0].StampHeightMm, 1);
        Assert.Equal(a4.Sheet, f.Pages[1].Sheet);
        Assert.Equal(15, f.Pages[1].StampHeightMm, 1);

        var a2v = SheetPage.Create(new RectMm(0, 0, 420, 594));
        var one = SheetFrameDetector.Detect(new SheetVector(new RectMm(0, 0, 420, 723), 0.5, [.. Decor(a2v)]))!;
        Assert.Equal(a2v.Sheet, Assert.Single(one.Pages).Sheet);
        Assert.Equal(Graph26Place.TopRight, one.Graph26);
        Assert.Null(SheetFrameDetector.Detect(new SheetVector(new RectMm(0, 0, 400, 300), 0.5, [view])));
    }

    [Fact]
    public void Old_frame_json_reads_as_one_sheet_with_column_26_top_left_and_pages_round_trip()
    {
        var old = JsonSerializer.Deserialize<SheetFrame>(
            "{\"sheet\":{\"x1\":0,\"y1\":0,\"x2\":420,\"y2\":594},\"stampHeightMm\":55,\"keep\":[]}", ZitFile.JsonOptions)!;
        Assert.Equal(Graph26Place.TopLeft, old.Graph26);
        Assert.Single(old.Pages);

        var frame = SheetFrame.ForPages(SheetFrame.Row([(297, 420, 55), (210, 297, 15)]))!;
        var back = JsonSerializer.Deserialize<SheetFrame>(JsonSerializer.Serialize(frame, ZitFile.JsonOptions), ZitFile.JsonOptions)!;
        Assert.Equal(frame.Pages.Select(p => (p.Sheet, p.StampHeightMm, p.Graph26)), back.Pages.Select(p => (p.Sheet, p.StampHeightMm, p.Graph26)));

        var src = JsonSerializer.Deserialize<SketchDrawingSource>("{\"cdwPath\":\"a.cdw\",\"noFrame\":true}", ZitFile.JsonOptions)!;
        Assert.True(src.IsOutdated);                                             // снят прежней версией — переснять
        src.Version = SketchDrawingSource.CurrentVersion;
        Assert.False(src.IsOutdated);
        Assert.False(new SketchDrawingSource { NoFrame = false }.IsOutdated);
    }

    [Fact]
    public void Kompas_special_symbols_in_chamfer_dimension_are_expanded_also_in_old_files()
    {
        Assert.Equal("2×45°", KompasSymbols.Expand("2@4~45@1~"));
        Assert.Equal("@9~", KompasSymbols.Expand("@9~"));
        var d = new DrawingDimension(1, 1, DrawingDimensionKind.Linear, 0, 2, "2", "", null, null, "", "@4~45°", "", null);
        var obj = LinkedDimensionFactory.Create(d, "a.cdw", null, DateTime.UtcNow)!;
        Assert.Equal("2×45°", DimensionSync.Display(obj));
        var old = JsonSerializer.Deserialize<DimensionObj>("{\"nominal\":2,\"after\":\"@4~45°\"}", ZitFile.JsonOptions)!;
        Assert.Equal("×45°", old.After);
    }
}
