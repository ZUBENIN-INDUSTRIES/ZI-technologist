using ZiTech.Core.Model;

namespace ZiTech.Catalogs;

/// <summary>Совет «после этой операции обычно следует»: название и код предлагаемой операции, почему.</summary>
public sealed record NextOperationHint(string Name, string? Code, string Why);

/// <summary>Совет по ТП: после операции <paramref name="AfterOperationId"/>; <paramref name="Key"/> — для «Не советовать».</summary>
public sealed record ProcessAdvice(Guid AfterOperationId, string Key, NextOperationHint Hint);

/// <summary>Советник по правилам <see cref="CatalogKind.NextOperation"/> стандартного слоя.</summary>
public interface INextOperationAdvisor
{
    /// <summary>Что обычно идёт после операции (по её названию), в порядке правил, без повторов.</summary>
    IReadOnlyList<NextOperationHint> After(Operation op);

    /// <summary>Советы по всему ТП, кроме выполненных (предлагаемая операция уже стоит дальше) и скрытых в <see cref="TechProcess.DismissedAdvice"/>.</summary>
    IReadOnlyList<ProcessAdvice> Review(TechProcess process);
}

/// <summary>
/// Правила — записи <see cref="CatalogKind.NextOperation"/>: поле <c>After</c> — названия или корни через «;»
/// (совпадение с началом названия операции или её слова), <c>Suggest</c> — альтернативы через «;», <c>SuggestCode</c> — их коды
/// через «;» в том же порядке, <c>Why</c> — почему. Правило выполнено, если после операции стоит любая из альтернатив.
/// </summary>
public sealed class NextOperationAdvisor : INextOperationAdvisor
{
    private readonly Lazy<IReadOnlyList<Rule>> _rules;

    public NextOperationAdvisor(IStandardCatalog standard) =>
        _rules = new Lazy<IReadOnlyList<Rule>>(() => LoadRules(standard), LazyThreadSafetyMode.ExecutionAndPublication);

    /// <summary>Правило: корни «после» и альтернативы (любая из них выполняет правило).</summary>
    private sealed record Rule(string[] After, IReadOnlyList<NextOperationHint> Alternatives);

    private static string[] SplitList(string? s) =>
        (s ?? "").Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

    private static IReadOnlyList<Rule> LoadRules(IStandardCatalog standard) =>
        standard.Search(CatalogKind.NextOperation, "", int.MaxValue)
            .Select(i =>
            {
                var names = SplitList(i.Fields.GetValueOrDefault("Suggest"));
                var codes = (i.Fields.GetValueOrDefault("SuggestCode") ?? "").Split(';').Select(c => c.Trim()).ToArray();
                var why = (i.Fields.GetValueOrDefault("Why") ?? "").Trim();
                var alts = names.Select((n, k) => new NextOperationHint(n, k < codes.Length && codes[k].Length > 0 ? codes[k] : null, why)).ToList();
                return new Rule(SplitList(i.Fields.GetValueOrDefault("After")), alts);
            })
            .Where(r => r.After.Length > 0 && r.Alternatives.Count > 0)
            .ToList();

    /// <summary>Правила, подходящие к операции (по корням <c>After</c>).</summary>
    private IEnumerable<Rule> RulesFor(Operation op) =>
        string.IsNullOrWhiteSpace(op.Name) ? []
            : _rules.Value.Where(r => r.After.Any(root => CatalogText.Rank(root, null, op.Name) is 0 or 1));

    public IReadOnlyList<NextOperationHint> After(Operation op)
    {
        var seen = new HashSet<string>(CatalogText.Comparer);
        var list = new List<NextOperationHint>();
        foreach (var r in RulesFor(op))
            foreach (var h in r.Alternatives)
                if (!IsSame(op, h) && seen.Add(h.Name)) list.Add(h); // не советовать операцию самой себе
        return list;
    }

    public IReadOnlyList<ProcessAdvice> Review(TechProcess process)
    {
        var ops = process.Operations().ToList();
        var dismissed = new HashSet<string>(process.DismissedAdvice ?? [], StringComparer.Ordinal);
        var result = new List<ProcessAdvice>();
        for (var i = 0; i < ops.Count; i++)
        {
            var later = ops.Skip(i + 1).ToList();
            var seen = new HashSet<string>(CatalogText.Comparer);
            foreach (var r in RulesFor(ops[i]))
            {
                var alts = r.Alternatives.Where(h => !IsSame(ops[i], h)).ToList();
                if (alts.Count == 0) continue;
                // правило выполнено, если дальше стоит любая из альтернатив
                if (later.Any(o => alts.Any(h => IsSame(o, h)))) continue;
                foreach (var h in alts)
                {
                    var key = $"{ops[i].Id}:{h.Name}";
                    if (dismissed.Contains(key) || !seen.Add(h.Name)) continue;
                    result.Add(new ProcessAdvice(ops[i].Id, key, h));
                }
            }
        }
        return result;
    }

    /// <summary>Операция — это предлагаемая: тот же код или название начинается с предлагаемого.</summary>
    private static bool IsSame(Operation o, NextOperationHint h) =>
        (!string.IsNullOrWhiteSpace(h.Code) && CatalogText.Comparer.Equals(o.Code.Trim(), h.Code)) ||
        CatalogText.Normalize(o.Name).StartsWith(CatalogText.Normalize(h.Name), StringComparison.Ordinal);
}
