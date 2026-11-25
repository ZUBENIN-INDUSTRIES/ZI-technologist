using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using ZiTech.Catalogs;
using ZiTech.Core.Calc;
using ZiTech.Core.Model;
using ZiTech.Core.Ops;
using ZiTech.Core.Validation;
using ZiTech.Core.Workflow;
using ZiTech.Kompas;
using ZiTech.Storage;
using ZiTech.Tools.ZitAgent;

// Помощник агента: собрать .zit из JSON, проверить ТП правилами программы, найти коды в стандартных справочниках.
// Гайд по использованию — .claude/skills/zi-technologist/SKILL.md.

Console.OutputEncoding = Encoding.UTF8;

return args.Length == 0 ? Usage() : args[0] switch
{
    "pack" when args.Length >= 3 => Pack(args[1], args[2], args.Contains("--recalc"), args.Contains("--renumber")),
    "check" when args.Length >= 2 => Check(args[1]),
    "unpack" when args.Length >= 2 => Unpack(args[1]),
    "find" when args.Length >= 3 => Find(args[1], string.Join(' ', args.Skip(2).TakeWhile(a => a != "--limit")), Limit(args)),
    "modes" => Modes(),
    "kompas-dims" when args.Length >= 2 => KompasDims(args[1], args.Contains("--json")),
    _ => Usage(),
};

static int Usage()
{
    Console.WriteLine("""
        zitagent pack <тп.json> <out.zit> [--recalc] [--renumber]  собрать .zit из JSON (+ пересчёт режимов/норм, перенумерация)
        zitagent check <файл.zit|тп.json>                            замечания проверки и подсказочный маршрут
        zitagent unpack <файл.zit>                                   process.json готового ТП в stdout
        zitagent find <вид> <текст> [--limit N]                      поиск в стандартных справочниках
            вид: Operation Profession Equipment Fixture CuttingTool AuxTool MeasuringTool Material Coolant StepTemplate Blank
        zitagent modes                                               виды режимов и их параметры
        zitagent kompas-dims <чертёж.cdw> [--json]                   размеры чертежа КОМПАС: objectId для ссылки в тексте перехода
        """);
    return 2;
}

static int Limit(string[] args)
{
    var i = Array.IndexOf(args, "--limit");
    return i >= 0 && i + 1 < args.Length && int.TryParse(args[i + 1], out var n) ? n : 10;
}

// JSON агента: либо обёртка {"format":"zit","version":1,"process":{…}}, либо сам объект process (AgentJson).
static TechProcess Load(string path) =>
    path.EndsWith(".json", StringComparison.OrdinalIgnoreCase) ? AgentJson.Read(path).Process : ZitFile.Load(path, out _);

static int Pack(string input, string output, bool recalc, bool renumber)
{
    AgentInput agent;
    try { agent = AgentJson.Read(input); }
    catch (Exception ex) when (ex is JsonException or InvalidDataException or NotSupportedException or InvalidOperationException)
    {
        Console.WriteLine($"ОШИБКА JSON: {ex.Message}");
        return 1;
    }
    var p = agent.Process;
    if (renumber) NumberingOps.Renumber().Do(p);      // до КОМПАС — в выводе места размеров с номерами
    var assets = new ZitAssets();
    KompasBridge? bridge = null;
    try
    {
        var errors = AgentKompas.ResolveAsync(agent, assets, () => bridge = new KompasBridge(), Console.WriteLine).GetAwaiter().GetResult();
        if (errors.Count > 0)
        {
            foreach (var e in errors) Console.WriteLine($"ОШИБКА: {e}");
            Console.WriteLine("файл не сохранён");
            return 1;
        }
    }
    finally { bridge?.Dispose(); }
    if (recalc)
    {
        var (command, skipped, warnings) = CalcOps.RecalculateAll(p);
        command?.Do(p);
        foreach (var s in skipped) Console.WriteLine($"пересчёт пропущен: {s}");
        foreach (var w in warnings) Console.WriteLine($"паспорт станка: {w}");
    }
    ZitFile.Save(output, p, assets);
    Console.WriteLine($"сохранено: {Path.GetFullPath(output)}");
    return Report(ZitFile.Load(output, out _));
}

static int Check(string path)
{
    try { return Report(Load(path)); }
    catch (Exception ex) when (ex is JsonException or InvalidDataException or IOException)
    {
        Console.WriteLine($"ОШИБКА: {ex.Message}");
        return 1;
    }
}

