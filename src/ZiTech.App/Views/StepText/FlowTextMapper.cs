using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using ZiTech.Core.Text;

namespace ZiTech.App.Views.StepText;

/// <summary>
/// <see cref="RichText"/> ↔ <see cref="FlowDocument"/> редактора. Строки текста — абзацы; полужирный — FontWeight;
/// индексы — BaselineAlignment (или Typography.Variants); объекты — <see cref="InlineUIContainer"/> с Tag = объект.
/// </summary>
public static class FlowTextMapper
{
    /// <summary>Формат буфера обмена для копирования текста с объектами между переходами.</summary>
    public const string ClipboardFormat = "ZiTech.RichText";

    /// <summary>Доля размера шрифта для индексов.</summary>
    public const double ScriptScale = 0.72;

    /// <summary>Документ из текста; <paramref name="objectInline"/> создаёт элемент объекта.</summary>
    public static FlowDocument ToDocument(RichText text, Func<InlineObject, Inline> objectInline, double fontSize)
    {
        var doc = new FlowDocument { PagePadding = new Thickness(2) };
        var p = NewParagraph();
        doc.Blocks.Add(p);
        foreach (var s in text.Segments)
        {
            switch (s)
            {
                case TextRun r:
                    var parts = r.Text.Replace("\r\n", "\n").Split('\n');
                    for (var i = 0; i < parts.Length; i++)
                    {
                        if (i > 0)
                        {
                            p = NewParagraph();
                            doc.Blocks.Add(p);
                        }
                        if (parts[i].Length > 0) p.Inlines.Add(MakeRun(parts[i], r.Bold, r.Script, fontSize));
                    }
                    break;
                case InlineObject o:
                    p.Inlines.Add(objectInline(o));
                    break;
            }
        }
        return doc;
    }

    public static Paragraph NewParagraph() => new() { Margin = new Thickness(0) };

    /// <summary>Кусок текста с оформлением.</summary>
    public static Run MakeRun(string text, bool bold, Script script, double fontSize, TextPointer? at = null)
    {
        var run = at is null ? new Run(text) : new Run(text, at);
        run.FontWeight = bold ? FontWeights.Bold : FontWeights.Normal;
        if (script != Script.Normal)
        {
            run.BaselineAlignment = script == Script.Super ? BaselineAlignment.Superscript : BaselineAlignment.Subscript;
            run.FontSize = fontSize * ScriptScale;
        }
        return run;
    }

    /// <summary>Весь текст документа.</summary>
    public static RichText FromDocument(FlowDocument doc) => Extract(doc.ContentStart, doc.ContentEnd);

    /// <summary>Текст участка документа (выделение — для копирования).</summary>
    public static RichText Extract(TextPointer start, TextPointer end)
    {
        var result = new RichText();
        var any = false;
        void AddText(string t, bool bold, Script script)
        {
            any = true;
            if (result.Segments.Count > 0 && result.Segments[^1] is TextRun last && last.Bold == bold && last.Script == script)
                last.Text += t;
            else result.Segments.Add(new TextRun { Text = t, Bold = bold, Script = script });
        }

        var p = start;
        while (p is not null && p.CompareTo(end) < 0)
        {
            switch (p.GetPointerContext(LogicalDirection.Forward))
            {
                case TextPointerContext.Text:
                {
                    var t = p.GetTextInRun(LogicalDirection.Forward);
                    var limit = p.GetOffsetToPosition(end);
                    if (t.Length > limit) t = t[..limit];
                    if (t.Length == 0)
                    {
                        p = p.GetNextContextPosition(LogicalDirection.Forward);
                        break;
                    }
                    var (bold, script) = FormatOf(p.Parent);
                    AddText(t, bold, script);
                    p = p.GetPositionAtOffset(t.Length);
                    break;
                }
                case TextPointerContext.ElementStart:
                {
                    var el = p.GetAdjacentElement(LogicalDirection.Forward);
                    if (el is Paragraph)
                    {
                        if (any) AddText("\n", false, Script.Normal);
                        any = true;
                    }
                    else if (el is LineBreak) AddText("\n", false, Script.Normal);
                    else if (el is InlineUIContainer c)
                    {
                        if (c.Tag is InlineObject o) { result.Segments.Add(o); any = true; }
                        else if (c.Child is TextBlock tb) AddText(tb.Text, false, Script.Normal);
                        p = c.ElementEnd;
                        break;
                    }
                    p = p.GetNextContextPosition(LogicalDirection.Forward);
                    break;
                }
                default:
                    p = p.GetNextContextPosition(LogicalDirection.Forward);
                    break;
            }
        }
        return RichTextOps.Normalize(result);
    }

    /// <summary>Оформление текста в элементе: полужирный и индекс (по цепочке родителей).</summary>
    private static (bool bold, Script script) FormatOf(DependencyObject? parent)
    {
        var bold = parent is TextElement te && te.FontWeight.ToOpenTypeWeight() >= 600;
        var script = Script.Normal;
        for (var e = parent; e is Inline i; e = i.Parent)
        {
            var b = i.BaselineAlignment;
            var v = Typography.GetVariants(i);
            if (b is BaselineAlignment.Superscript || v is FontVariants.Superscript) { script = Script.Super; break; }
            if (b is BaselineAlignment.Subscript || v is FontVariants.Subscript) { script = Script.Sub; break; }
        }
        return (bold, script);
    }

    // ── Буфер обмена ──

    public static string Serialize(RichText t) => JsonSerializer.Serialize(t);

    public static RichText? Deserialize(string json)
    {
        try { return JsonSerializer.Deserialize<RichText>(json); }
        catch (JsonException) { return null; }
    }
}
