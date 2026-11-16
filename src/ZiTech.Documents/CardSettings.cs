using System.Globalization;
using ZiTech.Core.Model;
using ZiTech.Core.Text;

namespace ZiTech.Documents;

/// <summary>Способ печати оснастки (опись §8.1).</summary>
public enum ToolingPrint
{
    /// <summary>Каждая единица оснастки — своя строка Т.</summary>
    MultiLine,
    /// <summary>Вся оснастка перехода — одной строкой Т (с переносом).</summary>
    SingleLine,
    /// <summary>По строке Т на каждый вид оснастки.</summary>
    GroupByKind,
    /// <summary>Виды оснастки с их кодами — одной строкой Т.</summary>
    GroupByKindSingleLine,
}

/// <summary>Что пишется в графе «Обозначение документа» строки А маршрутной карты.</summary>
public enum DocColumnContent { Iot, IotAndNorm }

/// <summary>
/// Параметры карты (опись §8.1) поверх <see cref="CardOptions.Values"/>: ключи — константы этого класса,
/// значения — строки (bool — «true»/«false», числа — инвариантная культура, перечисления — имя члена).
/// Нет ключа — значение по умолчанию.
/// </summary>
public sealed class CardSettings
{
    public const string EmptyRowsAfterOperationKey = "emptyRowsAfterOperation";
    public const string EmptyRowsAfterStepKey = "emptyRowsAfterStep";
    public const string PrintCommentsKey = "printComments";
    public const string PrintModesKey = "printModes";
    public const string PrintStepsKey = "printSteps";
    public const string OperationOnNewSheetKey = "operationOnNewSheet";
    public const string DimensionPrintKey = "dimensionPrint";
    public const string DocColumnKey = "docColumn";
    public const string ToolingDesignationKey = "toolingDesignation";
    public const string ToolingPrintKey = "toolingPrint";
    public const string MatchSheetsKey = "matchSheetsWithNeighbors";
    public const string TitleDocumentKindKey = "titleDocumentKind";
    public const string TitleNameKey = "titleName";
    public const string TitleExecutionKey = "titleExecution";
    public const string TitleActKey = "titleImplementationAct";
    public const string TitleConformityKey = "titleConformityMark";

    /// <summary>Пустых строк после операции.</summary>
    public int EmptyRowsAfterOperation { get; set; }
    /// <summary>Пустых строк после перехода.</summary>
    public int EmptyRowsAfterStep { get; set; }
    /// <summary>Печатать комментарии.</summary>
    public bool PrintComments { get; set; } = true;
    /// <summary>Печатать режимы обработки (строки Р).</summary>
    public bool PrintModes { get; set; } = true;
    /// <summary>МК: печатать переходы (строки О, Т, Р) под операцией. По умолчанию — только А/Б, как в образцах.</summary>
    public bool PrintSteps { get; set; }
    /// <summary>Начинать операцию на новом листе.</summary>
    public bool OperationOnNewSheet { get; set; }
    /// <summary>Печать размеров; null — как в настройках программы (<see cref="DocContext.Text"/>).</summary>
    public DimensionPrint? DimensionPrint { get; set; }
    /// <summary>МК: графа «Обозначение документа».</summary>
    public DocColumnContent DocColumn { get; set; } = DocColumnContent.Iot;
    /// <summary>Печатать условное обозначение оснастки (перед наименованием).</summary>
    public bool ToolingDesignation { get; set; } = true;
    public ToolingPrint ToolingPrint { get; set; } = ToolingPrint.MultiLine;
    /// <summary>«Подбирать листы по операциям с рядом стоящими» — хранится для совместимости, на раскладку не влияет.</summary>
    public bool MatchSheetsWithNeighbors { get; set; } = true;
    /// <summary>ТЛ: вид документа (§8.1): «Комплект документов» и т. п.</summary>
    public string TitleDocumentKind { get; set; } = "Комплект документов";
    /// <summary>ТЛ: наименование («на технологический процесс»).</summary>
    public string TitleName { get; set; } = "на технологический процесс";
    public string TitleExecution { get; set; } = "";
    public string TitleImplementationAct { get; set; } = "";
    public string TitleConformityMark { get; set; } = "";

