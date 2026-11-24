using System.Diagnostics;
using System.IO;
using Xunit.Abstractions;
using ZiTech.Core.Drawings;
using ZiTech.Kompas;

namespace ZiTech.App.Tests.Kompas;

/// <summary>Тест на живом КОМПАС: пропускается, если КОМПАС-3D не установлен (нет COM-сервера) или нет тестового чертежа.</summary>
public sealed class KompasFactAttribute : FactAttribute
{
    public KompasFactAttribute()
    {
        if (Type.GetTypeFromProgID(KompasBridge.ProgId7) is null) Skip = "КОМПАС-3D не установлен";
        else if (!File.Exists(KompasFixture.ShaftPath)) Skip = "нет tests/fixtures/kompas/shaft-dims.cdw";
    }
}

/// <summary>Один мост на все тесты класса; запущенный им скрытый КОМПАС закрывается в конце.</summary>
public sealed class KompasFixture : IDisposable
{
    public static string ShaftPath { get; } = FindShaft();

    public KompasBridge Bridge { get; } = new();

    /// <summary>КОМПАС не запустился — живые проверки молча пропускаются (xUnit 2 не умеет пропуск изнутри теста).</summary>
    public bool Ready => _ready ??= Bridge.ConnectAsync(true).GetAwaiter().GetResult();
    private bool? _ready;

    private static string FindShaft()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "ZiTech.sln"))) dir = dir.Parent;
        return dir is null ? "" : Path.Combine(dir.FullName, "tests", "fixtures", "kompas", "shaft-dims.cdw");
    }

    public void Dispose() => Bridge.Dispose();
}

/// <summary>
/// Живые тесты КОМПАС — одной коллекцией с одним мостом: иначе классы идут параллельно, и мост одного закрывает
/// скрытый КОМПАС, к которому подключился другой.
/// </summary>
[CollectionDefinition(Name)]
public sealed class KompasCollection : ICollectionFixture<KompasFixture>
{
    public const string Name = "КОМПАС живой";
}

[Collection(KompasCollection.Name)]
public class KompasDrawingTests(KompasFixture kompas, ITestOutputHelper output)
{
    private KompasBridge Bridge => kompas.Bridge;

    private async Task<DrawingSnapshot> Read(bool rects)
    {
        var sw = Stopwatch.StartNew();
        var snap = await Bridge.ReadDrawingAsync(KompasFixture.ShaftPath, rects);
        output.WriteLine($"чтение ({(rects ? "с габаритами" : "без габаритов")}): {sw.ElapsedMilliseconds} мс");
        Assert.True(snap is not null, Bridge.LastError);
        return snap!;
    }

    private static DrawingDimension Find(DrawingSnapshot s, DrawingDimensionKind kind, int sign, double nominal, string tolerance = "") =>
        Assert.Single(s.Dimensions, d => d.Kind == kind && d.Sign == sign && Math.Abs(d.Nominal - nominal) < 1e-6 && d.Tolerance == tolerance);

    [KompasFact]
    public async Task Reads_all_dimensions_of_all_views_with_tolerances()
    {
        if (!kompas.Ready) return;
        var s = await Read(rects: false);

        Assert.Equal(18, s.Dimensions.Count);
        Assert.Equal([1, 2, 3], s.Dimensions.Select(d => d.ViewNumber).Distinct().Order());
        Assert.All(s.Dimensions, d => Assert.Null(d.TextRect));
        Assert.All(s.Dimensions, d => Assert.NotEmpty(d.Anchor));

        var k6 = Find(s, DrawingDimensionKind.Linear, 1, 30, "k6");          // Ø30k6: отклонения КОМПАС считает сам
        Assert.Equal((0.015, 0.002), (k6.Upper, k6.Lower));
        Assert.Equal("30", k6.NominalText);

        var h7 = Find(s, DrawingDimensionKind.Linear, 0, 40, "h7");
        Assert.Equal(1, h7.ViewNumber);

        var sym = Find(s, DrawingDimensionKind.Linear, 0, 50);                // 50±0,2
        Assert.Equal((0.2, -0.2), (sym.Upper, sym.Lower));

        var asym = Find(s, DrawingDimensionKind.Linear, 0, 30);               // 30 +0,1/−0,05
        Assert.Equal((0.1, -0.05), (asym.Upper, asym.Lower));

        var h6 = Find(s, DrawingDimensionKind.Linear, 1, 20, "h6");           // Ø20h6(−0,013)
        Assert.Equal((0.0, -0.013), (h6.Upper, h6.Lower));

        var plain = Find(s, DrawingDimensionKind.Linear, 0, 150);
        Assert.Null(plain.Upper);
        Assert.Null(plain.Lower);

        var r3 = Find(s, DrawingDimensionKind.Radial, 3, 3);
        Assert.StartsWith("R:", r3.Anchor);

        var angle = Find(s, DrawingDimensionKind.Angular, 0, 45);
        Assert.Equal("45°", angle.NominalText);

        var chamfer = Find(s, DrawingDimensionKind.Linear, 0, 2);             // 2×45°
        Assert.Equal("×45°", chamfer.Suffix);

        Assert.Equal(2, s.Dimensions.Count(d => d.Kind == DrawingDimensionKind.Diametral));
        Assert.Equal(new RectMm(0, 0, 420, 297), Round(s.DocumentGabarit));
    }

