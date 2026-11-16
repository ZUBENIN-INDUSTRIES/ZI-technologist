using ZiTech.Core.Drawings;
using ZiTech.Core.Model;
using ZiTech.Core.Text;
using ZiTech.Documents;
using ZiTech.Tests.Documents;

namespace ZiTech.Tests.Drawings;

/// <summary>Размер чертежа → размер в тексте со ссылкой; записи допусков — как в исследовании (п. 1).</summary>
public sealed class LinkedDimensionFactoryTests
{
    private const string Cdw = @"C:\d\shaft.cdw";
    private static readonly DateTime T = new(2026, 11, 16, 10, 0, 0, DateTimeKind.Utc);

    internal static DrawingDimension Dim(long id = 100, DrawingDimensionKind kind = DrawingDimensionKind.Linear, int sign = 0,
        double nominal = 40, string? text = null, string tol = "", double? up = null, double? low = null,
        string prefix = "", string suffix = "", string anchor = "0;0;40;0", int view = 1) =>
        new(id, view, kind, sign, nominal, text ?? InlineObject.Num(nominal), tol, up, low, prefix, suffix, anchor, null);

    private static DimensionObj Make(DrawingDimension d) => LinkedDimensionFactory.Create(d, Cdw, null, T)!;

    [Fact]
    public void Plain_linear_dimension()
    {
        var o = Make(Dim(nominal: 150));
        Assert.Equal("150", o.ValueText());
        Assert.False(o.Diameter);
        Assert.Null(o.Upper);
        Assert.Null(o.Lower);
    }

    [Fact]
    public void Link_carries_identity_of_the_drawing_object()
    {
        var sketch = Guid.NewGuid();
        var o = LinkedDimensionFactory.Create(Dim(id: 8589934629, view: 2, anchor: "1;2;3;4"), Cdw, sketch, T)!;
        var l = o.Link!;
        Assert.Equal((sketch, Cdw, 8589934629L, 2, DrawingDimensionKind.Linear, "1;2;3;4", DrawingLinkStatus.Ok, T),
            (l.SketchId!.Value, l.CdwPath, l.ObjectId, l.ViewNumber, l.Kind, l.Anchor, l.Status, l.CheckedAtUtc!.Value));
    }

    /// <summary>Диаметр на главном виде — линейный размер с Sign=1; квалитет есть → квалитет и отклонения в скобках.</summary>
    [Fact]
    public void Diameter_with_grade_keeps_grade_and_deviations()
    {
        var o = Make(Dim(sign: 1, nominal: 30, tol: "k6", up: 0.015, low: 0.002));
        Assert.Equal((true, "k", 6, false), (o.Diameter, o.Deviation, o.Grade!.Value, o.Hole));
        Assert.Equal((0.015, 0.002), (o.Upper!.Value, o.Lower!.Value));
        Assert.Equal("⌀30k6(+0,015/+0,002)", o.ValueText());
    }

    [Fact]
    public void Grade_without_numbers_gets_deviations_from_tables()
    {
        var o = Make(Dim(sign: 1, nominal: 20, tol: "h6"));
        Assert.Equal("⌀20h6(−0,013)", o.ValueText());
    }

    [Theory]
    [InlineData("H12", "H", 12, true)]
    [InlineData("js9", "js", 9, false)]
    [InlineData("JS9", "JS", 9, true)]
    [InlineData("h7", "h", 7, false)]
    public void Grade_string_is_split_and_case_gives_hole(string tol, string dev, int grade, bool hole)
    {
        var o = Make(Dim(nominal: 40, tol: tol));
        Assert.Equal((dev, grade, hole), (o.Deviation, o.Grade!.Value, o.Hole));
    }

    [Fact]
    public void Only_deviations()
    {
        var o = Make(Dim(nominal: 30, up: 0.1, low: -0.05));
        Assert.Equal(("", (int?)null), (o.Deviation, o.Grade));
        Assert.Equal("30+0,1/−0,05", o.ValueText());
    }

    [Fact]
    public void Symmetric_deviations_print_as_plus_minus()
    {
        var o = Make(Dim(nominal: 50, up: 0.2, low: -0.2));
        Assert.Equal("50±0,2", o.ValueText());
    }

    [Fact]
    public void Zero_deviations_mean_no_deviations()
    {
        var o = Make(Dim(nominal: 50, up: 0, low: 0));
        Assert.Equal(((double?)null, (double?)null), (o.Upper, o.Lower));
    }

    [Fact]
    public void Radius_sign_and_prefix_suffix()
    {
        var o = Make(Dim(kind: DrawingDimensionKind.Radial, sign: 3, nominal: 5));
        Assert.Equal("R5", o.Render(new TextRenderOptions()));
        var chamfer = Make(Dim(nominal: 2, suffix: "×45°", prefix: "2 фаски "));
        Assert.Equal("2 фаски 2×45°", chamfer.Render(new TextRenderOptions()));
    }

    /// <summary>Номинал вписан руками: в ссылку — текст с чертежа, число КОМПАС — только запасное.</summary>
    [Fact]
    public void Manual_nominal_text_wins_over_measured_value()
    {
        Assert.Equal(1.5, Make(Dim(nominal: 1.4999, text: "1,5")).Nominal);
        Assert.Equal(12, Make(Dim(nominal: 12, text: "примерно")).Nominal);
    }

    [Fact]
    public void Unparsable_tolerance_is_kept_as_text()
    {
        var o = Make(Dim(nominal: 30, sign: 1, tol: "H7/k6"));
        Assert.Null(o.Grade);
        Assert.Equal("⌀30H7/k6", o.Render(new TextRenderOptions()));
    }

    [Theory]
    [InlineData(DrawingDimensionKind.Angular)]
    [InlineData(DrawingDimensionKind.Other)]
    public void Angular_and_other_kinds_are_rejected(DrawingDimensionKind kind)
    {
        var d = Dim(kind: kind, nominal: 45, text: "45°");
        Assert.False(LinkedDimensionFactory.CanLink(d));
        Assert.Null(LinkedDimensionFactory.Create(d, Cdw, null, T));
    }

    /// <summary>Печать: путь карт — <c>Step.Text.ToPlain</c> → строка «О» операционной карты; ссылка не видна.</summary>
    [Fact]
    public void Linked_dimension_prints_in_cards_like_an_ordinary_one()
    {
        var linked = Make(Dim(sign: 1, nominal: 30, tol: "k6", up: 0.015, low: 0.002));
        var plain = new DimensionObj { Nominal = 30, Diameter = true, Deviation = "k", Grade = 6, Upper = 0.015, Lower = 0.002 };
        Assert.Equal(RowText(plain), RowText(linked));
        Assert.Equal("1. Точить ⌀30k6(+0,015/+0,002)", RowText(linked));

        linked.Link!.Status = DrawingLinkStatus.Lost;       // потерянная ссылка печатается последним значением
        Assert.Equal("1. Точить ⌀30k6(+0,015/+0,002)", RowText(linked));
    }

    private static string RowText(DimensionObj dim)
    {
        var (p, _) = DocTestData.Process(1, 1, sketches: false);
        var step = p.Operations().First().Children.OfType<Step>().First();
        step.Text = new RichText { Segments = { new TextRun { Text = "Точить " }, dim } };
        var pages = FormCatalog.Get(FormIds.OperationCard).Layout(p, DocTestData.Card(p, FormIds.OperationCard), DocTestData.Context()).ToList();
        return string.Join(" ", pages.SelectMany(x => x.Rows).Where(r => r.Symbol == "О").Select(r => r.Text));
    }
}
