namespace ZiTech.Core.Text;

/// <summary>
/// Допуски и посадки гладких соединений: ГОСТ 25346-2013 (ISO 286-1) — допуски IT1…IT18 и основные отклонения,
/// ГОСТ 25347-2013 (ISO 286-2) — поля допусков. Данные стандартов для номинальных размеров до 500 мм.
/// Значения — в мм; верхнее отклонение первым.
/// </summary>
public static class Tolerances
{
    /// <summary>Наибольший номинальный размер таблиц, мм.</summary>
    public const double MaxNominal = 500;

    /// <summary>Квалитеты IT1…IT18.</summary>
    public static IReadOnlyList<int> Grades { get; } = Enumerable.Range(1, 18).ToArray();

    /// <summary>Основные отклонения валов (a…zc).</summary>
    public static IReadOnlyList<string> ShaftDeviations { get; } =
        ["a", "b", "c", "cd", "d", "e", "ef", "f", "fg", "g", "h", "js", "j", "k", "m", "n", "p", "r", "s", "t", "u", "v", "x", "y", "z", "za", "zb", "zc"];

    /// <summary>Основные отклонения отверстий (A…ZC).</summary>
    public static IReadOnlyList<string> HoleDeviations { get; } = ShaftDeviations.Select(s => s.ToUpperInvariant()).ToArray();

    /// <summary>Основные отклонения в диалоге «Размер» по умолчанию (как в карточке Timeline: d e f g h js k n p r s).</summary>
    public static IReadOnlyList<string> CommonDeviations(bool hole) =>
        new[] { "d", "e", "f", "g", "h", "js", "k", "m", "n", "p", "r", "s" }.Select(d => hole ? d.ToUpperInvariant() : d).ToArray();

    // ── Интервалы размеров ──

    // Основные интервалы (для IT и большинства отклонений): «свыше … до … включительно».
    private static readonly double[] Main = [3, 6, 10, 18, 30, 50, 80, 120, 180, 250, 315, 400, 500];

    // Промежуточные интервалы (для a, b, c, r…zc).
    private static readonly double[] Fine =
        [3, 6, 10, 14, 18, 24, 30, 40, 50, 65, 80, 100, 120, 140, 160, 180, 200, 225, 250, 280, 315, 355, 400, 450, 500];

    private static int Index(double[] bounds, double nominal)
    {
        for (var i = 0; i < bounds.Length; i++)
            if (nominal <= bounds[i] + 1e-9) return i;
        return -1;
    }

    // ── Допуски IT, мкм (ГОСТ 25346-2013, табл. 1) ──

    private static readonly double[][] ItTable =
    [
        /* IT1  */ [0.8, 1, 1, 1.2, 1.5, 1.5, 2, 2.5, 3.5, 4.5, 6, 7, 8],
        /* IT2  */ [1.2, 1.5, 1.5, 2, 2.5, 2.5, 3, 4, 5, 7, 8, 9, 10],
        /* IT3  */ [2, 2.5, 2.5, 3, 4, 4, 5, 6, 8, 10, 12, 13, 15],
        /* IT4  */ [3, 4, 4, 5, 6, 7, 8, 10, 12, 14, 16, 18, 20],
        /* IT5  */ [4, 5, 6, 8, 9, 11, 13, 15, 18, 20, 23, 25, 27],
        /* IT6  */ [6, 8, 9, 11, 13, 16, 19, 22, 25, 29, 32, 36, 40],
        /* IT7  */ [10, 12, 15, 18, 21, 25, 30, 35, 40, 46, 52, 57, 63],
        /* IT8  */ [14, 18, 22, 27, 33, 39, 46, 54, 63, 72, 81, 89, 97],
        /* IT9  */ [25, 30, 36, 43, 52, 62, 74, 87, 100, 115, 130, 140, 155],
        /* IT10 */ [40, 48, 58, 70, 84, 100, 120, 140, 160, 185, 210, 230, 250],
        /* IT11 */ [60, 75, 90, 110, 130, 160, 190, 220, 250, 290, 320, 360, 400],
        /* IT12 */ [100, 120, 150, 180, 210, 250, 300, 350, 400, 460, 520, 570, 630],
        /* IT13 */ [140, 180, 220, 270, 330, 390, 460, 540, 630, 720, 810, 890, 970],
        /* IT14 */ [250, 300, 360, 430, 520, 620, 740, 870, 1000, 1150, 1300, 1400, 1550],
        /* IT15 */ [400, 480, 580, 700, 840, 1000, 1200, 1400, 1600, 1850, 2100, 2300, 2500],
        /* IT16 */ [600, 750, 900, 1100, 1300, 1600, 1900, 2200, 2500, 2900, 3200, 3600, 4000],
        /* IT17 */ [1000, 1200, 1500, 1800, 2100, 2500, 3000, 3500, 4000, 4600, 5200, 5700, 6300],
        /* IT18 */ [1400, 1800, 2200, 2700, 3300, 3900, 4600, 5400, 6300, 7200, 8100, 8900, 9700],
    ];

