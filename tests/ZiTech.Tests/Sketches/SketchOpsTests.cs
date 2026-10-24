using ZiTech.Core.Editing;
using ZiTech.Core.Model;
using ZiTech.Storage;

namespace ZiTech.Tests.Sketches;

/// <summary>Хранилище байтов эскизов поверх ZitAssets — как в программе.</summary>
internal sealed class AssetsStorage(ZitAssets assets) : ISketchStorage
{
    public void Put(string fileName, byte[] data) => assets.Set(fileName, data);
    public void Remove(string fileName) => assets.Remove(fileName);
    public byte[]? TryGet(string fileName) => assets.Contains(fileName) ? assets.Get(fileName) : null;
}

public sealed class SketchOpsTests
{
    private readonly TechProcess _p = TechProcess.CreateNew();
    private readonly ZitAssets _assets = new();
    private readonly EditHistory _h;
    private readonly ISketchStorage _store;
    private readonly Operation _op = new() { Name = "Токарная" };

    public SketchOpsTests()
    {
        _h = new EditHistory(_p);
        _store = new AssetsStorage(_assets);
        _h.Execute(ProcessOps.AddOperation(_op));
    }

    private Sketch Add(params byte[] data)
    {
        var cmd = SketchOps.Add(_op.Id, data, ".png", _store);
        _h.Execute(cmd);
        return cmd.Sketch;
    }

    [Fact]
    public void Add_puts_bytes_and_numbers_titles_and_undo_removes_both()
    {
        var a = Add(1);
        var b = Add(2);
        Assert.Equal(["Эскиз 1", "Эскиз 2"], _op.Sketches.Select(s => s.Title));
        Assert.Equal([2], _assets.Get(b.FileName));
        Assert.StartsWith("sketches/", a.FileName);

        _h.Undo();
        Assert.Single(_op.Sketches);
        Assert.False(_assets.Contains(b.FileName));
        _h.Redo();
        Assert.Equal(2, _op.Sketches.Count);
        Assert.Equal([2], _assets.Get(b.FileName));
    }

    [Fact]
    public void Remove_renumbers_default_titles_and_undo_restores_position_and_bytes()
    {
        var a = Add(1); var b = Add(2); var c = Add(3);
        _h.Execute(SketchOps.Remove(_op.Id, b, _store));
        Assert.Equal([a, c], _op.Sketches);
        Assert.Equal(["Эскиз 1", "Эскиз 2"], _op.Sketches.Select(s => s.Title));
        Assert.False(_assets.Contains(b.FileName));

        _h.Undo();
        Assert.Equal([a, b, c], _op.Sketches);
        Assert.Equal("Эскиз 2", b.Title);
        Assert.Equal("Эскиз 3", c.Title);
        Assert.Equal([2], _assets.Get(b.FileName));
    }

    [Fact]
    public void Move_reorders_keeps_custom_titles_and_is_undoable()
    {
        var a = Add(1); var b = Add(2);
        _h.Execute(ProcessOps.SetProperty(b, nameof(Sketch.Title), "Вид сверху"));
        _h.Execute(SketchOps.Move(_op.Id, b, -1));
        Assert.Equal([b, a], _op.Sketches);
        Assert.Equal("Вид сверху", b.Title);
        Assert.Equal("Эскиз 2", a.Title);

        _h.Undo();
        Assert.Equal([a, b], _op.Sketches);
        Assert.Equal("Эскиз 1", a.Title);
    }

    [Fact]
    public void Move_past_the_edge_is_not_possible()
    {
        var a = Add(1);
        Assert.False(SketchOps.CanMove(_op, a, -1));
        Assert.False(SketchOps.CanMove(_op, a, 1));
        var b = Add(2);
        Assert.True(SketchOps.CanMove(_op, a, 1));
        Assert.False(SketchOps.CanMove(_op, b, 1));
    }

    [Fact]
    public void ReplaceData_swaps_bytes_and_undo_returns_old()
    {
        var a = Add(1);
        _h.Execute(SketchOps.ReplaceData(a, [9, 9], _store));
        Assert.Equal([9, 9], _assets.Get(a.FileName));
        _h.Undo();
        Assert.Equal([1], _assets.Get(a.FileName));
        Assert.True(_h.CanRedo);
    }

    [Fact]
    public void Sketches_survive_zit_round_trip()
    {
        var a = Add(0x89, 0x50, 0x4E, 0x47);
        _h.Execute(ProcessOps.SetProperty(a, nameof(Sketch.Title), "Схема наладки"));
        var path = Path.Combine(Path.GetTempPath(), $"sketch-{Guid.NewGuid():N}.zit");
        try
        {
            ZitFile.Save(path, _p, _assets);
            var loaded = ZitFile.Load(path, out var assets2);
            var s = Assert.Single(loaded.Operations().Single().Sketches);
            Assert.Equal("Схема наладки", s.Title);
            Assert.Equal([0x89, 0x50, 0x4E, 0x47], assets2.Get(s.FileName));
        }
        finally { File.Delete(path); }
    }
}
