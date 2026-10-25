using ZiTech.Catalogs;
using ZiTech.Core.Model;
using ZiTech.Storage;

namespace ZiTech.Tests.Catalogs;

public sealed class NextOperationAdvisorTests
{
    private static readonly NextOperationAdvisor Advisor = new(TestStandardData.Catalog());

    private static Operation Op(string name, string code = "") => new() { Name = name, Code = code };

    [Fact]
    public void After_matches_rule_roots_by_name_start_or_word_start()
    {
        var hint = Assert.Single(Advisor.After(Op("Токарно-винторезная")));
        Assert.Equal(new NextOperationHint("Слесарная", "0108", "снять заусенцы"), hint);
        Assert.Equal("Контрольная", Assert.Single(Advisor.After(Op("СЛЕСАРНАЯ"))).Name);
        Assert.Empty(Advisor.After(Op("Сверлильная")));
    }

    [Fact]
    public void Review_skips_advice_already_followed_later_and_dismissed()
    {
        var turning = Op("Токарная", "4110");
        var milling = Op("Фрезерная", "4260");
        var p = new TechProcess { Children = { turning, milling } };

        var advice = Advisor.Review(p);
        Assert.Equal([turning.Id, milling.Id], advice.Select(a => a.AfterOperationId));
        Assert.All(advice, a => Assert.Equal("Слесарная", a.Hint.Name));
        Assert.Equal($"{milling.Id}:Слесарная", advice[1].Key);

        var fitting = Op("Слесарная (снять заусенцы)");
        p.Children.Add(fitting);
        var after = Assert.Single(Advisor.Review(p));      // слесарная стоит дальше обеих — остался совет к ней самой
        Assert.Equal(fitting.Id, after.AfterOperationId);
        Assert.Equal("Контрольная", after.Hint.Name);

        p.DismissedAdvice.Add(after.Key);
        Assert.Empty(Advisor.Review(p));
    }

    [Fact]
    public void Review_counts_operation_with_same_code_as_followed()
    {
        var p = new TechProcess { Children = { Op("Слесарная"), Op("ОТК", "0200") } };
        Assert.Empty(Advisor.Review(p));
    }

    [Fact]
    public void DismissedAdvice_survives_zit_and_old_file_without_it_opens_empty()
    {
        var dir = Path.Combine(Path.GetTempPath(), "zitech-adv-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var p = TechProcess.CreateNew();
            p.DismissedAdvice.Add("x:Слесарная");
            var path = Path.Combine(dir, "a.zit");
            ZitFile.Save(path, p, new ZitAssets());
            Assert.Equal(["x:Слесарная"], ZitFile.Load(path, out _).DismissedAdvice);

            var old = TechProcess.CreateNew();
            var oldPath = Path.Combine(dir, "old.zit");
            ZitFile.Save(oldPath, old, new ZitAssets());
            using (var zip = System.IO.Compression.ZipFile.Open(oldPath, System.IO.Compression.ZipArchiveMode.Update))
            {
                var e = zip.GetEntry("process.json")!;
                string json;
                using (var r = new StreamReader(e.Open())) json = r.ReadToEnd();
                var node = System.Text.Json.Nodes.JsonNode.Parse(json)!;
                Assert.True(node["process"]!.AsObject().Remove("dismissedAdvice"));
                e.Delete();
                using var w = new StreamWriter(zip.CreateEntry("process.json").Open());
                w.Write(node.ToJsonString());
            }
            Assert.Empty(ZitFile.Load(oldPath, out _).DismissedAdvice);
        }
        finally { Directory.Delete(dir, true); }
    }

    private static readonly NextOperationAdvisor Alternatives = new(new EmbeddedStandardCatalog([new("n.json", """
        { "kind": "NextOperation", "source": "тест", "groups": [ { "name": "П", "items": [
          { "name": "После отрезки — обработка", "fields": { "After": "Отрезн", "Suggest": "Токарная; Фрезерная", "SuggestCode": "4110; 4260", "Why": "обработать заготовку" } } ] } ] }
        """)]));

    [Fact]
    public void Rule_with_alternatives_offers_all_and_is_followed_by_any_of_them()
    {
        Assert.Equal([new NextOperationHint("Токарная", "4110", "обработать заготовку"), new NextOperationHint("Фрезерная", "4260", "обработать заготовку")],
            Alternatives.After(Op("Отрезная")));

        Assert.Empty(Alternatives.Review(new TechProcess { Children = { Op("Отрезная"), Op("Токарная") } }));
        Assert.Empty(Alternatives.Review(new TechProcess { Children = { Op("Отрезная"), Op("Фрезерная") } }));

        var cut = Op("Отрезная");
        var open = Alternatives.Review(new TechProcess { Children = { cut, Op("Сверлильная") } });
        Assert.Equal(["Токарная", "Фрезерная"], open.Select(a => a.Hint.Name));
        Assert.Equal($"{cut.Id}:Фрезерная", open[1].Key);
    }
}
