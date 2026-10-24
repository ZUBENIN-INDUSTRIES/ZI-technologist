using ZiTech.Core.Text;

namespace ZiTech.Tests.Text;

/// <summary>Правка текста без изменения исходного объекта (модель меняется только командой с новым текстом).</summary>
public sealed class RichTextOpsTests
{
    private static RichText Sample(out DimensionObj dim)
    {
        dim = new DimensionObj { Nominal = 20, Marker = 2 };
        return new RichText { Segments = { new TextRun { Text = "Точить " }, dim, new TextRun { Text = " и " }, new MarkerObj { Number = 5 } } };
    }

    [Fact]
    public void Replace_and_remove_return_new_text_and_keep_original()
    {
        var t = Sample(out var dim);
        var edited = RichTextOps.CloneObject(dim);
        edited.Nominal = 30;
        var r = RichTextOps.Replace(t, dim.Id, edited);
        Assert.Equal("Точить (2) 30 и (5)", r.ToPlain());
        Assert.Equal("Точить (2) 20 и (5)", t.ToPlain());
        Assert.Equal(dim.Id, edited.Id);

        var removed = RichTextOps.Remove(t, dim.Id);
        Assert.Equal("Точить  и (5)", removed.ToPlain());
        Assert.Equal(4, t.Segments.Count);
    }

    [Fact]
    public void Append_merges_runs_and_next_marker_follows_used_numbers()
    {
        var t = Sample(out _);
        Assert.Equal(6, RichTextOps.NextMarker(t));
        var a = RichTextOps.Append(t, new QuantityObj { Value = 5, Unit = "кг" });
        Assert.Equal("Точить (2) 20 и (5) 5 кг", a.ToPlain());
        Assert.Equal(1, RichTextOps.NextMarker(new RichText()));
        var n = RichTextOps.Normalize(new RichText { Segments = { new TextRun { Text = "a" }, new TextRun { Text = "b" }, new TextRun { Text = "" } } });
        Assert.Equal("ab", Assert.IsType<TextRun>(Assert.Single(n.Segments)).Text);
    }

    [Fact]
    public void Clone_keeps_structure_and_renew_ids_on_request()
    {
        var t = Sample(out var dim);
        var c = RichTextOps.Clone(t);
        Assert.NotSame(t.Segments[1], c.Segments[1]);
        Assert.Equal(dim.Id, ((InlineObject)c.Segments[1]).Id);
        var fresh = RichTextOps.Clone(t, renewIds: true);
        Assert.NotEqual(dim.Id, ((InlineObject)fresh.Segments[1]).Id);
        Assert.Equal(t.ToPlain(), fresh.ToPlain());
    }

    [Fact]
    public void Object_titles_for_parameters_table()
    {
        Assert.Equal("Размер", RichTextOps.KindTitle(new DimensionObj()));
        Assert.Equal("Допуск формы", RichTextOps.KindTitle(new FormToleranceObj()));
    }
}