    /// <summary>Допуск ITn для номинального размера, мм.</summary>
    public static double It(double nominal, int grade)
    {
        if (grade is < 1 or > 18) throw new ArgumentOutOfRangeException(nameof(grade), "Квалитет — от 1 до 18.");
        var i = CheckedIndex(Main, nominal);
        return ItTable[grade - 1][i] / 1000.0;
    }

    private static double ItUm(int i, int grade) => ItTable[grade - 1][i];

    private static int CheckedIndex(double[] bounds, double nominal)
    {
        if (nominal <= 0 || nominal > MaxNominal + 1e-9)
            throw new ArgumentOutOfRangeException(nameof(nominal), $"Таблицы допусков — для размеров свыше 0 до {MaxNominal:0} мм.");
        return Index(bounds, nominal);
    }

    // ── Основные отклонения валов, мкм (ГОСТ 25346-2013, табл. 2) ──
    // es (верхнее) для a…h, ei (нижнее) для k…zc. NaN — отклонение для интервала не установлено.

    private const double X = double.NaN;

    // По основным интервалам (13 значений).
    private static readonly Dictionary<string, double[]> ShaftMain = new()
    {
        ["cd"] = [-34, -46, -56, X, X, X, X, X, X, X, X, X, X],
        ["d"] = [-20, -30, -40, -50, -65, -80, -100, -120, -145, -170, -190, -210, -230],
        ["e"] = [-14, -20, -25, -32, -40, -50, -60, -72, -85, -100, -110, -125, -135],
        ["ef"] = [-10, -14, -18, X, X, X, X, X, X, X, X, X, X],
        ["f"] = [-6, -10, -13, -16, -20, -25, -30, -36, -43, -50, -56, -62, -68],
        ["fg"] = [-4, -6, -8, X, X, X, X, X, X, X, X, X, X],
        ["g"] = [-2, -4, -5, -6, -7, -9, -10, -12, -14, -15, -17, -18, -20],
        ["h"] = [0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0],
        ["m"] = [2, 4, 6, 7, 8, 9, 11, 13, 15, 17, 20, 21, 23],
        ["n"] = [4, 8, 10, 12, 15, 17, 20, 23, 27, 31, 34, 37, 40],
        ["p"] = [6, 12, 15, 18, 22, 26, 32, 37, 43, 50, 56, 62, 68],
    };

    // k: ei для IT4…IT7 (для прочих квалитетов — 0).
    private static readonly double[] K47 = [0, 1, 1, 1, 2, 2, 2, 3, 3, 4, 4, 4, 5];

    // j: ei для IT5–IT6, IT7, IT8.
    private static readonly double[] J56 = [-2, -2, -2, -3, -4, -5, -7, -9, -11, -13, -16, -18, -20];
    private static readonly double[] J7 = [-4, -4, -5, -6, -8, -10, -12, -15, -18, -21, -26, -28, -32];
    private static readonly double[] J8 = [-6, X, X, X, X, X, X, X, X, X, X, X, X];

