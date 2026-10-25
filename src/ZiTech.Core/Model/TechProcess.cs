using ZiTech.Core.Editing;

namespace ZiTech.Core.Model;

/// <summary>
/// Технологический процесс — корень модели. Порядок <see cref="Children"/> = порядок в ТП и в картах.
/// Все изменения из UI — только через <see cref="EditHistory.Execute"/>.
/// </summary>
public sealed class TechProcess
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public ProcessInfo Info { get; set; } = new();
    public SourceData Source { get; set; } = new();
    /// <summary>Узлы верхнего уровня: <see cref="TechInstruction"/>, <see cref="Operation"/>, <see cref="Comment"/>.</summary>
    public List<ProcessNode> Children { get; set; } = [];
    public CardSet Cards { get; set; } = new();
    public ApprovalSheet Approvals { get; set; } = new();
    public NumberingSettings Numbering { get; set; } = new();
    /// <summary>
    /// Скрытые пользователем советы «после операции обычно следует…» — ключи <c>ProcessAdvice.Key</c>
    /// («&lt;Id операции&gt;:&lt;название совета&gt;»). Старые .zit без поля — пустой список.
    /// </summary>
    public List<string> DismissedAdvice { get; set; } = [];

    /// <summary>Обозначение ТД для нового ТП (подпись корня и вкладки).</summary>
    public const string NewDesignation = "Новая технология";

    /// <summary>
    /// Новый ТП: обозначение ТД «Новая технология», комплект карт по умолчанию
    /// (<see cref="CardSet.CreateDefault"/>) и лист согласования с пятью ролями (<see cref="ApprovalSheet.CreateDefault"/>).
    /// </summary>
    public static TechProcess CreateNew() => new()
    {
        Info = new ProcessInfo { DocumentDesignation = NewDesignation },
        Cards = CardSet.CreateDefault(),
        Approvals = ApprovalSheet.CreateDefault(),
    };

    /// <summary>Все узлы дерева в порядке обхода (сначала родитель, потом дети).</summary>
    public IEnumerable<ProcessNode> AllNodes() => Walk(Children);

    private static IEnumerable<ProcessNode> Walk(IEnumerable<ProcessNode> nodes)
    {
        foreach (var n in nodes)
        {
            yield return n;
            foreach (var c in Walk(n.GetChildren()))
                yield return c;
        }
    }

    /// <summary>Операции ТП в порядке следования.</summary>
    public IEnumerable<Operation> Operations() => Children.OfType<Operation>();

    /// <summary>
    /// Список, в котором лежит узел с данным Id (<see cref="Children"/> ТП, операции или перехода), и индекс в нём;
    /// null — узла нет. <c>Parent</c> — владелец списка: <see cref="TechProcess"/> или <see cref="ProcessNode"/>.
    /// </summary>
    public (object Parent, List<ProcessNode> List, int Index)? Locate(Guid nodeId)
    {
        var i = Children.FindIndex(n => n.Id == nodeId);
        if (i >= 0) return (this, Children, i);
        foreach (var n in AllNodes())
        {
            var list = n.GetChildren();
            var j = list.FindIndex(c => c.Id == nodeId);
            if (j >= 0) return (n, list, j);
        }
        return null;
    }

    /// <summary>Узел по Id или null.</summary>
    public ProcessNode? Find(Guid nodeId) => AllNodes().FirstOrDefault(n => n.Id == nodeId);
}

/// <summary>«Информация о ТП».</summary>
public sealed class ProcessInfo
{
    public string ProductDesignation { get; set; } = "";
    public string ProductName { get; set; } = "";
    /// <summary>Обозначение технологической документации — подпись корня дерева и вкладки документа.</summary>
    public string DocumentDesignation { get; set; } = "";
    public string Organization { get; set; } = "";
    public string Note { get; set; } = "";
    /// <summary>Литеры — ровно три ячейки.</summary>
    public string[] Letters { get; set; } = ["", "", ""];
}
