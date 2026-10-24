using System.Collections.Concurrent;
using System.Text.Json;

namespace ZiTech.Documents.Forms;

/// <summary>Статическая линия формы, мм.</summary>
internal sealed record GridLine(double X1, double Y1, double X2, double Y2, double W)
{
    public bool IsVertical => Math.Abs(X1 - X2) < 0.01;
    public bool IsHorizontal => Math.Abs(Y1 - Y2) < 0.01;
    public double MinY => Math.Min(Y1, Y2);
    public double MaxY => Math.Max(Y1, Y2);
    public double MinX => Math.Min(X1, X2);
    public double MaxX => Math.Max(X1, X2);
    public GridLine Shift(double dy) => this with { Y1 = Y1 + dy, Y2 = Y2 + dy };
}

/// <summary>Неизменяемая подпись графы; <see cref="Baseline"/> — базовая линия.</summary>
internal sealed record GridLabel(string Text, double X, double Baseline, double Pt, double Rot)
{
    public GridLabel Shift(double dy) => this with { Baseline = Baseline + dy };
}

/// <summary>Графа данных.</summary>
internal sealed record GridField(string Id, double X1, double Y1, double X2, double Y2, string Align, double Pt)
{
    public double W => X2 - X1;
    public double H => Y2 - Y1;
}

/// <summary>
/// Сетка формы из <c>docs/forms/*.json</c> (вшита в сборку). Координаты — как в JSON:
/// мм от левого верхнего угла, ось Y вниз; сдвиг листа (<see cref="Layout.SheetWriter.ShiftUpMm"/>) применяет SheetWriter.
/// </summary>
internal sealed class FormGrid
{
    public string Id { get; }
    public double W { get; }
    public double H { get; }
    public IReadOnlyList<GridLine> Lines { get; }
    public IReadOnlyList<GridLabel> Labels { get; }
    public IReadOnlyDictionary<string, GridField> Fields { get; }
    public double BodyTop { get; }
    public double RowH { get; }
    public int Rows { get; }

    private static readonly ConcurrentDictionary<string, FormGrid> Cache = new();

    private FormGrid(string id, double w, double h, List<GridLine> lines, List<GridLabel> labels,
        Dictionary<string, GridField> fields, double bodyTop, double rowH, int rows)
    {
        Id = id; W = w; H = h; Lines = lines; Labels = labels; Fields = fields; BodyTop = bodyTop; RowH = rowH; Rows = rows;
    }

    /// <summary>Сетка по имени файла без расширения: «MK_3.1118-82_f2».</summary>
    public static FormGrid Load(string name) => Cache.GetOrAdd(name, Read);

    private static FormGrid Read(string name)
    {
        var asm = typeof(FormGrid).Assembly;
        using var s = asm.GetManifestResourceStream($"ZiTech.Documents.Forms.{name}.json")
            ?? throw new InvalidOperationException($"Сетка формы «{name}» не вшита в сборку.");
        using var doc = JsonDocument.Parse(s);
        var r = doc.RootElement;
        var page = r.GetProperty("page");
        var lines = r.GetProperty("lines").EnumerateArray()
            .Select(l => new GridLine(l.GetProperty("x1").GetDouble(), l.GetProperty("y1").GetDouble(),
                l.GetProperty("x2").GetDouble(), l.GetProperty("y2").GetDouble(), l.GetProperty("w").GetDouble()))
            .ToList();
        var labels = r.GetProperty("labels").EnumerateArray()
            .Select(l => new GridLabel(l.GetProperty("text").GetString() ?? "", l.GetProperty("x").GetDouble(),
                l.GetProperty("baseline").GetDouble(), l.GetProperty("pt").GetDouble(),
                l.TryGetProperty("rot", out var rot) ? rot.GetDouble() : 0))
            .ToList();
        var fields = new Dictionary<string, GridField>();
        foreach (var f in r.GetProperty("fields").EnumerateArray())
        {
            var box = f.GetProperty("box").EnumerateArray().Select(b => b.GetDouble()).ToArray();
            var id = f.GetProperty("id").GetString() ?? "";
            fields[id] = new GridField(id, box[0], box[1], box[2], box[3],
                f.TryGetProperty("align", out var a) ? a.GetString() ?? "left" : "left",
                f.TryGetProperty("font_pt", out var pt) ? pt.GetDouble() : 10.8);
        }
        double bodyTop = 0, rowH = 8.5;
        var rows = 0;
        if (r.TryGetProperty("table", out var t) && t.ValueKind == JsonValueKind.Object)
        {
            bodyTop = t.GetProperty("body_top").GetDouble();
            rowH = t.GetProperty("row_h").GetDouble();
            rows = t.GetProperty("rows").GetInt32();
        }
        return new FormGrid(name, page.GetProperty("w").GetDouble(), page.GetProperty("h").GetDouble(),
            lines, labels, fields, bodyTop, rowH, rows);
    }

    public GridField Field(string id) =>
        Fields.TryGetValue(id, out var f) ? f : throw new KeyNotFoundException($"В форме {Id} нет графы «{id}».");
}
