using ZiTech.Core.Editing;
using ZiTech.Core.Model;

namespace ZiTech.Tests.Core;

public class NumberingTests
{
    [Fact]
    public void Operations_5_5_padded_to_3_digits_steps_from_1_in_each_operation()
    {
        var p = TechProcess.CreateNew();
        var op1 = new Operation { Children = { new Step(), new Comment(), new Step() } };
        var op2 = new Operation { Children = { new Step() } };
        p.Children.AddRange([new TechInstruction(), op1, new Comment(), op2]);

        Numbering.Apply(p);

        Assert.Equal("005", op1.Number);
        Assert.Equal("010", op2.Number);
        Assert.Equal(["1", "2"], op1.Children.OfType<Step>().Select(s => s.Number));
        Assert.Equal("1", ((Step)op2.Children[0]).Number);
    }

    [Fact]
    public void Manual_numbers_and_disabled_numbering_are_kept()
    {
        var p = TechProcess.CreateNew();
        var op1 = new Operation { Number = "020/1", ManualNumber = true, Children = { new Step { Number = "1а", ManualNumber = true }, new Step() } };
        var op2 = new Operation();
        p.Children.AddRange([op1, op2]);
        p.Numbering.Op.Pad = false;

        Numbering.Apply(p);
        Assert.Equal("020/1", op1.Number);
        Assert.Equal("10", op2.Number);           // позиция считается, ручной номер её занимает
        Assert.Equal(["1а", "2"], op1.Children.OfType<Step>().Select(s => s.Number));

        p.Numbering.Op.Enabled = false;
        op2.Number = "777";
        Numbering.Apply(p);
        Assert.Equal("777", op2.Number);
    }
}
