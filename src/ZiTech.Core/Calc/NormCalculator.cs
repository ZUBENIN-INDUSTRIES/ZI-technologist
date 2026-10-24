using ZiTech.Core.Model;

namespace ZiTech.Core.Calc;

/// <summary>Результат нормирования узла; <c>*Manual</c> — значение введено вручную (а не рассчитано).</summary>
public sealed record NormResult(
    double To, double Tv, double Ktv, double ServicePct, double RestPct,
    double Tsht, double Tpz, double BatchSize, double Tshtk)
{
    public bool ToManual { get; init; }
    public bool TvManual { get; init; }
    public bool TshtManual { get; init; }
    public bool TshtkManual { get; init; }
}

/// <summary>
/// Трудовое нормирование: Тшт = (То + Тв·Ктв)·(1 + (аобс + аотл)/100); Тшт.к = Тшт + Тпз/ОП.
/// То и Тв операции — суммы по переходам, если не введены; ручное значение важнее расчётного,
/// пусто или 0 возвращает расчёт.
/// </summary>
public static class NormCalculator
{
    /// <summary>Нормы операции (вся таблица).</summary>
    public static NormResult Compute(TechProcess p, Operation op)
    {
        var n = op.Norm;
        var steps = op.Children.OfType<Step>().Select(Compute).ToList();
        var toManual = IsSet(n.To);
        var tvManual = IsSet(n.Tv);
        var to = toManual ? n.To!.Value : steps.Sum(s => s.To);
        var tv = tvManual ? n.Tv!.Value : steps.Sum(s => s.Tv);
        var ktv = IsSet(n.Ktv) ? n.Ktv!.Value : 1;
        var service = n.ServicePct ?? op.Equipment.Select(e => e.ServiceAllowancePct).FirstOrDefault(v => v is not null) ?? 0;
        var rest = n.RestPct ?? 0;
        var tpz = n.Tpz ?? 0;
        var batch = IsSet(n.BatchSize) ? n.BatchSize!.Value : 1;

        var tshtManual = IsSet(n.TshtManual);
        var tsht = tshtManual ? n.TshtManual!.Value : (to + tv * ktv) * (1 + (service + rest) / 100);
        var tshtkManual = IsSet(n.TshtkManual);
        var tshtk = tshtkManual ? n.TshtkManual!.Value : tsht + tpz / batch;

        return new NormResult(to, tv, ktv, service, rest, tsht, tpz, batch, tshtk)
        {
            ToManual = toManual,
            TvManual = tvManual,
            TshtManual = tshtManual,
            TshtkManual = tshtkManual,
        };
    }

    /// <summary>
    /// Нормы перехода: только То и Тв. То — введённое, иначе рассчитанное на вкладке «Режимы».
    /// </summary>
    public static NormResult Compute(Step s)
    {
        var toManual = IsSet(s.Norm.To);
        var to = toManual ? s.Norm.To!.Value : CuttingCalculator.Get(s.Mode, ModeKeys.To) ?? 0;
        var tvManual = IsSet(s.Norm.Tv);
        var tv = tvManual ? s.Norm.Tv!.Value : 0;
        return new NormResult(to, tv, 1, 0, 0, 0, 0, 1, 0) { ToManual = toManual, TvManual = tvManual };
    }

    /// <summary>
    /// Итог по ТП: суммы То, Тв, Тшт и Тшт.к по операциям верхнего уровня.
    /// </summary>
    public static NormResult Total(TechProcess p)
    {
        var rows = p.Operations().Select(o => Compute(p, o)).ToList();
        return new NormResult(rows.Sum(r => r.To), rows.Sum(r => r.Tv), 1, 0, 0,
            rows.Sum(r => r.Tsht), rows.Sum(r => r.Tpz), 1, rows.Sum(r => r.Tshtk));
    }

    /// <summary>Значение введено: не null и не 0 (0 — «вернуть расчёт»).</summary>
    private static bool IsSet(double? v) => v is { } x && x != 0;
}
