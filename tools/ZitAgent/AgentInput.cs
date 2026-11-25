using System.Text.Json;
using System.Text.Json.Nodes;
using ZiTech.Core.Model;
using ZiTech.Storage;

namespace ZiTech.Tools.ZitAgent;

/// <summary>Эскиз, который <c>pack</c> должен снять с чертежа КОМПАС (<see cref="IsCdw"/>) или взять готовой картинкой.</summary>
/// <param name="Operation">Операция эскиза.</param>
/// <param name="Sketch">Эскиз в модели; картинку и <see cref="Sketch.Source"/> заполняет <c>pack</c>.</param>
/// <param name="Path">Полный путь к .cdw или к файлу картинки.</param>
/// <param name="NoFrame">Без рамки и основной надписи (только .cdw).</param>
public sealed record PendingSketch(Operation Operation, Sketch Sketch, string Path, bool NoFrame, bool IsCdw);

/// <summary>JSON агента, разобранный в модель, и что из него нужно добрать с диска и из КОМПАС.</summary>
public sealed record AgentInput(TechProcess Process, IReadOnlyList<PendingSketch> Sketches)
{
    /// <summary>Размеры-ссылки, которые агент только назвал (чертёж + Id), без значений с чертежа.</summary>
    public IEnumerable<ZiTech.Core.Drawings.LinkedDimension> PendingLinks =>
        ZiTech.Core.Drawings.DimensionSync.FindLinks(Process).Where(l => l.Dimension.Link!.CheckedAtUtc is null);

    /// <summary>Нужен ли КОМПАС: есть эскиз из .cdw или неразрешённая ссылка на размер.</summary>
    public bool NeedsKompas => Sketches.Any(s => s.IsCdw) || PendingLinks.Any();
}

/// <summary>
/// Чтение JSON агента. Сверх формата <c>process.json</c> понимает короткие поля (<c>format.md</c>, «Чертёж КОМПАС»):
/// эскиз <c>{"cdw": "вал.cdw", "noFrame": true}</c> или <c>{"file": "эскиз.png"}</c> и размер-ссылку
/// <c>{"$type": "dimension", "cdw": "вал.cdw", "objectId": 123}</c>. Относительные пути — от папки JSON.
/// </summary>
public static class AgentJson
{
    public static AgentInput Read(string path) =>
        Parse(File.ReadAllText(path), Path.GetDirectoryName(Path.GetFullPath(path)) ?? "");

    public static AgentInput Parse(string json, string baseDir)
    {
        var root = JsonNode.Parse(json) ?? throw new InvalidDataException("пустой JSON");
        var node = root["process"] ?? root;
        var sketches = new Dictionary<Guid, (string Path, bool NoFrame, bool IsCdw)>();
        Walk(node, baseDir, sketches);

        var p = node.Deserialize<TechProcess>(ZitFile.JsonOptions) ?? throw new InvalidDataException("не удалось прочитать process");
        // Чего агент не задал — как у нового ТП в программе.
        if (p.Cards.Cards.Count == 0) p.Cards = CardSet.CreateDefault();
        if (p.Approvals.Default.Count == 0) p.Approvals = ApprovalSheet.CreateDefault();

        var pending = new List<PendingSketch>();
        foreach (var op in p.Operations())
            for (var i = 0; i < op.Sketches.Count; i++)
            {
                var s = op.Sketches[i];
                if (!sketches.TryGetValue(s.Id, out var src)) continue;
                if (s.Title.Length == 0) s.Title = $"Эскиз {i + 1}";
                pending.Add(new PendingSketch(op, s, src.Path, src.NoFrame, src.IsCdw));
            }
        return new AgentInput(p, pending);
    }

    private static void Walk(JsonNode? node, string baseDir, Dictionary<Guid, (string, bool, bool)> sketches)
    {
        switch (node)
        {
            case JsonArray a:
                foreach (var x in a) Walk(x, baseDir, sketches);
                break;
            case JsonObject o:
                if (o["sketches"] is JsonArray list)
                    foreach (var s in list.OfType<JsonObject>()) Sketch(s, baseDir, sketches);
                if (o["$type"]?.GetValue<string>() == "dimension") Dimension(o, baseDir);
                foreach (var (_, child) in o.ToList()) Walk(child, baseDir, sketches);
                break;
        }
    }

    private static void Sketch(JsonObject s, string baseDir, Dictionary<Guid, (string, bool, bool)> sketches)
    {
        var cdw = Text(s, "cdw");
        var file = Text(s, "file");
        if (cdw is null && file is null) return;
        if (cdw is not null && file is not null) throw new InvalidDataException("у эскиза либо «cdw», либо «file», не оба");
        var noFrame = s["noFrame"] is JsonValue v && v.TryGetValue<bool>(out var b) && b;
        var id = Text(s, "id") is { } given && Guid.TryParse(given, out var g) ? g : Guid.NewGuid();
        foreach (var key in new[] { "cdw", "file", "noFrame", "id" }) s.Remove(key);
        s["id"] = id.ToString();
        sketches[id] = (Full(cdw ?? file!, baseDir), noFrame, cdw is not null);
    }

    /// <summary>Короткая ссылка «cdw + objectId» → <c>link</c>; относительный путь новой ссылки — от папки JSON.</summary>
    private static void Dimension(JsonObject d, string baseDir)
    {
        if (Text(d, "cdw") is { } cdw)
        {
            if (d["objectId"] is not JsonValue idValue || !idValue.TryGetValue<long>(out var objectId))
                throw new InvalidDataException($"у размера-ссылки на «{cdw}» нет числового «objectId» (его даёт zitagent kompas-dims)");
            d.Remove("cdw");
            d.Remove("objectId");
            d["link"] = new JsonObject { ["cdwPath"] = Full(cdw, baseDir), ["objectId"] = objectId };
        }
        else if (d["link"] is JsonObject link && link["checkedAtUtc"] is null && Text(link, "cdwPath") is { } path)
            link["cdwPath"] = Full(path, baseDir);
    }

    private static string? Text(JsonObject o, string key) =>
        o[key] is JsonValue v && v.TryGetValue<string>(out var s) && s.Trim().Length > 0 ? s.Trim() : null;

    private static string Full(string path, string baseDir) =>
        Path.GetFullPath(Path.IsPathRooted(path) ? path : Path.Combine(baseDir, path));
}
