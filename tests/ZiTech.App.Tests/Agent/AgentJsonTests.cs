using System.IO;
using ZiTech.Core.Drawings;
using ZiTech.Core.Text;
using ZiTech.Kompas;
using ZiTech.Storage;
using ZiTech.Tools.ZitAgent;

namespace ZiTech.App.Tests.Agent;

/// <summary>JSON агента с эскизом из чертежа КОМПАС, картинкой и размером-ссылкой (<c>zitagent pack</c>) — без КОМПАС.</summary>
public class AgentJsonTests
{
    private const string Json = """
        { "process": { "info": { "documentDesignation": "АБВГ.10101.00001" }, "children": [
          { "$type": "operation", "number": "010", "name": "Токарная",
            "sketches": [ { "title": "С чертежа", "cdw": "dwg\\Вал.cdw", "noFrame": true }, { "file": "эскиз.png" } ],
            "children": [
              { "$type": "step", "text": { "segments": [ { "$type": "run", "text": "Установить заготовку" } ] } },
              { "$type": "step", "text": { "segments": [
                { "$type": "run", "text": "Точить поверхность " },
                { "$type": "dimension", "cdw": "dwg\\Вал.cdw", "objectId": 8589934629 },
                { "$type": "dimension", "nominal": 40, "link": { "cdwPath": "C:\\x\\old.cdw", "objectId": 5, "checkedAtUtc": "2026-11-01T00:00:00Z" } }
              ] } } ] } ] } }
        """;

    private static readonly string Dir = Path.Combine(Path.GetTempPath(), "zitagent-json");

    [Fact]
    public void Short_fields_become_pending_sketches_and_links_with_full_paths()
    {
        var input = AgentJson.Parse(Json, Dir);
        var op = input.Process.Operations().Single();
        Assert.Equal(2, op.Sketches.Count);

        var cdw = input.Sketches[0];
        Assert.True(cdw.IsCdw);
        Assert.True(cdw.NoFrame);
        Assert.Same(op.Sketches[0], cdw.Sketch);
        Assert.Equal("С чертежа", cdw.Sketch.Title);
        Assert.Equal(Path.Combine(Dir, "dwg", "Вал.cdw"), cdw.Path);
        var file = input.Sketches[1];
        Assert.False(file.IsCdw);
        Assert.Equal("Эскиз 2", file.Sketch.Title);
        Assert.Equal(Path.Combine(Dir, "эскиз.png"), file.Path);

        var pending = Assert.Single(input.PendingLinks);       // ссылка из unpack (с checkedAtUtc) не трогается
        Assert.Equal(Path.Combine(Dir, "dwg", "Вал.cdw"), pending.Dimension.Link!.CdwPath);
        Assert.Equal(8589934629, pending.Dimension.Link.ObjectId);
        Assert.Equal(1, pending.SegmentIndex);
        Assert.True(input.NeedsKompas);
        Assert.Equal(2, DimensionSync.FindLinks(input.Process).Count);
    }

    [Fact]
    public void Link_without_object_id_is_a_json_error() =>
        Assert.Throws<InvalidDataException>(() => AgentJson.Parse(
            """{ "children": [ { "$type": "operation", "children": [ { "$type": "step", "text": { "segments": [ { "$type": "dimension", "cdw": "a.cdw" } ] } } ] } ] }""", Dir));

    [Fact]
    public async Task Without_kompas_pack_reports_an_error_with_advice_but_takes_picture_files()
    {
        Directory.CreateDirectory(Path.Combine(Dir, "dwg"));
        File.WriteAllBytes(Path.Combine(Dir, "dwg", "Вал.cdw"), [1]);
        File.WriteAllBytes(Path.Combine(Dir, "эскиз.png"), [0x89, 0x50, 0x4E, 0x47]);
        var input = AgentJson.Parse(Json, Dir);
        var assets = new ZitAssets();

        var errors = await AgentKompas.ResolveAsync(input, assets, () => new NullKompasBridge(), _ => { });

        Assert.Equal(AgentKompas.NoKompas, Assert.Single(errors));
        Assert.Contains("Запустите КОМПАС-3D", errors[0]);
        Assert.True(assets.Contains(input.Sketches[1].Sketch.FileName));

        // Без эскиза «cdw» и ссылок КОМПАС не нужен
        var plain = AgentJson.Parse("""{ "children": [ { "$type": "operation", "sketches": [ { "file": "эскиз.png" } ] } ] }""", Dir);
        Assert.False(plain.NeedsKompas);
        Assert.Empty(await AgentKompas.ResolveAsync(plain, new ZitAssets(), () => throw new InvalidOperationException("КОМПАС не нужен"), _ => { }));
    }
}
