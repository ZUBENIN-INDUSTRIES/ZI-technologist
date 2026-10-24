using ZiTech.Core.Model;

namespace ZiTech.Tests.Core;

public class NewProcessTests
{
    [Fact]
    public void New_process_has_default_card_set_and_five_signature_roles()
    {
        var p = TechProcess.CreateNew();
        Assert.Equal(["TL_3.1105-84_f2", "MK_3.1118-82_f2", "OK_3.1404-86_f3", "KE_3.1105-84_f7"],
            p.Cards.Cards.Select(c => c.FormId));
        Assert.True(p.Cards.ContinuousNumbering);
        Assert.False(p.Cards.MergeOperationCards);
        Assert.Equal(1, p.Cards.FirstPage);
        Assert.Equal(["Разработал", "Проверил", "Н.контр.", "Нач. БТК", "Утвердил"], p.Approvals.Default.Select(s => s.Role));
        Assert.Equal("Новая технология", p.Info.DocumentDesignation);
        Assert.Equal(3, p.Info.Letters.Length);
    }
}
