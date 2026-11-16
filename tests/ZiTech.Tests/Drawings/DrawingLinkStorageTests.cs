using System.IO.Compression;
using System.Text;
using ZiTech.Core.Drawings;
using ZiTech.Core.Model;
using ZiTech.Core.Ops;
using ZiTech.Core.Text;
using ZiTech.Storage;

namespace ZiTech.Tests.Drawings;

/// <summary>Ссылка на размер чертежа и источник эскиза в .zit; старые файлы без этих полей открываются.</summary>
public sealed class DrawingLinkStorageTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "zitech-link-" + Guid.NewGuid().ToString("N"));
    public DrawingLinkStorageTests() => Directory.CreateDirectory(_dir);
    public void Dispose() => Directory.Delete(_dir, true);

    private static string ProcessJson(Stream zit)
    {
        using var zip = new ZipArchive(zit, ZipArchiveMode.Read, leaveOpen: true);
        using var r = new StreamReader(zip.GetEntry("process.json")!.Open(), Encoding.UTF8);
        return r.ReadToEnd();
    }

    [Fact]
    public void Link_and_sketch_source_survive_round_trip()
    {
        var sketch = new Sketch
        {
            Title = "Эскиз 1", FileName = "sketches/a.png",
            Source = new SketchDrawingSource
            {
                CdwPath = @"C:\d\shaft.cdw", Dpi = 200, DocumentGabarit = new RectMm(-30, 0, 420, 297),
                Dimensions = { new SketchDimensionRect(8589934629, new RectMm(10.5, 20, 30, 24.25)) },
            },
        };
        var checkedAt = new DateTime(2026, 11, 16, 9, 30, 0, DateTimeKind.Utc);
        var dim = new DimensionObj
        {
            Nominal = 30, Diameter = true, Deviation = "k", Grade = 6, Upper = 0.015, Lower = 0.002,
            Link = new DrawingLink
            {
                SketchId = sketch.Id, CdwPath = @"C:\d\shaft.cdw", ObjectId = 8589934629, ViewNumber = 2,
                Kind = DrawingDimensionKind.Diametral, Anchor = "10;20;15", Status = DrawingLinkStatus.Lost, CheckedAtUtc = checkedAt,
            },
        };
        var p = TechProcess.CreateNew();
        var op = new Operation { Name = "Токарная", Sketches = { sketch } };
        op.Children.Add(new Step { Text = new RichText { Segments = { new TextRun { Text = "Точить " }, dim } } });
        p.Children.Add(op);

        using var ms = new MemoryStream();
        ZitFile.Write(ms, p, new ZitAssets());
        ms.Position = 0;
        var json = ProcessJson(ms);
        // camelCase, перечисления строками — как у остальной модели.
        Assert.Contains("\"link\"", json);
        Assert.Contains("\"objectId\": 8589934629", json);
        Assert.Contains("\"status\": \"lost\"", json);
        Assert.Contains("\"kind\": \"diametral\"", json);
        Assert.Contains("\"source\"", json);
        Assert.Contains("\"documentGabarit\"", json);
        // Прямоугольник — только четыре координаты, без вычисляемых ширины и высоты.
        Assert.Equal("{\"x1\":1,\"y1\":2,\"x2\":3,\"y2\":4}",
            System.Text.Json.JsonSerializer.Serialize(new RectMm(1, 2, 3, 4), new System.Text.Json.JsonSerializerOptions(ZitFile.JsonOptions) { WriteIndented = false }));

        var path = Path.Combine(_dir, "t.zit");
        ZitFile.Save(path, p, new ZitAssets());
        var q = ZitFile.Load(path, out _);
        var qop = (Operation)q.Children[0];
        var l = ((DimensionObj)((Step)qop.Children[0]).Text.Segments[1]).Link!;
        Assert.Equal((sketch.Id, @"C:\d\shaft.cdw", 8589934629L, 2, DrawingDimensionKind.Diametral, "10;20;15", DrawingLinkStatus.Lost, checkedAt),
            (l.SketchId!.Value, l.CdwPath, l.ObjectId, l.ViewNumber, l.Kind, l.Anchor, l.Status, l.CheckedAtUtc!.Value));
        var s = qop.Sketches[0].Source!;
        Assert.Equal((@"C:\d\shaft.cdw", 200d, new RectMm(-30, 0, 420, 297)), (s.CdwPath, s.Dpi, s.DocumentGabarit));
        Assert.Equal(new SketchDimensionRect(8589934629, new RectMm(10.5, 20, 30, 24.25)), Assert.Single(s.Dimensions));
    }

    [Fact]
    public void Dimension_without_link_and_sketch_without_source_read_back_as_nulls()
    {
        var p = TechProcess.CreateNew();
        var op = new Operation { Sketches = { new Sketch { FileName = "sketches/a.png" } } };
        op.Children.Add(new Step { Text = new RichText { Segments = { new DimensionObj { Nominal = 5 } } } });
        p.Children.Add(op);
        var path = Path.Combine(_dir, "n.zit");
        ZitFile.Save(path, p, new ZitAssets());
        var q = ZitFile.Load(path, out _);
        var qop = (Operation)q.Children[0];
        Assert.Null(qop.Sketches[0].Source);
        Assert.Null(((DimensionObj)((Step)qop.Children[0]).Text.Segments[0]).Link);
    }

    /// <summary>Файл, записанный до появления ссылок: у размера нет «link», у эскиза нет «source».</summary>
    [Fact]
    public void Old_zit_without_the_new_fields_opens()
    {
        const string json = """
        {
          "format": "zit",
          "version": 1,
          "process": {
            "id": "11111111-1111-1111-1111-111111111111",
            "info": { "documentDesignation": "Старый ТП" },
            "children": [
              {
                "$type": "operation",
                "id": "22222222-2222-2222-2222-222222222222",
                "number": "005",
                "name": "Токарная",
                "sketches": [ { "id": "33333333-3333-3333-3333-333333333333", "title": "Эскиз 1", "fileName": "sketches/a.png" } ],
                "children": [
                  {
                    "$type": "step",
                    "id": "44444444-4444-4444-4444-444444444444",
                    "number": "1",
                    "text": { "segments": [
                      { "$type": "run", "text": "Точить " },
                      { "$type": "dimension", "id": "55555555-5555-5555-5555-555555555555", "nominal": 20, "diameter": true,
                        "deviation": "h", "grade": 6, "hole": false, "showGrade": true, "upper": 0, "lower": -0.013, "showDeviations": true }
                    ] }
                  }
                ]
              }
            ]
          }
        }
        """;
        var path = Path.Combine(_dir, "old.zit");
        using (var fs = File.Create(path))
        using (var zip = new ZipArchive(fs, ZipArchiveMode.Create))
        {
            using var s = zip.CreateEntry("process.json").Open();
            s.Write(Encoding.UTF8.GetBytes(json));
        }

        var p = ZitFile.Load(path, out _);
        var op = (Operation)p.Children[0];
        var sketch = Assert.Single(op.Sketches);
        Assert.Equal("sketches/a.png", sketch.FileName);
        Assert.Null(sketch.Source);
        var step = (Step)op.Children[0];
        var dim = (DimensionObj)step.Text.Segments[1];
        Assert.Null(dim.Link);
        Assert.Equal("Точить ⌀20h6(−0,013)", step.Text.ToPlain());
        // Сверка на таком процессе ничего не находит и ничего не меняет.
        var plan = DimensionSync.Plan(p, _ => throw new InvalidOperationException("ссылок нет — читать нечего"));
        Assert.Empty(plan.Changes);
        Assert.Null(plan.Command);
    }

    /// <summary>Копирование узла (буфер обмена) сохраняет ссылку отдельным объектом.</summary>
    [Fact]
    public void Clone_copies_link()
    {
        var dim = new DimensionObj { Nominal = 5, Link = new DrawingLink { CdwPath = "a.cdw", ObjectId = 7, Anchor = "x" } };
        var step = new Step { Text = new RichText { Segments = { dim } } };
        var copy = NodeCloner.Clone(step);
        var l = ((DimensionObj)copy.Text.Segments[0]).Link!;
        Assert.NotSame(dim.Link, l);
        Assert.Equal(("a.cdw", 7L, "x"), (l.CdwPath, l.ObjectId, l.Anchor));
    }
}
