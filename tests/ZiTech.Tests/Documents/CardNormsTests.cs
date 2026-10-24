using ZiTech.Core.Calc;
using ZiTech.Core.Model;
using ZiTech.Documents;

namespace ZiTech.Tests.Documents;

/// <summary>Карты печатают те же нормы, что таблица нормирования (NormCalculator).</summary>
public sealed class CardNormsTests
{
    /// <summary>То задано только режимом перехода, Тв — вручную у перехода, аобс — у второго станка, Ктв — у операции.</summary>
    private static TechProcess ProcessWithModeOnlyTo()
    {
        var (p, _) = DocTestData.Process(1, 1, sketches: false);
        var op = p.Operations().First();
        op.Equipment.Clear();
        op.Equipment.Add(new Equipment { Name = "Станок без аобс", Model = "1" });
        op.Equipment.Add(new Equipment { Name = "Станок", Model = "2", ServiceAllowancePct = 10 });
        op.Norm.Ktv = 1.2;
        var st = op.Children.OfType<Step>().Single();
        st.Mode.Kind = "turning";
        CuttingCalculator.Set(st.Mode, ModeKeys.To, 2.5);
        st.Norm.Tv = 1;
        return p;
    }

    [Fact]
    public void OperationCard_Tsht_EqualsNormTable_WhenToOnlyFromMode()
    {
        var p = ProcessWithModeOnlyTo();
        var op = p.Operations().First();
        // (2,5 + 1·1,2)·(1 + 10/100) = 4,07 — разобрано вручную.
        Assert.Equal(4.07, NormCalculator.Compute(p, op).Tsht, 6);

        var ok = FormCatalog.Get(FormIds.OperationCard).Layout(p, DocTestData.Card(p, FormIds.OperationCard), DocTestData.Context()).First();
        var texts = ok.Items.OfType<PText>().Select(t => t.Text).ToList();
        Assert.Contains("4,07", texts);   // Тшт
        Assert.Contains("2,5", texts);    // То из режима
    }

    [Fact]
    public void RouteCard_Tsht_EqualsNormTable_WhenToOnlyFromMode()
    {
        var p = ProcessWithModeOnlyTo();
        var mk = FormCatalog.Get(FormIds.RouteCard).Layout(p, DocTestData.Card(p, FormIds.RouteCard), DocTestData.Context()).First();
        var texts = mk.Items.OfType<PText>().Select(t => t.Text).ToList();
        Assert.Contains("4,07", texts);
    }
}
