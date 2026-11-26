using System.IO.Compression;
using System.Text.Json;
using ZiTech.Core.Model;
using ZiTech.Core.Text;
using ZiTech.Storage;

namespace ZiTech.Tests.Storage;

public sealed class ZitFileTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "zitech-tests-" + Guid.NewGuid().ToString("N"));

    public ZitFileTests() => Directory.CreateDirectory(_dir);
    public void Dispose() => Directory.Delete(_dir, true);

    private static (TechProcess p, ZitAssets a, byte[] png) Sample()
    {
        var p = TechProcess.CreateNew();
        p.Info.DocumentDesignation = "АБВГ.715311.001 ТП";
        p.Info.Letters = ["О1", "", "А"];
        var a = new ZitAssets();
        var png = new byte[] { 0x89, 0x50, 0x4E, 0x47, 1, 2, 3, 250 };
        var sketchName = a.Add(png, ".png");
        var op = new Operation
        {
            Number = "005", Name = "Токарная", Koid = 2,
            Equipment = { new Equipment { Name = "Станок", MaxSpindleRpm = 2000 } },
            Workers = { new Worker { Profession = "Токарь", Kpc = 1.5 } },
            Tooling = { new Tooling { Kind = ToolingKind.MeasuringTool, Name = "Штангенциркуль" } },
            Sketches = { new Sketch { Title = "Эскиз 1", FileName = sketchName } },
            Norm = new TimeNorm { To = 1.25, Tpz = 12 },
        };
        var step = new Step
        {
            Number = "1",
            Text = new RichText
            {
                Segments =
                {
                    new TextRun { Text = "Точить поверхность ", Bold = true },
                    new DimensionObj { Nominal = 25, Diameter = true, Deviation = "h", Grade = 12, Upper = 0, Lower = -0.21, ParamName = "D1" },
                    new TextRun { Text = "2", Script = Script.Super },
                    new RoughnessObj { Parameter = "Ra", Value = 3.2 },
                },
            },
            Mode = new CuttingMode { Kind = "turning", Values = { ["n"] = new ModeValue { Value = 800, Unit = "об/мин" } } },
            Children = { new Comment { Text = new RichText("Внимание") } },
        };
        op.Children.Add(step);
        p.Children.AddRange([new TechInstruction { Text = new RichText("ИОТ-1") }, op]);
        p.Cards.Cards[2].Designations[op.Id] = "ОК-005";
        p.Cards.Cards[1].ExcludedOperations.Add(op.Id);
        p.Approvals.Default[0].Name = "Иванов";
        p.Approvals.Default[0].Date = new DateOnly(2026, 10, 24);
        p.Approvals.PerOperation[op.Id] = [new Signature { Role = "Проверил", Name = "Петров" }];
        p.Source.Materials.Add(new MaterialRow { Grade = "Сталь 45", Shape = BlankShape.Round, Density = 7.85 });
        return (p, a, png);
    }

    [Fact]
    public void Round_trip_keeps_tree_text_objects_and_sketch_bytes()
    {
        var (p, a, png) = Sample();
        var path = Path.Combine(_dir, "Вал.zit");
        ZitFile.Save(path, p, a);

        var q = ZitFile.Load(path, out var qa);

        Assert.Equal(p.Id, q.Id);
        Assert.Equal("АБВГ.715311.001 ТП", q.Info.DocumentDesignation);
        Assert.Equal(["О1", "", "А"], q.Info.Letters);
        Assert.IsType<TechInstruction>(q.Children[0]);
        var op = Assert.IsType<Operation>(q.Children[1]);
        Assert.Equal(("005", "Токарная", 2), (op.Number, op.Name, op.Koid));
        Assert.Equal(2000, op.Equipment[0].MaxSpindleRpm);
        Assert.Equal(1.5, op.Workers[0].Kpc);
        Assert.Equal(ToolingKind.MeasuringTool, op.Tooling[0].Kind);
        Assert.Equal(1.25, op.Norm.To);
        Assert.Null(op.Norm.Tv);
        var step = Assert.IsType<Step>(op.Children[0]);
        var dim = Assert.IsType<DimensionObj>(step.Text.Segments[1]);
        Assert.Equal((25.0, "h", 12, -0.21, "D1"), (dim.Nominal, dim.Deviation, dim.Grade!.Value, dim.Lower!.Value, dim.ParamName!));
        Assert.Equal(Script.Super, Assert.IsType<TextRun>(step.Text.Segments[2]).Script);
        Assert.IsType<RoughnessObj>(step.Text.Segments[3]);
        Assert.Equal(800, step.Mode.Values["n"].Value);
        Assert.Equal("Внимание", Assert.IsType<Comment>(step.Children[0]).Text.ToPlain());
        Assert.Equal("ОК-005", q.Cards.Cards[2].Designations[op.Id]);
        Assert.Contains(op.Id, q.Cards.Cards[1].ExcludedOperations);
        Assert.Equal(new DateOnly(2026, 10, 24), q.Approvals.Default[0].Date);
        Assert.Equal("Петров", q.Approvals.PerOperation[op.Id][0].Name);
        Assert.Equal(BlankShape.Round, q.Source.Materials[0].Shape);
        Assert.Equal(png, qa.Get(op.Sketches[0].FileName));
    }

    [Fact]
    public void Archive_is_zip_with_versioned_process_json_and_sketch_folder()
    {
        var (p, a, _) = Sample();
        var path = Path.Combine(_dir, "a.zit");
        ZitFile.Save(path, p, a);

        using var zip = ZipFile.OpenRead(path);
        using var json = JsonDocument.Parse(zip.GetEntry("process.json")!.Open());
        Assert.Equal("zit", json.RootElement.GetProperty("format").GetString());
        Assert.Equal(1, json.RootElement.GetProperty("version").GetInt32());
        Assert.Contains(zip.Entries, e => e.FullName.StartsWith("sketches/") && e.FullName.EndsWith(".png"));
    }

    [Fact]
    public void Failed_save_keeps_original_file_intact_and_leaves_no_temp()
    {
        var (p, a, _) = Sample();
        var path = Path.Combine(_dir, "b.zit");
        ZitFile.Save(path, p, a);
        var before = File.ReadAllBytes(path);

        p.Info.DocumentDesignation = "Изменено";
        using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))   // файл занят — замена невозможна
            Assert.ThrowsAny<IOException>(() => ZitFile.Save(path, p, a));

        Assert.Equal(before, File.ReadAllBytes(path));
        Assert.Single(Directory.GetFiles(_dir));
    }

    [Fact]
    public void Not_a_zit_file_gives_readable_error()
    {
        var path = Path.Combine(_dir, "bad.zit");
        File.WriteAllText(path, "это не архив");
        var ex = Assert.Throws<InvalidDataException>(() => ZitFile.Load(path, out _));
        Assert.Contains("ZI-technologist", ex.Message);
    }
}