    // По промежуточным интервалам (25 значений: …3, 6, 10, 14, 18, 24, 30, 40, 50, 65, 80, 100, 120, 140, 160, 180, 200, 225, 250, 280, 315, 355, 400, 450, 500).
    private static readonly Dictionary<string, double[]> ShaftFine = new()
    {
        ["a"] = [-270, -270, -280, -290, -290, -300, -300, -310, -320, -340, -360, -380, -410, -460, -520, -580, -660, -740, -820, -920, -1050, -1200, -1350, -1500, -1650],
        ["b"] = [-140, -140, -150, -150, -150, -160, -160, -170, -180, -190, -200, -220, -240, -260, -280, -310, -340, -380, -420, -480, -540, -600, -680, -760, -840],
        ["c"] = [-60, -70, -80, -95, -95, -110, -110, -120, -130, -140, -150, -170, -180, -200, -210, -230, -240, -260, -280, -300, -330, -360, -400, -440, -480],
        ["r"] = [10, 15, 19, 23, 23, 28, 28, 34, 34, 41, 43, 51, 54, 63, 65, 68, 77, 80, 84, 94, 98, 108, 114, 126, 132],
        ["s"] = [14, 19, 23, 28, 28, 35, 35, 43, 43, 53, 59, 71, 79, 92, 100, 108, 122, 130, 140, 158, 170, 190, 208, 232, 252],
        ["t"] = [X, X, X, X, X, X, 41, 48, 54, 66, 75, 91, 104, 122, 134, 146, 166, 180, 196, 218, 240, 268, 294, 330, 360],
        ["u"] = [18, 23, 28, 33, 33, 41, 48, 60, 70, 87, 102, 124, 144, 170, 190, 210, 236, 258, 284, 315, 350, 390, 435, 490, 540],
        ["v"] = [X, X, X, X, 39, 47, 55, 68, 81, 102, 120, 146, 172, 202, 228, 252, 284, 310, 340, 385, 425, 475, 530, 595, 660],
        ["x"] = [20, 28, 34, 40, 45, 54, 64, 80, 97, 122, 146, 178, 210, 248, 280, 310, 350, 385, 425, 475, 525, 590, 660, 740, 820],
        ["y"] = [X, X, X, X, X, 63, 75, 94, 114, 144, 174, 214, 254, 300, 340, 380, 425, 470, 520, 580, 650, 730, 820, 920, 1000],
        ["z"] = [26, 35, 42, 50, 60, 73, 88, 112, 136, 172, 210, 258, 310, 365, 415, 465, 520, 575, 640, 710, 790, 900, 1000, 1100, 1250],
        ["za"] = [32, 42, 52, 64, 77, 98, 118, 148, 180, 226, 274, 335, 400, 470, 535, 600, 670, 740, 820, 920, 1000, 1150, 1300, 1450, 1600],
        ["zb"] = [40, 50, 67, 90, 108, 136, 160, 200, 242, 300, 360, 445, 525, 620, 700, 780, 880, 960, 1050, 1200, 1300, 1500, 1650, 1850, 2100],
        ["zc"] = [60, 80, 97, 130, 150, 188, 218, 274, 325, 405, 480, 585, 690, 800, 900, 1000, 1150, 1250, 1350, 1550, 1700, 1900, 2100, 2400, 2600],
    };

    // ── Отверстия: J и Δ ──

    // J: ES для IT6, IT7, IT8.
    private static readonly double[] HoleJ6 = [2, 5, 5, 6, 8, 10, 13, 16, 18, 22, 25, 29, 33];
    private static readonly double[] HoleJ7 = [4, 6, 8, 10, 12, 14, 18, 22, 26, 30, 36, 39, 43];
    private static readonly double[] HoleJ8 = [6, 10, 12, 15, 20, 24, 28, 34, 41, 47, 55, 60, 66];