    /// <summary>Прочитать параметры карты; нераспознанные значения — по умолчанию.</summary>
    public static CardSettings From(CardOptions? o)
    {
        var s = new CardSettings();
        var v = o?.Values ?? [];
        s.EmptyRowsAfterOperation = Int(v, EmptyRowsAfterOperationKey, 0);
        s.EmptyRowsAfterStep = Int(v, EmptyRowsAfterStepKey, 0);
        s.PrintComments = Bool(v, PrintCommentsKey, true);
        s.PrintModes = Bool(v, PrintModesKey, true);
        s.PrintSteps = Bool(v, PrintStepsKey, false);
        s.OperationOnNewSheet = Bool(v, OperationOnNewSheetKey, false);
        s.DimensionPrint = v.TryGetValue(DimensionPrintKey, out var dp) && Enum.TryParse<DimensionPrint>(dp, true, out var d) ? d : null;
        s.DocColumn = v.TryGetValue(DocColumnKey, out var dc) && Enum.TryParse<DocColumnContent>(dc, true, out var c) ? c : DocColumnContent.Iot;
        s.ToolingDesignation = Bool(v, ToolingDesignationKey, true);
        s.ToolingPrint = v.TryGetValue(ToolingPrintKey, out var tp) && Enum.TryParse<ToolingPrint>(tp, true, out var t) ? t : ToolingPrint.MultiLine;
        s.MatchSheetsWithNeighbors = Bool(v, MatchSheetsKey, true);
        s.TitleDocumentKind = Str(v, TitleDocumentKindKey, s.TitleDocumentKind);
        s.TitleName = Str(v, TitleNameKey, s.TitleName);
        s.TitleExecution = Str(v, TitleExecutionKey, "");
        s.TitleImplementationAct = Str(v, TitleActKey, "");
        s.TitleConformityMark = Str(v, TitleConformityKey, "");
        return s;
    }

    /// <summary>Записать параметры в <see cref="CardOptions.Values"/> (для редактора комплекта).</summary>
    public void WriteTo(CardOptions o)
    {
        var v = o.Values;
        v[EmptyRowsAfterOperationKey] = EmptyRowsAfterOperation.ToString(CultureInfo.InvariantCulture);
        v[EmptyRowsAfterStepKey] = EmptyRowsAfterStep.ToString(CultureInfo.InvariantCulture);
        v[PrintCommentsKey] = PrintComments ? "true" : "false";
        v[PrintModesKey] = PrintModes ? "true" : "false";
        v[PrintStepsKey] = PrintSteps ? "true" : "false";
        v[OperationOnNewSheetKey] = OperationOnNewSheet ? "true" : "false";
        if (DimensionPrint is { } d) v[DimensionPrintKey] = d.ToString(); else v.Remove(DimensionPrintKey);
        v[DocColumnKey] = DocColumn.ToString();
        v[ToolingDesignationKey] = ToolingDesignation ? "true" : "false";
        v[ToolingPrintKey] = ToolingPrint.ToString();
        v[MatchSheetsKey] = MatchSheetsWithNeighbors ? "true" : "false";
        v[TitleDocumentKindKey] = TitleDocumentKind;
        v[TitleNameKey] = TitleName;
        v[TitleExecutionKey] = TitleExecution;
        v[TitleActKey] = TitleImplementationAct;
        v[TitleConformityKey] = TitleConformityMark;
    }

    /// <summary>Параметры печати текста: режим размеров карты поверх общих настроек.</summary>
    public TextRenderOptions TextOptions(DocContext ctx) => new()
    {
        Mode = DimensionPrint ?? ctx.Text.Mode,
        AlwaysInBrackets = ctx.Text.AlwaysInBrackets,
        AsOnDrawing = ctx.Text.AsOnDrawing,
        StackedDeviations = ctx.Text.StackedDeviations,
    };

    private static int Int(Dictionary<string, string> v, string key, int def) =>
        v.TryGetValue(key, out var s) && int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var i) && i >= 0 ? Math.Min(i, 50) : def;

    private static bool Bool(Dictionary<string, string> v, string key, bool def) =>
        v.TryGetValue(key, out var s) && bool.TryParse(s, out var b) ? b : def;

    private static string Str(Dictionary<string, string> v, string key, string def) =>
        v.TryGetValue(key, out var s) && s != null ? s : def;
}
