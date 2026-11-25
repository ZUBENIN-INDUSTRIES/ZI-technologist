using System.IO;
using System.Text.Json;
using Xunit.Abstractions;
using ZiTech.Core.Drawings;
using ZiTech.Core.Model;
using ZiTech.Core.Text;
using ZiTech.Storage;
using ZiTech.Tools.ZitAgent;

namespace ZiTech.App.Tests.Kompas;

/// <summary><c>zitagent kompas-dims</c> и <c>pack</c> с эскизом из чертежа и размером-ссылкой — на живом КОМПАС.</summary>
[Collection(KompasCollection.Name)]
public class AgentKompasTests(KompasFixture kompas, ITestOutputHelper output)
{
    [KompasFact]
    public async Task Pack_takes_sketch_with_source_and_linked_dimension_values_from_the_drawing()
    {
        if (!kompas.Ready) return;
        var snap = await kompas.Bridge.ReadDrawingAsync(KompasFixture.ShaftPath, false);
        Assert.True(snap is not null, kompas.Bridge.LastError);
        var rows = AgentKompas.Rows(snap!);
        Assert.Equal(18, rows.Count);
        var k6 = Assert.Single(rows, r => r.Text == "⌀30k6(+0,015/+0,002)");
        Assert.False(Assert.Single(rows, r => r.Kind == DrawingDimensionKind.Angular).CanLink);

        var cdw = JsonSerializer.Serialize(KompasFixture.ShaftPath);
        var json = $$"""
            { "children": [ { "$type": "operation", "number": "010", "name": "Токарная",
                "sketches": [ { "cdw": {{cdw}}, "noFrame": true } ],
                "children": [ { "$type": "step", "text": { "segments": [
                  { "$type": "run", "text": "Точить поверхность " },
                  { "$type": "dimension", "cdw": {{cdw}}, "objectId": {{k6.ObjectId}} } ] } } ] } ] }
            """;
        var input = AgentJson.Parse(json, Path.GetTempPath());
        var assets = new ZitAssets();
        var errors = await AgentKompas.ResolveAsync(input, assets, () => kompas.Bridge, output.WriteLine);
        Assert.Empty(errors);

        var out_ = Path.Combine(Path.GetTempPath(), $"zitagent-{Guid.NewGuid():N}.zit");
        try
        {
            ZitFile.Save(out_, input.Process, assets);
            var p = ZitFile.Load(out_, out var loaded);
            var op = p.Operations().Single();
            var sketch = Assert.Single(op.Sketches);
            Assert.NotNull(sketch.Source);
            Assert.True(sketch.Source!.NoFrame);
            Assert.NotNull(sketch.Source.Crop);
            Assert.Equal(18, sketch.Source.Details!.Count);
            Assert.True(loaded.Contains(sketch.FileName));
            Assert.True(loaded.Contains(sketch.VectorFileName));

            var dim = op.Children.OfType<Step>().Single().Text.Segments.OfType<DimensionObj>().Single();
            Assert.Equal(30, dim.Nominal);
            Assert.True(dim.Diameter);
            Assert.Equal(("k", 6), (dim.Deviation, dim.Grade));
            Assert.Equal(0.015, dim.Upper!.Value, 6);
            Assert.Equal(0.002, dim.Lower!.Value, 6);
            Assert.Equal(k6.ObjectId, dim.Link!.ObjectId);
            Assert.Equal(sketch.Id, dim.Link.SketchId);
            Assert.Equal(DrawingLinkStatus.Ok, dim.Link.Status);
            Assert.NotNull(dim.Link.CheckedAtUtc);
        }
        finally { File.Delete(out_); }
    }
}