    // Δ для IT3…IT8 по основным интервалам.
    private static readonly double[][] Delta =
    [
        [0, 0, 0, 0, 0, 0],
        [1, 1.5, 1, 3, 4, 6],
        [1, 1.5, 2, 3, 6, 7],
        [1, 2, 3, 3, 7, 9],
        [1.5, 2, 3, 4, 8, 12],
        [1.5, 3, 4, 5, 9, 14],
        [2, 3, 5, 6, 11, 16],
        [2, 4, 5, 7, 13, 19],
        [3, 4, 6, 7, 15, 23],
        [3, 4, 6, 9, 17, 26],
        [4, 4, 7, 9, 20, 29],
        [4, 5, 7, 11, 21, 32],
        [5, 5, 7, 13, 23, 34],
    ];

    private static double DeltaUm(int i, int grade) => grade is >= 3 and <= 8 ? Delta[i][grade - 3] : 0;

    /// <summary>
    /// Предельные отклонения поля допуска, мм: <c>Get(20, "js", 6, false)</c> → (+0.0065, −0.0065).
    /// Регистр отклонения не важен — поверхность задаёт <paramref name="hole"/>.
    /// </summary>
    /// <exception cref="ArgumentException">Поле для этого размера не установлено стандартом.</exception>
    public static (double upper, double lower) Get(double nominal, string deviation, int grade, bool hole)
    {
        if (!TryGet(nominal, deviation, grade, hole, out var limits))
            throw new ArgumentException($"Поле допуска {(hole ? deviation.ToUpperInvariant() : deviation.ToLowerInvariant())}{grade} для размера {InlineObject.Num(nominal)} мм не установлено ГОСТ 25346.");
        return limits;
    }

    /// <summary>То же без исключения: false, если поле не установлено (размер вне 0…500 мм, нет отклонения для интервала).</summary>
    public static bool TryGet(double nominal, string deviation, int grade, bool hole, out (double upper, double lower) limits)
    {
        limits = default;
        if (nominal <= 0 || nominal > MaxNominal + 1e-9 || grade is < 1 or > 18 || string.IsNullOrWhiteSpace(deviation)) return false;
        var dev = deviation.Trim().ToLowerInvariant();
        if (!ShaftDeviations.Contains(dev)) return false;
        var im = Index(Main, nominal);
        var it = ItUm(im, grade);
        double up, low;
        if (!hole)
        {
            if (!ShaftFundamental(dev, nominal, im, grade, it, out up, out low)) return false;
        }
        else if (!HoleFundamental(dev, nominal, im, grade, it, out up, out low)) return false;
        limits = (Math.Round(up / 1000.0, 6) + 0.0, Math.Round(low / 1000.0, 6) + 0.0);   // + 0.0 — без «−0» у H, h
        return true;
    }

    /// <summary>js/JS: ±IT/2; для IT7…IT11 нечётное значение IT в мкм округляется до меньшего чётного.</summary>
    private static double HalfIt(double it, int grade)
    {
        if (grade is >= 7 and <= 11 && Math.Abs(it % 2 - 1) < 1e-9) it -= 1;
        return it / 2;
    }

    private static bool ShaftFundamental(string dev, double nominal, int im, int grade, double it, out double up, out double low)
    {
        up = low = 0;
        if (dev == "js")
        {
            up = HalfIt(it, grade);
            low = -up;
            return true;
        }
        if (dev == "j")
        {
            var t = grade switch { 5 or 6 => J56, 7 => J7, 8 => J8, _ => null };
            if (t is null || double.IsNaN(t[im])) return false;
            low = t[im];
            up = low + it;
            return true;
        }
        if (dev == "k")
        {
            low = grade is >= 4 and <= 7 ? K47[im] : 0;
            up = low + it;
            return true;
        }
        double fd;
        if (ShaftMain.TryGetValue(dev, out var main)) fd = main[im];
        else if (ShaftFine.TryGetValue(dev, out var fine)) fd = fine[Index(Fine, nominal)];
        else return false;
        if (double.IsNaN(fd)) return false;
        // a…h — верхнее отклонение es, остальные — нижнее ei.
        if (string.CompareOrdinal(dev, "h") <= 0 && dev is not ("j" or "js" or "k" or "m" or "n" or "p"))
        {
            up = fd;
            low = fd - it;
        }
        else
        {
            low = fd;
            up = fd + it;
        }
        return true;
    }

