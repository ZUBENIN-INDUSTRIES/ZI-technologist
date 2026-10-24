using ZiTech.Core.Model;
using ZiTech.Core.Text;
using ZiTech.Storage;

namespace ZiTech.Tests.Text;

/// <summary>Текст с объектами сохраняется в .zit и восстанавливается той же структурой.</summary>
public sealed class RichTextStorageTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "zitech-text-" + Guid.NewGuid().ToString("N"));
    public RichTextStorageTests() => Directory.CreateDirectory(_dir);
    public void Dispose() => Directory.Delete(_dir, true);

    [Fact]
    public void All_inline_objects_survive_zit_round_trip()
    {
        var text = new RichText
        {
            Segments =
            {
                new TextRun { Text = "Точить ", Bold = true },
                new DimensionObj { Nominal = 20, Diameter = true, Deviation = "js", Grade = 6, Hole = false, Upper = 0.0065, Lower = -0.0065,
                    Marker = 2, ShowValue = true, Framed = true, Underlined = true, Before = "до ", After = " мм", ParamName = "D", ShowParamName = true, Comment = "чистовой" },
                new TextRun { Text = "2", Script = Script.Super },
                new AngleObj { Degrees = 45, Minutes = 30, Seconds = 15, Upper = 0.25, Lower = -0.25, Unit = AngleUnit.Degrees, Marker = 4 },
                new RoughnessObj { Parameter = "Rz", Value = 20, Method = RoughnessMethod.Removal, Direction = "⊥", Tolerance = "+20 %", BaseLength = 0.8 },
                new ThreadObj { Diameter = 16, Pitch = 1.5, Tolerance = "6g", LeftHand = true, Internal = false },
                new ThreadObj { Type = "G", Manual = "G1/2-A" },
                new FormToleranceObj { Symbol = "⊥", Value = 0.02, Value2 = 100, TextBefore = "⌀", TextAfter = "Ⓜ", Bases = "А", Base2 = "Б" },
                new QuantityObj { Value = 5, Unit = "кг", Upper = 0.1, Lower = -0.1 },
                new MarkerObj { Number = 7 },
                new SymbolObj { Symbol = "≤" },
            },
        };
        var p = TechProcess.CreateNew();
        var op = new Operation { Name = "Токарная" };
        op.Children.Add(new Step { Text = text });
        p.Children.Add(op);
        p.Children.Add(new Comment { Text = new RichText { Segments = { new TextRun { Text = "См. " }, new MarkerObj { Number = 1 } } } });

        var path = Path.Combine(_dir, "t.zit");
        ZitFile.Save(path, p, new ZitAssets());
        var q = ZitFile.Load(path, out _);

        var back = ((Step)((Operation)q.Children[0]).Children[0]).Text;
        var opts = new TextRenderOptions();
        Assert.Equal(text.ToPlain(opts), back.ToPlain(opts));
        Assert.Equal(text.Segments.Select(s => s.GetType()), back.Segments.Select(s => s.GetType()));
        var dim = (DimensionObj)back.Segments[1];
        Assert.Equal((2, true, true, "чистовой", ((InlineObject)text.Segments[1]).Id), (dim.Marker!.Value, dim.Framed, dim.Underlined, dim.Comment!, dim.Id));
        var angle = (AngleObj)back.Segments[3];
        Assert.Equal((15, AngleUnit.Degrees), (angle.Seconds, angle.Unit));
        Assert.Equal(RoughnessMethod.Removal, ((RoughnessObj)back.Segments[4]).Method);
        Assert.True(((ThreadObj)back.Segments[5]).LeftHand);
        Assert.Equal("Б", ((FormToleranceObj)back.Segments[7]).Base2);
        Assert.Equal("См. (1)", ((Comment)q.Children[1]).Text.ToPlain(opts));
    }
}