    [KompasFact]
    public async Task Id_and_anchor_are_stable_between_reads_and_text_rects_lie_on_the_sheet()
    {
        if (!kompas.Ready) return;
        var a = await Read(rects: true);
        var b = await Read(rects: true);

        Assert.Equal(a.Dimensions.Select(d => (d.Id, d.Anchor)), b.Dimensions.Select(d => (d.Id, d.Anchor)));
        Assert.Equal(18, a.Dimensions.Select(d => d.Id).Distinct().Count());
        foreach (var d in a.Dimensions)
            output.WriteLine($"{d.Id,12} в{d.ViewNumber} {d.Kind,-9} s{d.Sign} {d.Prefix}{d.NominalText}{d.Tolerance} {d.Upper}/{d.Lower} {d.Suffix} | {d.Anchor} | {d.TextRect}");
        var g = a.DocumentGabarit;
        Assert.All(a.Dimensions, d =>
        {
            Assert.True(d.TextRect is { } r && r.Width > 1 && r.Height > 1
                        && r.X1 >= g.X1 && r.X2 <= g.X2 && r.Y1 >= g.Y1 && r.Y2 <= g.Y2, $"{d.Id}: {d.TextRect}");
        });
        // Надпись 40h7 на главном виде — около (113…127, 156…163) мм листа (сверено с наложением на PNG)
        var h7 = Find(a, DrawingDimensionKind.Linear, 0, 40, "h7").TextRect!.Value;
        Assert.InRange((h7.X1 + h7.X2) / 2, 115, 125);
        Assert.InRange((h7.Y1 + h7.Y2) / 2, 157, 163);
    }

    [KompasFact]
    public async Task Export_returns_png_covering_document_gabarit()
    {
        if (!kompas.Ready) return;
        var r = await Bridge.ExportSheetAsync(KompasFixture.ShaftPath, 100);
        Assert.True(r is not null, Bridge.LastError);
        var (png, gab, dpi) = r!.Value;
        var (w, h) = PngSize(png);
        Assert.Equal(100, dpi);
        // PNG = габарит документа + поле ≈0,5 мм с каждой стороны
        Assert.InRange(w, gab.Width * dpi / 25.4, gab.Width * dpi / 25.4 + 10);
        Assert.InRange(h, gab.Height * dpi / 25.4, gab.Height * dpi / 25.4 + 10);

        var old = await Bridge.ExportSheetPngAsync(KompasFixture.ShaftPath, 100);
        Assert.Equal(PngSize(png), PngSize(old!));
    }

    [KompasFact]
    public async Task Missing_file_gives_russian_error_not_exception()
    {
        Assert.Null(await Bridge.ReadDrawingAsync(@"C:\нет\такого.cdw", false));
        Assert.Contains("Файл не найден", Bridge.LastError);
    }

