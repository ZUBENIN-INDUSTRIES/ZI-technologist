using System.Text.Json;
using ZiTech.Core.Text;
using ZiTech.Storage;

namespace ZiTech.Tests.Text;

/// <summary>Печать текста перехода в карты: <see cref="RichText.ToPlain(TextRenderOptions)"/>.</summary>
public sealed class RichTextRenderTests
{
    private static readonly TextRenderOptions AsInProcess = new();

    private static DimensionObj Dim(double nominal, string dev, int grade, bool hole = false, bool dia = false)
    {
        var (u, l) = Tolerances.Get(nominal, dev, grade, hole);
        return new DimensionObj { Nominal = nominal, Deviation = dev, Grade = grade, Upper = u, Lower = l, Diameter = dia };
    }

    [Fact]
    public void Dimension_with_grade_prints_deviations_in_brackets()
    {
        Assert.Equal("20js6(±0,0065)", Dim(20, "js", 6).Render(AsInProcess));
        Assert.Equal("⌀25h12(−0,21)", Dim(25, "h", 12, dia: true).Render(AsInProcess));
        Assert.Equal("30H7(+0,021)", Dim(30, "H", 7, hole: true).Render(AsInProcess));
        Assert.Equal("50f7(−0,025/−0,05)", Dim(50, "f", 7).Render(AsInProcess));
    }

    [Fact]
    public void Dimension_flags_choose_what_is_printed()
    {
        var d = Dim(25, "h", 12, dia: true);
        d.ShowGrade = false;
        Assert.Equal("⌀25−0,21", d.Render(AsInProcess));
        d.ShowGrade = true;
        d.ShowDeviations = false;
        Assert.Equal("⌀25h12", d.Render(AsInProcess));
        var plain = new DimensionObj { Nominal = 20, Diameter = true, Upper = 0.1, Lower = -0.1, Before = "2 фаски ", After = " мм" };
        Assert.Equal("2 фаски ⌀20±0,1 мм", plain.Render(AsInProcess));
        plain.ParamName = "D1";
        plain.ShowParamName = true;
        Assert.Equal("D1=2 фаски ⌀20±0,1 мм", plain.Render(AsInProcess));
    }

    [Fact]
    public void Dimension_print_modes_with_marker()
    {
        var d = new DimensionObj { Nominal = 40, Diameter = true, Marker = 3 };
        Assert.Equal("(3) ⌀40", d.Render(new TextRenderOptions { Mode = DimensionPrint.AsInProcess }));
        Assert.Equal("(3)", d.Render(new TextRenderOptions { Mode = DimensionPrint.MarkerOnly }));
        Assert.Equal("⌀40", d.Render(new TextRenderOptions { Mode = DimensionPrint.ValueOnly }));
        Assert.Equal("(3) ⌀40", d.Render(new TextRenderOptions { Mode = DimensionPrint.MarkerAndValue }));
        Assert.Equal("(3) (⌀40)", d.Render(new TextRenderOptions { Mode = DimensionPrint.MarkerAndValue, AlwaysInBrackets = true }));
        Assert.Equal("③ ⌀40", d.Render(new TextRenderOptions { AsOnDrawing = true }));

        d.ShowValue = false;    // в ТП — только маркер
        Assert.Equal("(3)", d.Render(AsInProcess));
        Assert.Equal("(3) ⌀40", d.Render(new TextRenderOptions { Mode = DimensionPrint.MarkerAndValue }));
        Assert.Equal("⌀40", d.Render(new TextRenderOptions { Mode = DimensionPrint.ValueOnly }));

        var noMarker = new DimensionObj { Nominal = 40 };
        Assert.Equal("40", noMarker.Render(new TextRenderOptions { Mode = DimensionPrint.MarkerOnly }));
    }

    [Fact]
    public void ToPlain_joins_runs_and_objects_by_options()
    {
        var t = new RichText
        {
            Segments =
            {
                new TextRun { Text = "Точить пов. ", Bold = true },
                new DimensionObj { Nominal = 40, Diameter = true, Marker = 1, Deviation = "h", Grade = 14, Upper = 0, Lower = -0.62 },
                new TextRun { Text = " на длину " },
                new DimensionObj { Nominal = 120 },
                new TextRun { Text = ", " },
                new RoughnessObj { Parameter = "Ra", Value = 3.2 },
            },
        };
        Assert.Equal("Точить пов. (1) ⌀40h14(−0,62) на длину 120, Ra 3,2", t.ToPlain(AsInProcess));
        Assert.Equal("Точить пов. (1) на длину 120, Ra 3,2", t.ToPlain(new TextRenderOptions { Mode = DimensionPrint.MarkerOnly }));
        Assert.Equal("Точить пов. (⌀40h14(−0,62)) на длину (120), Ra 3,2",
            t.ToPlain(new TextRenderOptions { Mode = DimensionPrint.ValueOnly, AlwaysInBrackets = true }));
    }

    [Fact]
    public void Other_objects_render_as_text()
    {
        var o = AsInProcess;
        Assert.Equal("45°30′", new AngleObj { Degrees = 45, Minutes = 30 }.Render(o));
        Assert.Equal("30°±30′", new AngleObj { Degrees = 30, Upper = 0.5, Lower = -0.5 }.Render(o));
        Assert.Equal("Ra 3,2", new RoughnessObj { Parameter = "Ra", Value = 3.2 }.Render(o));
        Assert.Equal("Rz 20", new RoughnessObj { Parameter = "Rz", Value = 20 }.Render(o));
        Assert.Equal("M20-6g", new ThreadObj { Diameter = 20, Pitch = 2.5, Tolerance = "6g" }.Render(o));
        Assert.Equal("M20×1,5LH-6H", new ThreadObj { Diameter = 20, Pitch = 1.5, LeftHand = true, Tolerance = "6H" }.Render(o));
        Assert.Equal("Tr40×7", new ThreadObj { Type = "Tr", Manual = "Tr40×7" }.Render(o));
        Assert.Equal("[⊥|0,02|А]", new FormToleranceObj { Symbol = "⊥", Value = 0.02, Bases = "А" }.Render(o));
        Assert.Equal("[⌖|⌀0,1Ⓜ|А|Б]", new FormToleranceObj { Symbol = "⌖", Value = 0.1, TextBefore = "⌀", TextAfter = "Ⓜ", Bases = "А", Base2 = "Б" }.Render(o));
        Assert.Equal("[⏥|0,01/100]", new FormToleranceObj { Symbol = "⏥", Value = 0.01, Value2 = 100 }.Render(o));
        Assert.Equal("120±5 Н·м", new QuantityObj { Value = 120, Unit = "Н·м", Upper = 5, Lower = -5 }.Render(o));
        Assert.Equal("(7)", new MarkerObj { Number = 7 }.Render(o));
        Assert.Equal("⑦", new MarkerObj { Number = 7 }.Render(new TextRenderOptions { AsOnDrawing = true }));
        Assert.Equal("⌀", new SymbolObj { Symbol = "⌀" }.Render(o));
    }

    [Fact]
    public void IsEmpty_is_not_serialized()
    {
        var json = JsonSerializer.Serialize(new RichText("Точить"), ZitFile.JsonOptions);
        Assert.DoesNotContain("isEmpty", json, StringComparison.OrdinalIgnoreCase);
    }
}
