using ZiTech.Core.Model;
using ZiTech.Core.Ops;

namespace ZiTech.Tests.Ops;

public class ToolingKindsTests
{
    [Fact]
    public void Tool_may_be_one_of_six_kinds_and_material_only_vm_or_coolant()
    {
        var tool = ToolingKinds.Allowed(new Tooling { Kind = ToolingKind.Locksmith }).Select(ToolingKinds.Code);
        Assert.Equal(["ПР", "РИ", "ВИ", "СИ", "СП", "СЛ"], tool);

        foreach (var k in new[] { ToolingKind.Material, ToolingKind.Coolant })
            Assert.Equal(["ВМ", "СОЖ"], ToolingKinds.Allowed(new Tooling { Kind = k }).Select(ToolingKinds.Code));
    }

    [Fact]
    public void Every_kind_has_full_russian_title()
    {
        Assert.Equal("Режущий инструмент", ToolingKinds.Title(ToolingKind.CuttingTool));
        Assert.Equal("Смазочно-охлаждающая жидкость", ToolingKinds.Title(ToolingKind.Coolant));
    }
}
