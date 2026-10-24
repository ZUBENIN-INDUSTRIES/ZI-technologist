using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using ZiTech.Core.Model;
using ZiTech.Core.Text;

namespace ZiTech.Core.Ops;

/// <summary>
/// Глубокое копирование узлов ТП для «Копировать/Вставить», Ctrl+перетаскивания и вставки между ТП.
/// Копия получает <b>новые Id</b> у самого узла, всех вложенных узлов (переходы, комментарии),
/// карточек ресурсов (оборудование, профессии, оснащение), эскизов и объектов текста —
/// так две вставки одного буфера никогда не делят идентификаторы. Имена ресурсов эскизов
/// (<see cref="Sketch.FileName"/>) копируются как есть: байты переносит вызывающий (App).
/// </summary>
public static class NodeCloner
{
    /// <summary>Настройки JSON копирования и буфера обмена (полиморфизм — через <c>"$type"</c> модели).</summary>
    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    /// <summary>Копия узла с новыми Id (см. описание класса).</summary>
    public static T Clone<T>(T node) where T : ProcessNode
    {
        var copy = (T)JsonSerializer.SerializeToNode<ProcessNode>(node, JsonOptions).Deserialize<ProcessNode>(JsonOptions)!;
        RenewIds(copy);
        return copy;
    }

    /// <summary>Копии узлов с новыми Id, в том же порядке.</summary>
    public static IReadOnlyList<ProcessNode> CloneAll(IEnumerable<ProcessNode> nodes) => nodes.Select(n => Clone(n)).ToList();

    /// <summary>Выдать новые Id узлу и всему, что в нём лежит.</summary>
    public static void RenewIds(ProcessNode node)
    {
        node.Id = Guid.NewGuid();
        switch (node)
        {
            case Operation op:
                foreach (var e in op.Equipment) e.Id = Guid.NewGuid();
                foreach (var w in op.Workers) w.Id = Guid.NewGuid();
                foreach (var t in op.Tooling) t.Id = Guid.NewGuid();
                foreach (var s in op.Sketches) s.Id = Guid.NewGuid();
                break;
            case Step st:
                foreach (var t in st.Tooling) t.Id = Guid.NewGuid();
                RenewIds(st.Text);
                break;
            case Comment c:
                RenewIds(c.Text);
                break;
            case TechInstruction ti:
                RenewIds(ti.Text);
                break;
        }
        foreach (var child in node.GetChildren()) RenewIds(child);
    }

    private static void RenewIds(RichText text)
    {
        foreach (var o in text.Segments.OfType<InlineObject>()) o.Id = Guid.NewGuid();
    }
}

/// <summary>
/// Текстовый формат узлов для системного буфера обмена (вставка между ТП и между копиями программы):
/// <c>{ "format": "zit-nodes", "version": 1, "nodes": [...] }</c>.
/// </summary>
public static class NodeClipboardFormat
{
    public const string FormatName = "zit-nodes";

    public static string Serialize(IEnumerable<ProcessNode> nodes)
    {
        var root = new JsonObject
        {
            ["format"] = FormatName,
            ["version"] = 1,
            ["nodes"] = JsonSerializer.SerializeToNode(nodes.ToList(), NodeCloner.JsonOptions),
        };
        return root.ToJsonString();
    }

    /// <summary>Узлы из буфера — <b>с новыми Id</b>; не наш формат или испорченный текст — пустой список.</summary>
    public static IReadOnlyList<ProcessNode> Deserialize(string text)
    {
        try
        {
            if (JsonNode.Parse(text) is not JsonObject root || (string?)root["format"] != FormatName) return [];
            var nodes = root["nodes"].Deserialize<List<ProcessNode>>(NodeCloner.JsonOptions) ?? [];
            foreach (var n in nodes) NodeCloner.RenewIds(n);
            return nodes;
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or NotSupportedException)
        {
            return [];
        }
    }
}
