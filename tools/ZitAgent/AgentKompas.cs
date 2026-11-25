using System.Text.Json;
using System.Text.Json.Serialization;
using ZiTech.Core.Drawings;
using ZiTech.Core.Model;
using ZiTech.Core.Text;
using ZiTech.Kompas;
using ZiTech.Storage;

namespace ZiTech.Tools.ZitAgent;

/// <summary>Размер чертежа в выводе <c>zitagent kompas-dims</c>.</summary>
public sealed record DimensionRow(
    long ObjectId, int View, DrawingDimensionKind Kind, string Text, bool CanLink,
    double Nominal, string Tolerance, double? Upper, double? Lower);

/// <summary>
/// Чертёж КОМПАС для агента: список размеров (<c>kompas-dims</c>) и добор JSON при <c>pack</c> — эскизы снимаются тем же
/// <see cref="SketchCaptures"/>, что и в программе, значения размеров-ссылок — <see cref="LinkedDimensionFactory"/>.
/// </summary>
public static class AgentKompas
{
    public const string NoKompas =
        "КОМПАС-3D не найден. Запустите КОМПАС-3D (или установите его) и повторите команду; " +
        "без КОМПАС уберите из JSON эскизы «cdw» и размеры-ссылки — или вставьте картинку эскиза полем «file».";

    public static readonly JsonSerializerOptions Json = new(ZitFile.JsonOptions) { WriteIndented = true };

    /// <summary>Подключиться к запущенному КОМПАС или поднять свой скрытый; не вышло — текст ошибки с советом.</summary>
    public static async Task<string?> ConnectAsync(IKompasBridge bridge)
    {
        if (!bridge.IsAvailable) return NoKompas;
        if (await bridge.ConnectAsync(true)) return null;
        return $"КОМПАС-3D не подключился ({bridge.LastError ?? "нет ответа"}). Запустите КОМПАС-3D вручную и повторите команду.";
    }

    /// <summary>Размеры чертежа в порядке чтения; текст — как он ляжет в переход (с допуском), у угловых — как на чертеже.</summary>
    public static IReadOnlyList<DimensionRow> Rows(DrawingSnapshot snapshot) =>
        snapshot.Dimensions.Select(d =>
        {
            var linked = LinkedDimensionFactory.Create(d, snapshot.Path, null, snapshot.ReadAtUtc);
            var text = linked is null ? d.Prefix + d.NominalText + d.Tolerance + d.Suffix : DimensionSync.Display(linked);
            return new DimensionRow(d.Id, d.ViewNumber, d.Kind, text, linked is not null, d.Nominal, d.Tolerance, d.Upper, d.Lower);
        }).ToList();