static int Report(TechProcess p)
{
    var ops = p.Operations().ToList();
    Console.WriteLine($"ТП «{p.Info.DocumentDesignation}» — {p.Info.ProductName} {p.Info.ProductDesignation}; операций {ops.Count}, переходов {ops.Sum(o => o.Children.OfType<Step>().Count())}");

    var issues = ProcessValidator.Validate(p);
    Console.WriteLine($"\nПроверка ТП: {issues.Count}");
    var names = p.AllNodes().ToDictionary(n => n.Id, Describe);
    foreach (var i in issues)
        Console.WriteLine($"  [{Severity(i.Severity)}] {i.Message}{(i.TargetId is { } id && names.TryGetValue(id, out var at) ? $" — {at}" : "")}");

    var state = WorkflowGuide.Evaluate(p);
    Console.WriteLine("\nПодсказочный маршрут:");
    foreach (var s in state.Steps)
        Console.WriteLine($"  {Mark(s.Status)} {s.Title}{(s.Why is { Length: > 0 } why && s.Status != WorkflowStatus.Done ? $" — {why}" : "")}");
    Console.WriteLine(state.Current < 0 ? "\nВсе шаги готовы." : $"\nСейчас: {state.Now}");
    return issues.Any(i => i.Severity == IssueSeverity.Error) ? 1 : 0;
}

static string Describe(ProcessNode n) => n switch
{
    Operation o => $"операция {o.Number} {o.Name}",
    Step s => $"переход {s.Number}",
    _ => n.GetType().Name,
};

static string Severity(IssueSeverity s) => s switch
{
    IssueSeverity.Error => "ошибка",
    IssueSeverity.Warning => "неполно",
    _ => "инфо",
};

static string Mark(WorkflowStatus s) => s switch
{
    WorkflowStatus.Done => "[готово]  ",
    WorkflowStatus.Incomplete => "[неполно] ",
    _ => "[не начато]",
};

static int Unpack(string path)
{
    using var zip = ZipFile.OpenRead(path);
    var entry = zip.GetEntry("process.json");
    if (entry is null) { Console.WriteLine("ОШИБКА: в архиве нет process.json — это не .zit"); return 1; }
    using var reader = new StreamReader(entry.Open(), Encoding.UTF8);
    Console.WriteLine(reader.ReadToEnd());
    return 0;
}

static int Find(string kindName, string text, int limit)
{
    if (!Enum.TryParse<CatalogKind>(kindName, true, out var kind))
    {
        Console.WriteLine($"ОШИБКА: неизвестный вид «{kindName}». Виды: {string.Join(", ", Enum.GetNames<CatalogKind>())}");
        return 2;
    }
    var catalog = new EmbeddedStandardCatalog();
    var items = catalog.Search(kind, text, limit);
    if (items.Count == 0) { Console.WriteLine("ничего не найдено"); return 1; }
    foreach (var item in items)
    {
        var fields = item.Fields.Where(f => f.Value.Length > 0).Select(f => $"{f.Key}={f.Value}");
        Console.WriteLine($"{item.Code,-10} {item.Name}{(item.Fields.Count > 0 ? "  | " + string.Join("; ", fields) : "")}");
    }
    return 0;
}

static int KompasDims(string cdwPath, bool json)
{
    var path = Path.GetFullPath(cdwPath);
    if (!File.Exists(path)) { Console.WriteLine($"ОШИБКА: нет файла {path}"); return 1; }
    using var bridge = new KompasBridge();
    if (AgentKompas.ConnectAsync(bridge).GetAwaiter().GetResult() is { } error) { Console.WriteLine($"ОШИБКА: {error}"); return 1; }
    var snap = bridge.ReadDrawingAsync(path, false).GetAwaiter().GetResult();
    if (snap is null) { Console.WriteLine($"ОШИБКА: чертёж не прочитан: {bridge.LastError ?? "КОМПАС не ответил"}"); return 1; }
    var rows = AgentKompas.Rows(snap);
    if (json)
    {
        Console.WriteLine(JsonSerializer.Serialize(new { cdw = path, dimensions = rows }, AgentKompas.Json));
        return 0;
    }
    Console.WriteLine($"{path}: размеров {rows.Count}");
    Console.WriteLine($"{"objectId",-12} {"вид",4} {"тип",-10} {"ссылка",-7} текст");
    foreach (var r in rows)
        Console.WriteLine($"{r.ObjectId,-12} {r.View,4} {r.Kind,-10} {(r.CanLink ? "да" : "нет"),-7} {r.Text}");
    Console.WriteLine();
    Console.WriteLine($"В тексте перехода: {{ \"$type\": \"dimension\", \"cdw\": {JsonSerializer.Serialize(path, AgentKompas.Json)}, \"objectId\": <objectId> }}");
    return 0;
}

static int Modes()
{
    foreach (var m in ModeKinds.All)
        Console.WriteLine($"{m.Id,-12} {m.Title}{(m.IsCutting ? " (резание)" : "")}: {string.Join(", ", ModeKinds.Parameters(m.Id))}");
    return 0;
}
