using ZiTech.App.Views.Technology;
using ZiTech.Core.Model;
using ZiTech.Core.Text;
using ZiTech.Documents;

namespace ZiTech.App.Tests.Shell;

/// <summary>«Текст технологии» — те же строки, что уходят в маршрутную карту (МК с печатью переходов).</summary>
public sealed class TechnologyTextTests
{
    private static (TechProcess P, Operation Op, Step S1, Step S2, Tooling Tool) Sample()
    {
        var p = TechProcess.CreateNew();
        var tool = new Tooling { Kind = ToolingKind.CuttingTool, Name = "Резец", Designation = "2103-0711", Standard = "ГОСТ 18879-73" };
        var s1 = new Step
        {
            Number = "1", Text = new RichText("Подрезать торец"), Tooling = { tool },
            Mode = new CuttingMode { Values = { ["t"] = new ModeValue { Value = 1.5, Unit = "мм" } } },     // строки режима нет — из значений
            Children = { new Comment { Text = new RichText("Снять фаску") } },
        };
        var s2 = new Step { Number = "2", Text = new RichText("Точить поверхность"), Mode = new CuttingMode { ModeLine = "t 2,5; S 0,3" } };
        var op = new Operation
        {
            Number = "010", Code = "4110", Name = "Токарная", Children = { s1, s2 },
            Tooling = { new Tooling { Kind = ToolingKind.Fixture, Name = "Патрон", Designation = "7100-0009" } },
            Equipment = { new Equipment { Code = "381101", Name = "Станок", Model = "16К20" } },
            Workers = { new Worker { ProfessionCode = "19149", Profession = "Токарь", Grade = "4" } },
        };
        p.Children.Add(op);
        p.Children.Add(new Operation { Number = "020", Name = "Контрольная" });
        return (p, op, s1, s2, tool);
    }

    /// <summary>Строки МК (с печатью переходов) для того же ТП: символ, текст, источник.</summary>
    private static List<RowInfo> CardRows(TechProcess p)
    {
        var card = new CardDef { FormId = FormIds.RouteCard };
        var s = CardSettings.From(card.Options);
        s.PrintSteps = true;
        s.WriteTo(card.Options);
        return FormCatalog.Get(FormIds.RouteCard).Layout(p, card, new DocContext())
            .SelectMany(pg => pg.Rows).Where(r => r.Text.Length > 0 || r.Symbol.Length > 0).ToList();
    }

    [Fact]
    public void Process_text_has_the_same_lines_as_route_card()
    {
        var (p, _, _, _, _) = Sample();
        var card = CardRows(p);
        var lines = TechnologyText.Build(p, p);

        Assert.Equal(card.Select(r => r.Symbol), lines.Select(l => l.Symbol));
        Assert.Equal(card.Select(r => r.SourceId), lines.Select(l => l.SourceId));
        foreach (var (row, line) in card.Zip(lines))
        {
            if (row.Symbol == "Б") Assert.StartsWith("381101 Станок 16К20", line.Text);             // код, наименование, модель — как в карте
            else Assert.Equal(row.Text, line.Text);                                                 // А: номер и код с названием; О, Т, Р, комментарий — дословно
        }
        Assert.Contains(lines, l => l is { Symbol: "Р", Text: "t=1,5 мм" });
        Assert.Contains(lines, l => l is { Symbol: "Т", Text: "2103-0711 Резец ГОСТ 18879-73" });
        Assert.Contains(lines, l => l is { Symbol: "", Text: "Снять фаску" });
    }

    [Fact]
    public void Step_and_its_tool_show_their_operation_only()
    {
        var (p, op, s1, _, tool) = Sample();
        var opLines = TechnologyText.Build(p, op);
        Assert.Equal("010 4110 Токарная", opLines[0].Text);
        Assert.True(opLines[0].IsHeader);
        Assert.Equal(opLines, TechnologyText.Build(p, s1));
        Assert.Equal(opLines, TechnologyText.Build(p, tool));
        Assert.DoesNotContain(opLines, l => l.Text.Contains("Контрольная"));
        Assert.Equal(["010 4110 Токарная", "020 Контрольная"], TechnologyText.Build(p, p).Where(l => l.IsHeader).Select(l => l.Text));
    }
}
