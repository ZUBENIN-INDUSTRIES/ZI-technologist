using System.Globalization;
using ZiTech.Core.Model;

namespace ZiTech.Core.Editing;

/// <summary>
/// Автонумерация по <see cref="TechProcess.Numbering"/>: операции 5/5 с дополнением нулями до 3 знаков,
/// переходы 1/1 внутри своей операции. Узлы с ручным номером (<c>ManualNumber</c>) не трогаются,
/// но место в счёте занимают. Выключенная нумерация оставляет номера как есть.
/// </summary>
public static class Numbering
{
    public static void Apply(TechProcess p) => Apply(p, p.Numbering);

    /// <summary>Пронумеровать по заданным настройкам (например, «Перенумеровать» при выключенной автонумерации).</summary>
    public static void Apply(TechProcess p, NumberingSettings s)
    {
        var opIndex = 0;
        foreach (var op in p.Operations())
        {
            if (s.Op.Enabled && !op.ManualNumber)
                op.Number = FormatOp(s.Op.Start + opIndex * s.Op.Step, s.Op);
            opIndex++;

            if (!s.Step.Enabled) continue;
            var stepIndex = 0;
            foreach (var step in op.Children.OfType<Step>())
            {
                if (!step.ManualNumber)
                    step.Number = (s.Step.Start + stepIndex * s.Step.Step).ToString(CultureInfo.InvariantCulture);
                stepIndex++;
            }
        }
    }

    private static string FormatOp(int n, OperationNumbering o)
    {
        var s = n.ToString(CultureInfo.InvariantCulture);
        return o.Pad && o.Digits > 0 ? s.PadLeft(o.Digits, '0') : s;
    }
}