    private static bool HoleFundamental(string dev, double nominal, int im, int grade, double it, out double up, out double low)
    {
        up = low = 0;
        if (dev == "js")
        {
            up = HalfIt(it, grade);
            low = -up;
            return true;
        }
        if (dev == "j")
        {
            var t = grade switch { 6 => HoleJ6, 7 => HoleJ7, 8 => HoleJ8, _ => null };
            if (t is null) return false;
            up = t[im];
            low = up - it;
            return true;
        }
        var delta = DeltaUm(im, grade);
        double es;
        switch (dev)
        {
            case "k":
                // K: до IT8 включительно ES = −k + Δ; свыше IT8 — 0.
                es = grade <= 8 ? -K47[im] + delta : 0;
                if (im == 0) es = 0;
                break;
            case "m":
                es = grade <= 8 ? -ShaftMain["m"][im] + delta : -ShaftMain["m"][im];
                if (im == 0) es = -2;
                if (grade == 6 && im == 10) es = -9;   // M6 свыше 250 до 315 — особое значение стандарта
                break;
            case "n":
                es = grade <= 8 ? -ShaftMain["n"][im] + delta : 0;
                if (im == 0) es = -4;
                break;
            default:
                // A…H — нижнее отклонение EI = −es вала.
                if (string.CompareOrdinal(dev, "h") <= 0 && dev != "j")
                {
                    if (!ShaftFundamental(dev, nominal, im, grade, it, out var sUp, out _)) return false;
                    low = -sUp;
                    up = low + it;
                    return true;
                }
                // P…ZC: ES = −ei вала (+Δ до IT7 включительно).
                if (!ShaftFundamental(dev, nominal, im, grade, it, out _, out var sLow)) return false;
                es = -sLow + (grade <= 7 ? delta : 0);
                break;
        }
        up = es;
        low = es - it;
        return true;
    }

    // ── Подбор полей ──

    private static readonly (string, int)[] PreferredShafts =
        [("g", 6), ("h", 6), ("js", 6), ("k", 6), ("n", 6), ("p", 6), ("r", 6), ("s", 6), ("f", 7), ("h", 7), ("e", 8), ("h", 8), ("d", 9), ("h", 9), ("d", 11), ("h", 11)];

    private static readonly (string, int)[] PreferredHoles =
        [("H", 7), ("JS", 7), ("K", 7), ("N", 7), ("P", 7), ("F", 8), ("H", 8), ("E", 9), ("H", 9), ("H", 11)];

    /// <summary>Предпочтительные поля допусков ГОСТ 25347 (выделены в стандарте).</summary>
    public static IReadOnlyList<(string deviation, int grade)> Preferred(bool hole) => hole ? PreferredHoles : PreferredShafts;

    /// <summary>Основные поля (отклонения d…s, квалитеты 5…12) без предпочтительных.</summary>
    public static IReadOnlyList<(string deviation, int grade)> Basic(bool hole) =>
        (from d in CommonDeviations(hole) from g in Enumerable.Range(5, 8) select (d, g))
        .Where(f => !Preferred(hole).Contains(f)).ToList();

    /// <summary>Поля допусков, у которых для размера <paramref name="nominal"/> такие предельные отклонения (мм).</summary>
    public static IReadOnlyList<(string deviation, int grade)> Match(double nominal, double upper, double lower, bool hole)
    {
        var list = new List<(string, int)>();
        foreach (var d in hole ? HoleDeviations : ShaftDeviations)
            foreach (var g in Grades)
                if (TryGet(nominal, d, g, hole, out var l) && Math.Abs(l.upper - upper) < 1e-6 && Math.Abs(l.lower - lower) < 1e-6)
                    list.Add((d, g));
        return list;
    }
}
