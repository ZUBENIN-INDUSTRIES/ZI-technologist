using ZiTech.Core.Model;
using ZiTech.Core.Text;
using ZiTech.Documents.Forms;

namespace ZiTech.Documents.Layout;

/// <summary>Данные ТП для граф карт: обозначения, материал, оснастка, нормы, штамп.</summary>
internal static class CardData
{
    /// <summary>Обозначение документа: своё у операции, иначе карты, иначе обозначение ТД.</summary>
    public static string Designation(TechProcess p, CardDef card, Operation? op)
    {
        if (op != null && card.Designations.TryGetValue(op.Id, out var d) && !string.IsNullOrWhiteSpace(d)) return d;
        return !string.IsNullOrWhiteSpace(card.Designation) ? card.Designation : p.Info.DocumentDesignation;
    }

    public static string Organization(TechProcess p, DocContext ctx) =>
        !string.IsNullOrWhiteSpace(p.Info.Organization) ? p.Info.Organization : ctx.Organization;

    /// <summary>Наименование изделия (детали): из информации о ТП, иначе из ДСЕ.</summary>
    public static string ProductName(TechProcess p) =>
        !string.IsNullOrWhiteSpace(p.Info.ProductName) ? p.Info.ProductName : p.Source.Part.Name;

    public static string ProductDesignation(TechProcess p) =>
        !string.IsNullOrWhiteSpace(p.Info.ProductDesignation) ? p.Info.ProductDesignation : p.Source.Part.Designation;

    /// <summary>«Сталь 12Х18Н10Т ГОСТ 5632-72».</summary>
    public static string MaterialText(MaterialRow m) => Join(m.Name, m.Grade, m.Standard);

    public static string OperationTitle(Operation op) => Join(op.Code, op.Name);

    public static string EquipmentText(Equipment e) => Join(e.Code, e.Name, e.Model);

    /// <summary>Строка оснастки: условное обозначение (если включено), наименование, стандарт.</summary>
    public static string ToolingText(Tooling t, CardSettings s) =>
        Join(s.ToolingDesignation ? t.Designation : "", t.Name, t.Standard);

    /// <summary>Код вида оснастки для группировки.</summary>
    public static string KindCode(ToolingKind k) => k switch
    {
        ToolingKind.Fixture => "ПР",
        ToolingKind.CuttingTool => "РИ",
        ToolingKind.AuxTool => "ВИ",
        ToolingKind.MeasuringTool => "СИ",
        ToolingKind.Special => "СП",
        ToolingKind.Locksmith => "СЛ",
        ToolingKind.Material => "М",
        ToolingKind.Coolant => "СОЖ",
        _ => "",
    };

