using System.IO;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using ZiTech.App.UI.Hints;

namespace ZiTech.App.Tests.Hints;

/// <summary>
/// Проверки по исходникам: все диалоги и представления (в том числе те, что открываются только модально),
/// ключи подсказок и качество текстов в hints.ru.json (истории 8, 9; R02, R03).
/// </summary>
public sealed class HintSourceTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "ZiTech.sln"))) dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("Не найден корень репозитория (ZiTech.sln).");
    }

    private static IEnumerable<string> Sources(string pattern) =>
        Directory.EnumerateFiles(Path.Combine(RepoRoot(), "src", "ZiTech.App"), pattern, SearchOption.AllDirectories)
            .Where(f => !f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar)
                        && !f.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar));

    private static readonly HashSet<string> Inputs = ["Button", "ToggleButton", "CheckBox", "RadioButton", "TextBox", "ComboBox", "RichTextBox", "NumberBox", "Slider"];
    private static readonly HashSet<string> Fields = ["TextBox", "ComboBox", "RichTextBox", "NumberBox"];

    /// <summary>Кнопки и поля всех XAML, не входящие в шаблоны и стили: (файл, элемент, ключ или null).</summary>
    private static IEnumerable<(string File, string Element, string? Key)> XamlControls()
    {
        foreach (var f in Sources("*.xaml"))
        {
            var doc = XDocument.Load(f);
            foreach (var e in doc.Descendants().Where(e => Inputs.Contains(e.Name.LocalName)))
            {
                if (e.Ancestors().Any(a => a.Name.LocalName is "ControlTemplate" or "Style")) continue;
                var key = e.Attributes().FirstOrDefault(a => a.Name.LocalName.EndsWith("Hint.Key", StringComparison.Ordinal))?.Value;
                yield return (Path.GetFileName(f), e.Name.LocalName, key);
            }
        }
    }

    [Fact]
    public void Every_button_and_field_in_every_xaml_has_a_hint_key_with_text()
    {
        var all = XamlControls().ToList();
        Assert.True(all.Count > 200);
        var bad = new List<string>();
        foreach (var (file, element, key) in all)
        {
            if (key is null) bad.Add($"{file}: {element} без Hint.Key");
            else if (!key.StartsWith('{') && UiHints.Get(key) is null) bad.Add($"{file}: {element} — нет текста для {key}");
        }
        Assert.True(bad.Count == 0, string.Join(Environment.NewLine, bad));
    }

    [Fact]
    public void Fields_in_xaml_explain_what_to_type_with_example_or_unit()
    {
        var bad = XamlControls()
            .Where(c => Fields.Contains(c.Element) && c.Key is { } k && !k.StartsWith('{') && UiHints.Get(k) is { } t
                        && string.IsNullOrWhiteSpace(t.Example) && string.IsNullOrWhiteSpace(t.Unit))
            .Select(c => $"{c.File}: {c.Key}").Distinct().ToList();
        Assert.True(bad.Count == 0, "Поля без примера и единиц:\n" + string.Join("\n", bad));
    }

    [Fact]
    public void Keys_set_in_code_and_xaml_all_have_texts()
    {
        var literal = new Regex(@"Hint\.(?:SetKey\([^,()]+,\s*|KeyProperty,\s*)""([A-Za-z0-9_.]+)""|hint:Hint\.Key=""([A-Za-z0-9_.]+)""|hint:Hint\.Key""\s+Value=""([A-Za-z0-9_.]+)""");
        var missing = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var f in Sources("*.cs").Concat(Sources("*.xaml")).Where(f => !f.EndsWith("Hint.cs", StringComparison.Ordinal)))
            foreach (Match m in literal.Matches(File.ReadAllText(f)))
            {
                var key = m.Groups.Cast<Group>().Skip(1).First(g => g.Success).Value;
                if (UiHints.Get(key) is null) missing.Add($"{Path.GetFileName(f)}: {key}");
            }
        Assert.True(missing.Count == 0, string.Join(Environment.NewLine, missing));
    }

    private static readonly string[] Jargon =
        ["GUID", "JSON", "SQL", "XAML", "API", "кэш", "парс", "хеш", "плагин", "рантайм", "дебаг", "парамет"+"ризац", "рендер", "тулбар"];

    [Fact]
    public void Hint_texts_are_short_plain_and_not_just_the_title()
    {
        var bad = new List<string>();
        foreach (var (key, t) in UiHints.All)
        {
            if (string.IsNullOrWhiteSpace(t.Title)) bad.Add($"{key}: пустой заголовок");
            if (string.IsNullOrWhiteSpace(t.Body)) bad.Add($"{key}: пустой текст");
            var sentences = Regex.Matches(t.Body, @"[.!?](\s|$)").Count;
            if (sentences > 2) bad.Add($"{key}: больше двух фраз ({sentences})");
            if (t.Body.Length > 220) bad.Add($"{key}: текст длиннее 220 знаков");
            if (string.Equals(t.Body.TrimEnd('.'), t.Title.TrimEnd('.'), StringComparison.OrdinalIgnoreCase)) bad.Add($"{key}: текст повторяет заголовок");
            foreach (var j in Jargon)
                if ((t.Title + " " + t.Body).Contains(j, StringComparison.OrdinalIgnoreCase)) bad.Add($"{key}: жаргон «{j}»");
        }
        Assert.True(bad.Count == 0, string.Join(Environment.NewLine, bad));
    }
}
