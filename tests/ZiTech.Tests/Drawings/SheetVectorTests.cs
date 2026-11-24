using System.Text;
using System.Text.Json;
using ZiTech.Core.Drawings;
using ZiTech.Core.Editing;
using ZiTech.Core.Model;
using ZiTech.Storage;

namespace ZiTech.Tests.Drawings;

/// <summary>
/// Векторный снимок листа: разбор EMF КОМПАС. Фикстуры <c>tests/fixtures/kompas/shaft-dims.emf</c> (1200 dpi) и
/// <c>shaft-dims.source.json</c> сняты с <c>shaft-dims.cdw</c> на живом КОМПАС v23 один раз.
/// </summary>
public sealed class SheetVectorTests
{
    internal static string Fixture(string name)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "ZiTech.sln"))) dir = dir.Parent;
        return Path.Combine(dir!.FullName, "tests", "fixtures", "kompas", name);
    }

    private static SketchDrawingSource Source() =>
        JsonSerializer.Deserialize<SketchDrawingSource>(File.ReadAllText(Fixture("shaft-dims.source.json")), ZitFile.JsonOptions)!;

    internal static SheetVector Shaft(out SketchDrawingSource source)
    {
        source = Source();
        return EmfSheetReader.Read(File.ReadAllBytes(Fixture("shaft-dims.emf")), source.DocumentGabarit, source.VectorDpi);
    }

    private static bool Inside(RectMm r, double x, double y, double pad) =>
        x >= Math.Min(r.X1, r.X2) - pad && x <= Math.Max(r.X1, r.X2) + pad
        && y >= Math.Min(r.Y1, r.Y2) - pad && y <= Math.Max(r.Y1, r.Y2) + pad;

    [Fact]
    public void Fixture_gives_lines_with_their_own_widths_fills_and_texts()
    {
        var v = Shaft(out var source);
        Assert.Equal(1200, source.VectorDpi);
        Assert.Equal(new RectMm(0, 0, 420, 297), v.Gabarit);
        Assert.Equal(new RectMm(-0.5, -0.5, 420.5, 297.5), v.Extent);

        var lines = v.Items.OfType<VectorLine>().ToList();
        var fills = v.Items.OfType<VectorFill>().ToList();
        var texts = v.Items.OfType<VectorText>().ToList();
        Assert.True(lines.Count > 150, $"линий {lines.Count}");
        Assert.True(fills.Count > 50, $"заливок {fills.Count}");
        Assert.Equal(305, texts.Count);                                // 318 знаков в файле, 13 из них — пробелы

        // Перья КОМПАС на этом чертеже: основная ≈0,59 мм и тонкая ≈0,19 мм (размерные, выносные, осевые, контур стрелок)
        var widths = lines.Select(l => Math.Round(l.WidthMm, 2)).Distinct().Order().ToList();
        Assert.Equal([0.19, 0.59], widths);
        // …и на экране у каждой своя толщина в пикселях, от масштаба не зависящая
        Assert.Equal(2, SheetVector.ScreenWidth(0.59));
        Assert.Equal(1, SheetVector.ScreenWidth(0.19));
        Assert.Equal(1, SheetVector.ScreenWidth(0.02));
        Assert.Equal(3, SheetVector.ScreenWidth(0.9));

        // Цвета — как на экране КОМПАС: основная синяя, осевая оранжевая
        Assert.Contains(lines, l => l.Rgb == 0x33ACCA && Math.Round(l.WidthMm, 2) == 0.59);
        Assert.Contains(lines, l => l.Rgb == 0xFF8000);
        Assert.Contains(fills, f => f.Rgb == 0xFFFFFF && f.Rects.Length == 4);       // подложка под надписью
        Assert.Contains(fills, f => f.Rgb == 0 && f.Rects.Length > 4);               // стрелка

        Assert.Contains(texts, t => t.Font.Face == "GOST type A" && t.Font.Italic && t.Baseline);
        Assert.Contains(texts, t => t.Font.Face == "Symbol type A" && t.Text == "\uF0C7");   // знак Ø
        Assert.Contains(texts, t => t.Font.EscapementDeg == 90);                       // надпись вдоль рамки
        Assert.Contains(texts, t => Math.Abs(t.M12 + 1) < 1e-6 && Math.Abs(t.M21 - 1) < 1e-6);   // размер на вертикальной линии
    }

    [Fact]
    public void Coordinates_are_sheet_millimetres_frame_and_contour_are_where_the_drawing_has_them()
    {
        var v = Shaft(out _);
        var lines = v.Items.OfType<VectorLine>().ToList();
        // Внешний контур листа A3: 0…420 × 0…297
        var xs = lines.SelectMany(l => l.Points.Where((_, i) => i % 2 == 0)).ToList();
        var ys = lines.SelectMany(l => l.Points.Where((_, i) => i % 2 == 1)).ToList();
        Assert.Equal(0, xs.Min(), 1);
        Assert.Equal(420, xs.Max(), 1);
        Assert.Equal(0, ys.Min(), 1);
        Assert.Equal(297, ys.Max(), 1);
        // Рамка чертежа: 20 мм слева, по 5 мм с остальных сторон (ГОСТ 2.301)
        Assert.Contains(lines, l => IsSegment(l, 20, 5, 20, 292));
        Assert.Contains(lines, l => IsSegment(l, 20, 292, 415, 292));
        // Основная линия контура вала — горизонталь y = 205,05 от 100 до 137
        Assert.Contains(lines, l => Math.Round(l.WidthMm, 2) == 0.59 && IsSegment(l, 99.97, 205.06, 137.05, 205.06, 0.1));

        static bool IsSegment(VectorLine l, double x1, double y1, double x2, double y2, double eps = 0.05)
        {
            var p = l.Points;
            for (var i = 0; i + 3 < p.Length; i += 2)
            {
                bool A(double x, double y, int at) => Math.Abs(p[at] - x) <= eps && Math.Abs(p[at + 1] - y) <= eps;
                if ((A(x1, y1, i) && A(x2, y2, i + 2)) || (A(x2, y2, i) && A(x1, y1, i + 2))) return true;
            }
            return false;
        }
    }

    [Fact]
    public void Dimension_rects_land_on_their_texts()
    {
        var v = Shaft(out var source);
        var texts = v.Items.OfType<VectorText>().ToList();
        Assert.Equal(18, source.Dimensions.Count);
        foreach (var d in source.Dimensions)
        {
            var detail = source.Find(d.Id)!;
            // Точки привязки знаков надписи лежат в её габарите (запас 1,5 мм: привязка знака — левый край базовой линии)
            var inside = texts.Where(t => Inside(d.Rect, t.X, t.Y, 1.5)).ToList();
            Assert.NotEmpty(inside);
            // …и это знаки именно этого размера: цифры номинала в надписи есть
            var shown = string.Concat(inside.Select(t => t.Text));
            Assert.All(detail.NominalText.Where(char.IsDigit), c => Assert.Contains(c, shown));
        }
    }

    [Fact]
    public void Vector_coordinates_agree_with_sheet_pixel_map()
    {
        // Та же карта «лист → пиксель», что у PNG: точка снимка в мм → пиксель 1200 dpi → обратно тем же SheetPixelMap.
        var v = Shaft(out var source);
        var k = source.VectorDpi / 25.4;
        var margin = EmfSheetReader.MarginPx(source.VectorDpi);
        Assert.Equal(24, margin);
        int w = (int)Math.Ceiling(420 * k) + 2 * (int)margin, h = (int)Math.Ceiling(297 * k) + 2 * (int)margin;
        var map = new SheetPixelMap(source.DocumentGabarit, source.VectorDpi, w, h);
        foreach (var t in v.Items.OfType<VectorText>().Take(40))
        {
            var px = margin + (t.X - 0) * k;                 // формула разбора EMF
            var py = margin + (297 - t.Y) * k;
            var (mx, my) = map.ToMm(px, py);
            Assert.InRange(Math.Abs(t.X - mx), 0, 0.02);     // расхождение — доли пикселя 1200 dpi (центрирование PNG)
            Assert.InRange(Math.Abs(t.Y - my), 0, 0.02);
        }
    }

    // ── Свой EMF: заголовок, перо, отрезки, заливка, шрифт, знак ──

    private sealed class Emf
    {
        private readonly MemoryStream _ms = new();
        private readonly BinaryWriter _w;
        public Emf()
        {
            _w = new BinaryWriter(_ms, Encoding.Unicode);
            var header = new byte[80];
            BitConverter.GetBytes(0x464D4520u).CopyTo(header, 32);      // « EMF» по смещению 40 от начала записи
            Rec(1, header);
        }

        public Emf Rec(uint type, params byte[][] parts)
        {
            var len = 8 + parts.Sum(p => p.Length);
            var pad = (4 - len % 4) % 4;
            _w.Write(type);
            _w.Write((uint)(len + pad));
            foreach (var p in parts) _w.Write(p);
            _w.Write(new byte[pad]);
            return this;
        }

        public static byte[] I(params int[] v) => v.SelectMany(BitConverter.GetBytes).ToArray();
        public static byte[] F(params float[] v) => v.SelectMany(BitConverter.GetBytes).ToArray();
        public static byte[] S(params short[] v) => v.SelectMany(BitConverter.GetBytes).ToArray();

        public Emf Pen(int handle, int width, int colorRef) => Rec(38, I(handle, 0, width, 0, colorRef));
        public Emf Select(int handle) => Rec(37, I(handle));
        public Emf Move(int x, int y) => Rec(27, I(x, y));
        public Emf Line(int x, int y) => Rec(54, I(x, y));
        public byte[] End() { Rec(14, I(0, 0, 20)); return _ms.ToArray(); }
    }

    [Fact]
    public void Pens_lines_fills_and_text_of_a_hand_made_emf_come_out_in_sheet_millimetres()
    {
        // 254 dpi → 10 px на мм, поле 5 px; габарит со сдвигом: X от −30, Y от 10 до 110
        var gabarit = new RectMm(-30, 10, 170, 110);
        var font = new byte[92];
        Emf.I(-35, 20, 900).CopyTo(font, 0);                         // кегль 3,5 мм, ширина 2 мм, строка повёрнута на 90°
        Emf.I(700).CopyTo(font, 16);
        font[20] = 1;                                                // курсив
        Encoding.Unicode.GetBytes("GOST type A").CopyTo(font, 28);
        var text = Encoding.Unicode.GetBytes("Ø");
        var emf = new Emf()
            .Rec(22, Emf.I(24))                                      // базовая линия
            .Pen(1, 6, 0x00CAAC33).Select(1)
            .Move(5, 5).Line(1005, 5).Line(1005, 1005)               // одна ломаная из двух отрезков
            .Pen(2, 2, 0x000080FF).Select(2)
            .Move(305, 505).Line(405, 505)
            .Rec(87, Emf.I(0, 0, 0, 0, 3), Emf.S(5, 5, 105, 5, 105, 105))             // POLYLINE16
            .Rec(39, Emf.I(3, 0, 0x00FFFFFF, 0))
            .Rec(71, Emf.I(0, 0, 0, 0, 48, 3), Emf.I(32, 1, 1, 16, 0, 0, 0, 0), Emf.I(105, 205, 205, 255))   // FILLRGN
            .Rec(82, Emf.I(4), font).Select(4)
            .Rec(24, Emf.I(0x000000FF))
            .Rec(35, Emf.F(0, -1, 1, 0, 405, 605))                   // SETWORLDTRANSFORM: поворот, начало в (405; 605)
            .Rec(36, Emf.F(1, 0, 0, 1, 10, 0), Emf.I(2))             // сдвиг знака вдоль строки: слева умножить
            .Rec(84, Emf.I(0, 0, 0, 0, 2), Emf.F(0, 0), Emf.I(0, 0, 1, 76, 0, 0, 0, 0, 0, 0), text)
            .Rec(36, Emf.F(1, 0, 0, 1, 0, 0), Emf.I(1))
            .End();
        Assert.True(EmfSheetReader.IsEmf(emf));

        var v = EmfSheetReader.Read(emf, gabarit, 254);
        Assert.Equal(5, EmfSheetReader.MarginPx(254));
        var items = v.Items;
        Assert.Equal(5, items.Count);

        var thick = Assert.IsType<VectorLine>(items[0]);
        Assert.Equal([-30, 110, 70, 110, 70, 10], thick.Points.Select(p => Math.Round(p, 9)));
        Assert.Equal(0.6, thick.WidthMm, 9);
        Assert.Equal(0x33ACCA, thick.Rgb);

        var thin = Assert.IsType<VectorLine>(items[1]);
        Assert.Equal([0, 60, 10, 60], thin.Points.Select(p => Math.Round(p, 9)));
        Assert.Equal((0.2, 0xFF8000), (Math.Round(thin.WidthMm, 9), thin.Rgb));

        var poly = Assert.IsType<VectorLine>(items[2]);
        Assert.Equal([-30, 110, -20, 110, -20, 100], poly.Points.Select(p => Math.Round(p, 9)));
        Assert.Equal(0.2, poly.WidthMm, 9);                           // перо то же, что выбрано

        var fill = Assert.IsType<VectorFill>(items[3]);
        Assert.Equal([-20, 90, -10, 85], fill.Rects.Select(p => Math.Round(p, 9)));
        Assert.Equal(0xFFFFFF, fill.Rgb);

        var t = Assert.IsType<VectorText>(items[4]);
        Assert.Equal("Ø", t.Text);
        // начало строки (405; 605) px и сдвиг знака на 10 вдоль повёрнутой строки (вверх по экрану): (405; 595) px
        Assert.Equal((10.0, 51.0), (Math.Round(t.X, 9), Math.Round(t.Y, 9)));
        Assert.Equal((0.0, -1.0, 1.0, 0.0), (t.M11, t.M12, t.M21, t.M22));
        Assert.Equal(new VectorFont("GOST type A", -3.5, 2, true, 700, 90), t.Font);
        Assert.True(t.Baseline);
        Assert.Equal(0xFF0000, t.Rgb);
    }

    [Fact]
    public void Garbage_and_truncated_files_are_rejected_with_a_clear_error()
    {
        var gabarit = new RectMm(0, 0, 420, 297);
        Assert.False(EmfSheetReader.IsEmf([1, 2, 3]));
        Assert.Throws<InvalidDataException>(() => EmfSheetReader.Read(Encoding.ASCII.GetBytes("PK\u0003\u0004 не EMF, а zip-архив с таким расширением ........................................................"), gabarit, 1200));
        var emf = File.ReadAllBytes(Fixture("shaft-dims.emf"));
        Assert.Throws<InvalidDataException>(() => EmfSheetReader.Read(emf[..(emf.Length / 2 + 3)], gabarit, 1200));
        Assert.Throws<ArgumentOutOfRangeException>(() => EmfSheetReader.Read(emf, gabarit, 0));
    }

    // ── Источник эскиза: размеры сохраняются, старые файлы читаются ──

    [Fact]
    public void Source_keeps_dimensions_themselves_and_survives_zit_round_trip()
    {
        var read = new DateTime(2026, 11, 16, 12, 0, 0, DateTimeKind.Utc);
        var dims = new List<DrawingDimension>
        {
            new(8589934629, 2, DrawingDimensionKind.Linear, 1, 30, "30", "k6", 0.015, 0.002, "", "", "L:1;2", new RectMm(10, 40, 20, 45)),
            new(7, 1, DrawingDimensionKind.Angular, 0, 45, "45°", "", null, null, "2×", "", "A:1", null),
        };
        var source = SketchDrawingSource.From(new DrawingSnapshot(@"C:\d\shaft.cdw", new RectMm(0, 0, 420, 297), dims, read), 200);
        source.VectorDpi = 1200;
        Assert.Equal(2, source.Details!.Count);                        // все размеры, и без габарита надписи
        Assert.Single(source.Dimensions);
        Assert.Equal(dims[0], source.Find(8589934629));
        Assert.Null(source.Find(99));

        var p = TechProcess.CreateNew();
        p.Children.Add(new Operation { Name = "Токарная", Sketches = { new Sketch { Title = "Эскиз 1", FileName = "sketches/a.png", VectorFileName = "sketches/a.emf", Source = source } } });
        using var ms = new MemoryStream();
        var assets = new ZitAssets();
        assets.Set("sketches/a.png", [1]);
        assets.Set("sketches/a.emf", [2, 3]);
        ZitFile.Write(ms, p, assets);
        var path = Path.Combine(Path.GetTempPath(), $"zitech-vector-{Guid.NewGuid():N}.zit");
        try
        {
            File.WriteAllBytes(path, ms.ToArray());
            var back = ZitFile.Load(path, out var backAssets);
            var sketch = back.Operations().Single().Sketches.Single();
            Assert.Equal("sketches/a.emf", sketch.VectorFileName);
            Assert.Equal([2, 3], backAssets.Get(sketch.VectorFileName));
            var s = sketch.Source!;
            Assert.Equal((1200.0, read), (s.VectorDpi, s.ReadAtUtc));
            Assert.Equal(dims, s.Details);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Old_sketch_json_without_new_fields_still_reads()
    {
        // Так эскиз писала версия до снимка размеров и вектора
        const string json = """
            { "id": "0b0e6f4e-55a5-4c0c-8a43-0e6b2a1c1d11", "title": "Эскиз 1", "fileName": "sketches/a.png",
              "source": { "cdwPath": "C:\\d\\shaft.cdw", "dpi": 200,
                          "documentGabarit": { "x1": 0, "y1": 0, "x2": 420, "y2": 297 },
                          "dimensions": [ { "id": 5, "rect": { "x1": 10, "y1": 40, "x2": 20, "y2": 45 } } ] } }
            """;
        var sketch = JsonSerializer.Deserialize<Sketch>(json, ZitFile.JsonOptions)!;
        Assert.Equal("", sketch.VectorFileName);
        var s = sketch.Source!;
        Assert.Null(s.Details);
        Assert.Null(s.ReadAtUtc);
        Assert.Equal(0, s.VectorDpi);
        Assert.Null(s.Find(5));
        Assert.Equal(5, Assert.Single(s.Dimensions).Id);
    }

    // ── Команды эскизов: векторный снимок едет вместе с картинкой ──

    private sealed class Store : ISketchStorage
    {
        public Dictionary<string, byte[]> Items { get; } = [];
        public void Put(string fileName, byte[] data) => Items[fileName] = data;
        public void Remove(string fileName) => Items.Remove(fileName);
        public byte[]? TryGet(string fileName) => Items.GetValueOrDefault(fileName);
    }

    [Fact]
    public void Sketch_commands_add_replace_and_remove_vector_with_the_picture()
    {
        var p = TechProcess.CreateNew();
        var op = new Operation { Name = "Токарная" };
        p.Children.Add(op);
        var store = new Store();
        byte[] png = [1], emf = [2], png2 = [3], emf2 = [4], edited = [5];

        var add = SketchOps.Add(op.Id, png, "png", store, vector: emf);
        var sketch = add.Sketch;
        add.Do(p);
        Assert.EndsWith(".emf", sketch.VectorFileName);
        Assert.Equal(Path.ChangeExtension(sketch.FileName, "emf"), sketch.VectorFileName);
        Assert.Same(emf, store.Items[sketch.VectorFileName]);
        var vectorName = sketch.VectorFileName;

        // Пересъёмка листа: новая картинка и новый снимок под теми же именами
        var resnap = SketchOps.ReplaceData(sketch, png2, store, emf2);
        resnap.Do(p);
        Assert.Same(emf2, store.Items[vectorName]);
        resnap.Undo(p);
        Assert.Same(emf, store.Items[vectorName]);
        Assert.Same(png, store.Items[sketch.FileName]);

        // Правка картинки во внешней программе: снимок листа ей уже не соответствует — убирается; отмена возвращает
        var edit = SketchOps.ReplaceData(sketch, edited, store);
        edit.Do(p);
        Assert.Equal("", sketch.VectorFileName);
        Assert.False(store.Items.ContainsKey(vectorName));
        edit.Undo(p);
        Assert.Equal(vectorName, sketch.VectorFileName);
        Assert.Same(emf, store.Items[vectorName]);
        edit.Do(p);
        // …а пересъёмка эскиза без снимка заводит его заново
        var again = SketchOps.ReplaceData(sketch, png2, store, emf2);
        again.Do(p);
        Assert.Equal(vectorName, sketch.VectorFileName);
        again.Undo(p);
        Assert.Equal("", sketch.VectorFileName);
        Assert.False(store.Items.ContainsKey(vectorName));
        edit.Undo(p);

        var remove = SketchOps.Remove(op.Id, sketch, store);
        remove.Do(p);
        Assert.Empty(store.Items);
        remove.Undo(p);
        Assert.Same(emf, store.Items[vectorName]);
        add.Undo(p);
        Assert.Empty(store.Items);
        Assert.Empty(op.Sketches);
    }
}

/// <summary>Масштаб и сдвиг показа листа: экран ↔ содержимое.</summary>
public sealed class SheetViewportTests
{
    private static SheetViewport View(double cw = 421, double ch = 298, double vw = 800, double vh = 600)
    {
        var v = new SheetViewport();
        v.SetContent(cw, ch);
        v.SetView(vw, vh);
        return v;
    }

    [Fact]
    public void Fit_shows_whole_sheet_centred()
    {
        var v = View();
        Assert.True(v.IsFit);
        Assert.Equal(800 / 421.0, v.Scale, 9);                         // упёрлись в ширину
        Assert.Equal((0.0, (600 - 298 * v.Scale) / 2), (Math.Round(v.OffsetX, 9), v.OffsetY));
        var (x, y) = v.ToScreen(421, 298);
        Assert.Equal((800.0, 600 - v.OffsetY), (Math.Round(x, 9), y));

        var tall = View(100, 400);                                     // высокий лист упирается в высоту
        Assert.Equal(1.5, tall.Scale, 9);
        Assert.Equal(325, tall.OffsetX, 9);
    }

    [Fact]
    public void Screen_and_content_round_trip_at_any_zoom()
    {
        var v = View();
        v.ZoomAt(123, 456, 7.3);
        v.Pan(-40, 12.5);
        foreach (var (cx, cy) in new[] { (0.0, 0.0), (210.5, 149.0), (421.0, 298.0), (17.25, 280.75) })
        {
            var (sx, sy) = v.ToScreen(cx, cy);
            var (bx, by) = v.ToContent(sx, sy);
            Assert.Equal(cx, bx, 9);
            Assert.Equal(cy, by, 9);
        }
    }

    [Fact]
    public void Zoom_keeps_the_point_under_the_cursor()
    {
        var v = View();
        var fit = v.Scale;
        var (cx, cy) = v.ToContent(600, 200);
        v.ZoomAt(600, 200, 1.2);
        v.ZoomAt(600, 200, 1.2);
        v.ZoomAt(600, 200, 5);
        Assert.False(v.IsFit);
        Assert.Equal(fit * 1.2 * 1.2 * 5, v.Scale, 9);
        var (sx, sy) = v.ToScreen(cx, cy);
        Assert.Equal((600.0, 200.0), (Math.Round(sx, 9), Math.Round(sy, 9)));

        v.ZoomAt(600, 200, 1 / 1.2);                                   // и обратно — тоже вокруг курсора
        (sx, sy) = v.ToScreen(cx, cy);
        Assert.Equal((600.0, 200.0), (Math.Round(sx, 9), Math.Round(sy, 9)));
    }

    [Fact]
    public void Zoom_is_limited_and_pan_never_loses_the_sheet()
    {
        var v = View();
        var fit = v.FitScale;
        v.ZoomAt(400, 300, 1e6);
        Assert.Equal(fit * SheetViewport.MaxOverFit, v.Scale, 9);
        v.ZoomAt(400, 300, 1e-9);
        Assert.Equal(fit * SheetViewport.MinOverFit, v.Scale, 9);
        v.ZoomAt(400, 300, 0);                                          // бессмыслица игнорируется
        v.ZoomAt(400, 300, double.NaN);
        Assert.Equal(fit * SheetViewport.MinOverFit, v.Scale, 9);

        v.Fit();
        v.ZoomAt(400, 300, 4);
        v.Pan(1e6, 1e6);                                                // лист уехал вправо-вниз — край остаётся в окне
        Assert.Equal((800 - SheetViewport.KeepVisible, 600 - SheetViewport.KeepVisible), (v.OffsetX, v.OffsetY));
        v.Pan(-1e7, -1e7);
        Assert.Equal(SheetViewport.KeepVisible, v.OffsetX + 421 * v.Scale, 6);
        Assert.Equal(SheetViewport.KeepVisible, v.OffsetY + 298 * v.Scale, 6);
    }

    [Fact]
    public void Resize_refits_in_fit_mode_and_keeps_centre_otherwise()
    {
        var v = View();
        v.SetView(400, 600);
        Assert.True(v.IsFit);
        Assert.Equal(400 / 421.0, v.Scale, 9);

        v.ZoomAt(200, 300, 6);
        v.Pan(30, -20);
        var scale = v.Scale;
        var centre = v.ToContent(200, 300);
        v.SetView(1000, 700);
        Assert.False(v.IsFit);
        Assert.Equal(scale, v.Scale, 9);                                // масштаб не трогаем
        var now = v.ToContent(500, 350);
        Assert.Equal(centre.X, now.X, 9);
        Assert.Equal(centre.Y, now.Y, 9);

        v.Fit();
        Assert.True(v.IsFit);
        Assert.Equal(v.FitScale, v.Scale, 9);
    }

    [Fact]
    public void Set_scale_and_centre_on_work_about_the_window_centre_and_empty_view_is_harmless()
    {
        var v = View();
        v.SetScale(10);
        Assert.Equal(10, v.Scale, 9);
        var c = v.ToContent(400, 300);
        Assert.Equal((210.5, 149.0), (Math.Round(c.X, 9), Math.Round(c.Y, 9)));     // центр листа остался в центре окна
        v.CenterOn(100, 50);
        c = v.ToContent(400, 300);
        Assert.Equal((100.0, 50.0), (Math.Round(c.X, 9), Math.Round(c.Y, 9)));

        var empty = new SheetViewport();
        Assert.True(empty.IsEmpty);
        empty.ZoomAt(1, 1, 2);
        empty.Pan(5, 5);
        empty.CenterOn(1, 1);
        Assert.True(empty.IsFit);
        Assert.Equal((1.0, 0.0, 0.0), (empty.Scale, empty.OffsetX, empty.OffsetY));
        empty.SetContent(100, 50);
        empty.SetView(200, 200);
        Assert.Equal(2, empty.Scale, 9);                                // появились размеры — лист вписан
    }

    private static IEnumerable<(double X, double Y)> Points(VectorItem i) => i switch
    {
        VectorLine l => Enumerable.Range(0, l.Points.Length / 2).Select(j => (l.Points[2 * j], l.Points[2 * j + 1])),
        VectorText t => [(t.X, t.Y)],
        _ => [],
    };

    [Fact]
    public void No_frame_crop_keeps_drawing_drops_frame_and_title_block_and_hit_test_stays()
    {
        var full = SheetVectorTests.Shaft(out var source);
        var content = new RectMm(
            source.Dimensions.Min(d => Math.Min(d.Rect.X1, d.Rect.X2)), source.Dimensions.Min(d => Math.Min(d.Rect.Y1, d.Rect.Y2)),
            source.Dimensions.Max(d => Math.Max(d.Rect.X1, d.Rect.X2)), source.Dimensions.Max(d => Math.Max(d.Rect.Y1, d.Rect.Y2)));
        var crop = SheetCrop.Around(content, source.DocumentGabarit)!.Value;
        Assert.Equal(content.X1 - SheetCrop.MarginMm, crop.X1, 6);

        // Привязка к пикселям картинки листа 200 dpi: карта вырезки совпадает с картой листа, хит-тест — на тех же надписях
        var k = source.Dpi / 25.4;
        int w = (int)Math.Round((source.DocumentGabarit.Width + 1) * k), h = (int)Math.Round((source.DocumentGabarit.Height + 1) * k);
        var sheet = new SheetPixelMap(source.DocumentGabarit, source.Dpi, w, h);
        var (x0, y0, cw, ch, exact) = SheetCrop.Snap(sheet, crop, w, h);
        Assert.InRange(exact.Width - crop.Width, 0, 2 / k);
        var cut = new SheetPixelMap(exact, source.Dpi, cw, ch);
        foreach (var (id, r) in source.Dimensions)
        {
            var (sx, sy) = sheet.ToPixel((r.X1 + r.X2) / 2, (r.Y1 + r.Y2) / 2);
            var (cx, cy) = cut.ToPixel((r.X1 + r.X2) / 2, (r.Y1 + r.Y2) / 2);
            Assert.Equal(sx - x0, cx, 6);
            Assert.Equal(sy - y0, cy, 6);
            Assert.Equal(id, cut.HitTest(cx, cy, source.Dimensions));
        }

        source.Crop = exact;
        var v = source.ReadVector(File.ReadAllBytes(SheetVectorTests.Fixture("shaft-dims.emf")));
        Assert.Equal(exact, v.Extent);
        Assert.True(v.Items.Count < full.Items.Count);
        Assert.All(v.Items.SelectMany(Points), p => Assert.True(
            p.X >= exact.X1 - 1e-9 && p.X <= exact.X2 + 1e-9 && p.Y >= exact.Y1 - 1e-9 && p.Y <= exact.Y2 + 1e-9, $"{p}"));
        // Основная надпись (справа внизу) и рамка (отрезки почти во всю высоту листа) — снаружи
        Assert.Contains(full.Items.OfType<VectorText>(), t => t.X > 230 && t.Y < 60);
        Assert.DoesNotContain(v.Items.OfType<VectorText>(), t => t.X > 230 && t.Y < 60);
        Assert.Contains(full.Items.OfType<VectorLine>(), l => Points(l).Max(p => p.Y) - Points(l).Min(p => p.Y) > 250);
        Assert.DoesNotContain(v.Items.OfType<VectorLine>(), l => Points(l).Max(p => p.Y) - Points(l).Min(p => p.Y) > 250);
        var texts = v.Items.OfType<VectorText>().ToList();
        Assert.All(source.Dimensions, d => Assert.Contains(texts, t =>
            t.X >= Math.Min(d.Rect.X1, d.Rect.X2) - 1.5 && t.X <= Math.Max(d.Rect.X1, d.Rect.X2) + 1.5
            && t.Y >= Math.Min(d.Rect.Y1, d.Rect.Y2) - 1.5 && t.Y <= Math.Max(d.Rect.Y1, d.Rect.Y2) + 1.5));
    }

    [Fact]
    public void Crop_clips_lines_and_fills_crossing_the_edge()
    {
        var v = new SheetVector(new RectMm(0, 0, 100, 100), 0.5,
            [new VectorLine([-10, 50, 50, 50, 50, 150], 0.5, 0), new VectorLine([200, 200, 300, 300], 0.5, 0),
             new VectorFill([-5, -5, 10, 10], [], 0)]);
        var c = v.CropTo(new RectMm(0, 0, 60, 60));
        Assert.Equal(2, c.Items.Count);
        Assert.Equal([0, 50, 50, 50, 50, 60], Assert.IsType<VectorLine>(c.Items[0]).Points.Select(p => Math.Round(p, 9)));
        Assert.Equal([0, 0, 10, 10], Assert.IsType<VectorFill>(c.Items[1]).Rects);
        Assert.Equal(0, c.MarginMm);
    }
}