    public static string Join(params string?[] parts) =>
        string.Join(" ", parts.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x!.Trim()));

    /// <summary>Нормы операции для карт: ручные значения важнее суммы по переходам (спецификация §17).</summary>
    public static (double? To, double? Tv, double? Tpz, double? Tsht, double? Batch) Norms(Operation op)
    {
        var steps = op.Children.OfType<Step>().ToList();
        double? Sum(Func<TimeNorm, double?> f)
        {
            var vals = steps.Select(s => f(s.Norm)).Where(v => v.HasValue).ToList();
            return vals.Count == 0 ? null : vals.Sum();
        }
        var to = op.Norm.To ?? Sum(n => n.To);
        var tv = op.Norm.Tv ?? Sum(n => n.Tv);
        double? tsht = op.Norm.TshtManual;
        if (tsht == null && (to.HasValue || tv.HasValue))
        {
            var ktv = op.Norm.Ktv ?? 1;
            var service = op.Norm.ServicePct ?? op.Equipment.FirstOrDefault()?.ServiceAllowancePct ?? 0;
            var rest = op.Norm.RestPct ?? 0;
            tsht = ((to ?? 0) + (tv ?? 0) * ktv) * (1 + (service + rest) / 100);
            tsht = Math.Round(tsht.Value, 3);
        }
        return (to, tv, op.Norm.Tpz, tsht, op.Norm.BatchSize);
    }

    /// <summary>Подписи для штампа: своя у операции (лист согласования), иначе ТП.</summary>
    public static List<Signature> Signatures(TechProcess p, Operation? op)
    {
        // ApprovalOverride задан — у операции свой список (ключ — сам ApprovalOverride или Id операции).
        if (op?.ApprovalOverride is { } key)
        {
            if (p.Approvals.PerOperation.TryGetValue(key, out var own)) return own;
            if (p.Approvals.PerOperation.TryGetValue(op.Id, out var byOp)) return byOp;
        }
        return p.Approvals.Default;
    }

    private static string RoleKey(string role) =>
        new string(role.ToLowerInvariant().Where(char.IsLetter).ToArray()) switch
        {
            "разработал" or "разраб" or "разработчик" => "razrab",
            "проверил" or "пров" => "prov",
            "утвердил" or "утв" => "utv",
            "нконтр" or "нормоконтроль" or "нормоконтролер" => "nkontr",
            "начбтк" or "начальникбтк" => "btk",
            var other => other,
        };

    /// <summary>Подпись по роли («Разработал», «Нач. БТК» …) или null.</summary>
    public static Signature? FindRole(IEnumerable<Signature> sigs, string key) =>
        sigs.FirstOrDefault(s => RoleKey(s.Role) == key && !string.IsNullOrWhiteSpace(s.Name));

    /// <summary>Штамп первого листа (ГОСТ 3.1103, раздел 0.1 docs/forms.md).</summary>
    public static void FirstSheetStamp(SheetWriter w, FormGrid g, TechProcess p, CardDef card, Operation? op, DocContext ctx,
        SheetSlotKind totalKind = SheetSlotKind.SheetsTotal)
    {
        w.Field(g.Field("top_a"), ProductDesignation(p));
        w.Field(g.Field("top_b"), Designation(p, card, op));
        w.Slot(totalKind, g.Field("sheets_total"));
        w.Slot(SheetSlotKind.SheetNo, g.Field("sheet_no"));
        w.Slot(SheetSlotKind.SeqNo, g.Field("sheet_seq"));
        w.Field(g.Field("org"), Organization(p, ctx));
        w.Field(g.Field("part_name"), ProductName(p));
        for (var i = 0; i < 3; i++)
            if (g.Fields.TryGetValue($"litera{i + 1}", out var lf) && i < p.Info.Letters.Length) w.Field(lf, p.Info.Letters[i]);
        if (op != null && g.Fields.TryGetValue("op_no", out var opf)) w.Field(opf, op.Number);

        var sigs = Signatures(p, op);
        var used = new HashSet<Signature>();
        foreach (var (key, prefix) in new[] { ("razrab", "razrab"), ("prov", "prov"), ("utv", "utv"), ("nkontr", "nkontr") })
        {
            var s = FindRole(sigs, key);
            if (s == null) continue;
            used.Add(s);
            WriteSignature(w, g, prefix, s);
        }
        // Свободная строка штампа: «Нач. БТК» или первая своя роль.
        var extra = FindRole(sigs, "btk") ?? sigs.FirstOrDefault(s => !used.Contains(s) && !string.IsNullOrWhiteSpace(s.Name)
            && RoleKey(s.Role) is not ("razrab" or "prov" or "utv" or "nkontr"));
        if (extra != null && g.Fields.TryGetValue("extra_role", out var er))
        {
            w.Field(er, RoleKey(extra.Role) == "btk" ? "Нач. БТК" : extra.Role);
            WriteSignature(w, g, "extra", extra);
        }
    }

    private static void WriteSignature(SheetWriter w, FormGrid g, string prefix, Signature s)
    {
        if (g.Fields.TryGetValue(prefix + "_fio", out var fio)) w.Field(fio, s.Name);
        if (s.Date is { } d)
        {
            var box = g.Fields.TryGetValue(prefix + "_date", out var df) ? df
                : g.Fields.TryGetValue(prefix + "_fio", out var ff) ? ff with { X1 = 86.1, X2 = 101.7, Align = "left", Pt = SheetWriter.DatePt } : null;
            if (box != null) w.Field(box, d.ToString("dd.MM.yyyy"), SheetWriter.DatePt, pad: 0.5);
        }
    }

    /// <summary>Штамп последующих листов (раздел 0.2).</summary>
    public static void NextSheetStamp(SheetWriter w, FormGrid g, TechProcess p, CardDef card, Operation? op)
    {
        w.Field(g.Field("top_a"), ProductDesignation(p));
        w.Field(g.Field("top_b"), Designation(p, card, op));
        w.Slot(SheetSlotKind.SheetNo, g.Field("sheet_no"));
        w.Slot(SheetSlotKind.SeqNo, g.Field("sheet_seq"));
        w.Field(g.Field("part_name"), ProductName(p));
        if (op != null && g.Fields.TryGetValue("op_no", out var opf)) w.Field(opf, op.Number);
    }

    /// <summary>Текст перехода «1. Точить …» для строки О.</summary>
    public static string StepText(Step s, TextRenderOptions o)
    {
        var text = s.Text.ToPlain(o).Trim();
        return string.IsNullOrWhiteSpace(s.Number) ? text : $"{s.Number.Trim()}. {text}";
    }

    /// <summary>Строки оснастки по способу печати.</summary>
    public static List<string> ToolingLines(IEnumerable<Tooling> items, CardSettings s)
    {
        var list = items.Where(t => t.Kind is not (ToolingKind.Material or ToolingKind.Coolant)).ToList();
        var texts = list.Select(t => ToolingText(t, s)).Where(t => t.Length > 0).ToList();
        if (texts.Count == 0) return [];
        switch (s.ToolingPrint)
        {
            case ToolingPrint.SingleLine:
                return [string.Join("; ", texts)];
            case ToolingPrint.GroupByKind:
                return list.GroupBy(t => t.Kind)
                    .Select(gr => string.Join("; ", gr.Select(t => ToolingText(t, s)).Where(x => x.Length > 0)))
                    .Where(x => x.Length > 0).ToList();
            case ToolingPrint.GroupByKindSingleLine:
                return [string.Join("; ", list.GroupBy(t => t.Kind)
                    .Select(gr => KindCode(gr.Key) + ": " + string.Join(", ", gr.Select(t => ToolingText(t, s)).Where(x => x.Length > 0))))];
            default:
                return texts;
        }
    }

    /// <summary>Значение режима по одному из имён параметра (регистр не важен).</summary>
    public static string ModeValue(CuttingMode m, params string[] keys)
    {
        foreach (var k in keys)
            foreach (var kv in m.Values)
                if (string.Equals(kv.Key, k, StringComparison.OrdinalIgnoreCase) && kv.Value.Value is { } v)
                    return CardText.Num(v);
        return "";
    }

    /// <summary>Есть ли что печатать в строке Р.</summary>
    public static bool HasMode(CuttingMode m) =>
        m.Values.Any(v => v.Value.Value.HasValue) || !string.IsNullOrWhiteSpace(m.ModeLine);
}