    /// <summary>
    /// Добрать JSON агента: картинки эскизов в <paramref name="assets"/>, эскизы с чертежа (PNG + EMF + источник) и
    /// значения размеров-ссылок. Возвращает ошибки (пусто — всё добрано); КОМПАС нужен, только если есть что из него брать.
    /// </summary>
    public static async Task<IReadOnlyList<string>> ResolveAsync(AgentInput input, ZitAssets assets, Func<IKompasBridge> bridgeFactory, Action<string> log)
    {
        var errors = new List<string>();
        foreach (var s in input.Sketches.Where(s => !s.IsCdw))
        {
            if (!File.Exists(s.Path)) { errors.Add($"эскиз «{s.Sketch.Title}»: нет файла {s.Path}"); continue; }
            s.Sketch.FileName = assets.Add(File.ReadAllBytes(s.Path), Path.GetExtension(s.Path));
            log($"эскиз «{s.Sketch.Title}» ({Label(s.Operation)}): {Path.GetFileName(s.Path)}");
        }
        if (!input.NeedsKompas) return errors;

        foreach (var path in input.Sketches.Where(s => s.IsCdw).Select(s => s.Path)
                     .Concat(input.PendingLinks.Select(l => l.Dimension.Link!.CdwPath)).Distinct(StringComparer.OrdinalIgnoreCase))
            if (!File.Exists(path)) errors.Add($"нет чертежа {path}");
        if (errors.Count > 0) return errors;

        var bridge = bridgeFactory();
        if (await ConnectAsync(bridge) is { } error) return [error];

        var snapshots = new Dictionary<string, DrawingSnapshot?>(StringComparer.OrdinalIgnoreCase);
        foreach (var s in input.Sketches.Where(s => s.IsCdw))
        {
            var cap = await SketchCaptures.CaptureAsync(bridge, s.Path, SketchCaptures.Dpi, s.NoFrame);
            if (cap is null) { errors.Add($"эскиз «{s.Sketch.Title}»: КОМПАС не выдал лист {Path.GetFileName(s.Path)} ({bridge.LastError ?? "нет ответа"})"); continue; }
            s.Sketch.FileName = assets.Add(cap.Png, "png");
            s.Sketch.Source = cap.Source;
            if (cap.Source is not null && cap.Vector is { } emf)
                s.Sketch.VectorFileName = assets.Add(emf, ZiTech.Core.Editing.SketchOps.VectorExt);
            if (cap.Snapshot is not null) snapshots[s.Path] = cap.Snapshot;
            log($"эскиз «{s.Sketch.Title}» ({Label(s.Operation)}): {Path.GetFileName(s.Path)}{(s.NoFrame ? ", без рамки" : "")}, " +
                $"размеров {cap.Snapshot?.Dimensions.Count ?? 0}{(cap.Vector is null ? "" : ", вектор EMF")}");
        }

        var nodes = input.Process.AllNodes().ToDictionary(n => n.Id);
        foreach (var place in input.PendingLinks.ToList())
        {
            var link = place.Dimension.Link!;
            if (!snapshots.TryGetValue(link.CdwPath, out var snap))
                snapshots[link.CdwPath] = snap = await bridge.ReadDrawingAsync(link.CdwPath, false);
            if (snap is null) { errors.Add($"{place.Where}: не прочитан чертёж {Path.GetFileName(link.CdwPath)} ({bridge.LastError ?? "нет ответа"})"); continue; }
            var dim = snap.Dimensions.FirstOrDefault(d => d.Id == link.ObjectId);
            if (dim is null) { errors.Add($"{place.Where}: в чертеже {Path.GetFileName(link.CdwPath)} нет размера objectId {link.ObjectId} (список — zitagent kompas-dims)"); continue; }
            var sketch = FindSketch(input.Process, link.CdwPath, place.OperationId);
            if (LinkedDimensionFactory.Create(dim, link.CdwPath, sketch?.Id, snap.ReadAtUtc) is not { } linked)
            {
                errors.Add($"{place.Where}: размер {link.ObjectId} ({dim.Kind}) ссылкой не вставляется — только линейные, диаметральные и радиальные; угол пишите сегментом «angle»");
                continue;
            }
            (linked.Id, linked.ParamName, linked.ShowParamName, linked.Comment) =
                (place.Dimension.Id, place.Dimension.ParamName, place.Dimension.ShowParamName, place.Dimension.Comment);
            TextOf(nodes[place.NodeId])!.Segments[place.SegmentIndex] = linked;
            log($"{place.Where}: размер {DimensionSync.Display(linked)} ← {Path.GetFileName(link.CdwPath)}#{link.ObjectId}");
        }
        return errors;
    }

    private static Sketch? FindSketch(TechProcess p, string cdwPath, Guid? operationId)
    {
        bool Same(Sketch s) => s.Source is { } src && string.Equals(src.CdwPath, cdwPath, StringComparison.OrdinalIgnoreCase);
        return p.Operations().FirstOrDefault(o => o.Id == operationId)?.Sketches.FirstOrDefault(Same)
            ?? p.Operations().SelectMany(o => o.Sketches).FirstOrDefault(Same);
    }

    private static RichText? TextOf(ProcessNode n) => n switch
    {
        Step s => s.Text,
        Comment c => c.Text,
        TechInstruction t => t.Text,
        _ => null,
    };

    private static string Label(Operation op) => $"операция {op.Number} {op.Name}".TrimEnd();
}