    [KompasFact]
    public async Task Multi_sheet_drawing_exports_as_one_picture()
    {
        if (!kompas.Ready) return;
        var dir = Directory.CreateTempSubdirectory("zitech-kompas-").FullName;
        var copy = Path.Combine(dir, "two-sheets.cdw");
        File.Copy(KompasFixture.ShaftPath, copy);
        try
        {
            OnSta(app =>
            {
                var docs = ComLate.Get(app, "Documents")!;
                var doc = ComLate.Call(docs, "Open", copy, false, false)!;   // свой файл, скрыто, для записи
                try
                {
                    var sheets = ComLate.Get(doc, "LayoutSheets")!;
                    var sheet = ComLate.Call(sheets, "Add")!;
                    ComLate.Call(sheet, "Update");
                    ComLate.Call(doc, "Save");
                }
                finally { ComLate.Call(doc, "Close", 0); }
            });

            var r = await Bridge.ExportSheetAsync(copy, 50);
            Assert.True(r is not null, Bridge.LastError);
            var (png, gab, dpi) = r!.Value;
            var (w, h) = PngSize(png);
            output.WriteLine($"2 листа: габарит {gab}, PNG {w}×{h}");
            Assert.True(gab.Width > 420 || gab.Height > 297, $"второй лист не расширил габарит: {gab}");
            Assert.InRange(w, gab.Width * dpi / 25.4, gab.Width * dpi / 25.4 + 10);
            Assert.InRange(h, gab.Height * dpi / 25.4, gab.Height * dpi / 25.4 + 10);
        }
        finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
    }

    [KompasFact]
    public async Task Selected_dimension_is_read_like_the_whole_drawing()
    {
        if (!kompas.Ready) return;
        var all = await Read(rects: true);
        // Выделение — в своём скрытом документе: чужие окна КОМПАС не трогаем, поэтому проверяется ядро (Б) без ActiveDocument
        var picked = OnSta(app =>
        {
            var docs = ComLate.Get(app, "Documents")!;
            var doc = ComLate.Call(docs, "Open", KompasFixture.ShaftPath, false, true)!;
            try
            {
                var d2 = new Guid("096e62b3-7184-4998-9925-74bb710d8d8e");
                var views = ComLate.Get(ComLate.CallAs(doc, d2, "ViewsAndLayersManager", true)!, "Views")!;
                var view = ComLate.Get(views, "ViewByNumber", 1)!;
                var lines = ComLate.CallAs(view, new Guid("f46b0086-17f2-4489-a5a7-0aa677610afd"), "LineDimensions", true)!;
                var sm = ComLate.CallAs(doc, new Guid("fb57f1c4-44fe-4c73-9b15-87241e8735b5"), "SelectionManager", true)!;
                var sel = new Guid("e6df688c-5b23-436b-a027-a96bfd5484cc");
                Assert.Equal(true, ComLate.CallAs(sm, sel, "Select", false, ComLate.Get(lines, "LineDimension", 1)));
                return KompasDrawings.ReadSelected(doc, true);
            }
            finally { ComLate.Call(doc, "Close", 0); }
        });

        Assert.NotNull(picked);
        Assert.Equal(all.Dimensions.Single(d => d.Id == picked.Id), picked);
    }

    [KompasFact]
    public async Task Selected_dimension_of_user_document_is_found_or_reason_is_given()
    {
        if (!kompas.Ready) return;
        // Только читает активный документ пользователя — что в нём выделено, тест не знает
        var r = await Bridge.ReadSelectedDimensionAsync();
        output.WriteLine(r is { } x ? $"{x.Path}: {x.Dimension}" : Bridge.LastError);
        Assert.True(r is not null ? r.Value.Path.Length > 0 : !string.IsNullOrEmpty(Bridge.LastError));
    }

    /// <summary>Работа с КОМПАС в своём STA-потоке (не в потоке моста).</summary>
    private static T OnSta<T>(Func<object, T> work)
    {
        T result = default!;
        Exception? error = null;
        var t = new Thread(() =>
        {
            try { result = work(ComLate.GetActive(KompasBridge.ProgId7) ?? throw new InvalidOperationException("КОМПАС не запущен")); }
            catch (Exception e) { error = e; }
        });
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
        Assert.True(t.Join(TimeSpan.FromSeconds(60)), "КОМПАС не ответил");
        if (error is not null) throw new Xunit.Sdk.XunitException(error.ToString());
        return result;
    }

    private static void OnSta(Action<object> work) => OnSta<bool>(app => { work(app); return true; });

    private static RectMm Round(RectMm r) => new(Math.Round(r.X1), Math.Round(r.Y1), Math.Round(r.X2), Math.Round(r.Y2));

    /// <summary>Ширина и высота из заголовка IHDR.</summary>
    private static (int W, int H) PngSize(byte[] png)
    {
        Assert.True(png.Length > 24 && png[1] == 'P' && png[2] == 'N' && png[3] == 'G', "не PNG");
        static int Be(byte[] b, int i) => (b[i] << 24) | (b[i + 1] << 16) | (b[i + 2] << 8) | b[i + 3];
        return (Be(png, 16), Be(png, 20));
    }
}
