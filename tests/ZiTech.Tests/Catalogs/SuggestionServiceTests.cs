using ZiTech.Catalogs;
using ZiTech.Core.Model;

namespace ZiTech.Tests.Catalogs;

public sealed class SuggestionServiceTests : CatalogTestBase
{
    private sealed class History(params string[] values) : IFieldHistory
    {
        public IReadOnlyList<string> Recent(string fieldKey) => values;
    }

    private SuggestionService Service(IFieldHistory? history = null, SqliteCatalogStore? mine = null)
    {
        var std = TestStandardData.Catalog();
        return new SuggestionService(mine ?? Open(), std, new NextOperationAdvisor(std), history);
    }

    private static readonly SuggestContext NoProcess = new(null, null);

    [Fact]
    public void Tok_in_profession_gives_Tokar_first()
    {
        var s = Service().Suggest(FieldKeys.WorkerProfession, "Ток", NoProcess);
        Assert.Equal("Токарь", s[0].Text);
        Assert.Equal("19149", s[0].Code);
        Assert.Equal(SuggestionSource.Standard, s[0].Source);
        Assert.True(s[0].Item!.IsStandard);
        Assert.Contains(s, x => x.Text == "Токарь-карусельщик");
    }

    [Fact]
    public void Code_4110_in_operation_code_gives_Tokarnaya()
    {
        var first = Service().Suggest(FieldKeys.OperationCode, "4110", NoProcess)[0];
        Assert.Equal("4110", first.Text);
        Assert.Equal("Токарная", first.Item!.Name);
        Assert.Equal("Токарная", first.Detail);
        Assert.Equal("Токарная", Service().Suggest(FieldKeys.OperationName, "411", NoProcess)[0].Text);
    }

    [Fact]
    public void Sources_go_process_then_mine_then_standard_and_duplicates_keep_earlier_source()
    {
        var mine = Open();
        mine.Save(Item(CatalogKind.Profession, "19149", "ТОКАРЬ"));
        mine.Save(Item(CatalogKind.Profession, "", "Токарь-универсал"));
        var p = new TechProcess { Children = { new Operation { Name = "Токарная", Workers = { new Worker { Profession = "Токарь-расточник" } } } } };
        var s = Service(mine: mine).Suggest(FieldKeys.WorkerProfession, "ток", new SuggestContext(p, null));

        Assert.Equal(
            [("Токарь-расточник", SuggestionSource.Process), ("ТОКАРЬ", SuggestionSource.Mine), ("Токарь-универсал", SuggestionSource.Mine),
             ("Токарь-карусельщик", SuggestionSource.Standard)],
            s.Select(x => (x.Text, x.Source)));
        Assert.False(s[1].Item!.IsStandard);
    }

    [Fact]
    public void Search_ignores_case_and_yo_and_matches_word_start()
    {
        var mine = Open();
        mine.Save(Item(CatalogKind.Material, "", "Сталь жёлтая"));
        var s = Service(mine: mine);
        Assert.Equal("Сталь жёлтая", Assert.Single(s.Suggest(FieldKeys.MaterialName, "ЖЕЛТ", NoProcess)).Text);
        Assert.Equal("Токарно-винторезная", Assert.Single(s.Suggest(FieldKeys.OperationName, "винт", NoProcess)).Text);
    }

    [Fact]
    public void Limit_is_respected_and_no_match_gives_nothing()
    {
        Assert.Equal(2, Service().Suggest(FieldKeys.OperationName, "", NoProcess, limit: 2).Count);
        Assert.Empty(Service().Suggest(FieldKeys.OperationName, "Ъъъ", NoProcess));
    }

    [Fact]
    public void Previous_operation_puts_advice_first_with_badge()
    {
        var prev = new Operation { Name = "Токарная", Code = "4110" };
        var s = Service().Suggest(FieldKeys.OperationName, "", new SuggestContext(null, null, prev));
        Assert.Equal("Слесарная", s[0].Text);
        Assert.Equal("0108", s[0].Code);
        Assert.Equal("обычно после Токарной", s[0].Badge);
        Assert.Equal("Слесарная", s[0].Item?.Name);
        Assert.Single(s, x => x.Text == "Слесарная");
        Assert.All(s.Skip(1), x => Assert.Null(x.Badge));
    }

    [Fact]
    public void Model_field_takes_model_from_catalog_item_and_keeps_distinct_models()
    {
        var s = Service().Suggest(FieldKeys.EquipmentModel, "16к", NoProcess);
        Assert.Equal(["16К20", "16К20Ф3"], s.Select(x => x.Text));
        Assert.Equal("1600", s[0].Item!.Fields["MaxRpm"]);
        Assert.Equal(2, Service().Suggest(FieldKeys.EquipmentName, "станок", NoProcess).Count);
    }

    [Fact]
    public void Tooling_field_uses_catalog_of_target_tooling_kind()
    {
        var mine = Open();
        mine.Save(Item(CatalogKind.Coolant, "", "Эмульсия 5%"));
        mine.Save(Item(CatalogKind.CuttingTool, "", "Эльборовый резец"));
        var s = Service(mine: mine).Suggest(FieldKeys.ToolingName, "э", new SuggestContext(null, new Tooling { Kind = ToolingKind.Coolant }));
        Assert.Equal("Эмульсия 5%", Assert.Single(s).Text);
    }

    [Fact]
    public void Blank_size_offers_standard_series_for_target_shape_in_numeric_order()
    {
        var row = new MaterialRow { Shape = BlankShape.Round };
        var s = Service().Suggest(FieldKeys.BlankSize, "", new SuggestContext(null, row));
        Assert.Equal(["45", "48", "50", "52"], s.Select(x => x.Text));
        Assert.Equal(["50", "52"], Service().Suggest(FieldKeys.BlankSize, "5", new SuggestContext(null, row)).Select(x => x.Text));
    }

    [Fact]
    public void History_only_field_uses_process_values_and_recent_values()
    {
        var p = new TechProcess { Children = { new Operation { Name = "Токарная", Workshop = "Цех 3" } } };
        var s = Service(new History("Цех 12", "цех 3", "Участок 1")).Suggest(FieldKeys.OperationWorkshop, "цех", new SuggestContext(p, null));
        Assert.Equal([("Цех 3", SuggestionSource.Process), ("Цех 12", SuggestionSource.Mine)], s.Select(x => (x.Text, x.Source)));
    }

    [Fact]
    public void Worker_profession_puts_typical_profession_of_its_operation_first()
    {
        var worker = new Worker();
        var p = new TechProcess { Children = { new Operation { Name = "Фрезерная", Workers = { worker } } } };
        var s = Service().Suggest(FieldKeys.WorkerProfession, "", new SuggestContext(p, worker));
        Assert.Equal("Фрезеровщик", s[0].Text);
        Assert.NotNull(s[0].Badge);
    }

    [Fact]
    public void Every_field_key_has_catalog_or_history_and_story_10_fields_are_covered()
    {
        string[] story10 =
        [
            FieldKeys.OperationName, FieldKeys.OperationCode, FieldKeys.OperationWorkshop, FieldKeys.OperationSection, FieldKeys.OperationWorkplace,
            FieldKeys.WorkerProfession, FieldKeys.WorkerProfessionCode, FieldKeys.WorkerGrade, FieldKeys.EquipmentName, FieldKeys.EquipmentModel,
            FieldKeys.EquipmentCode, FieldKeys.ToolingName, FieldKeys.ToolingDesignation, FieldKeys.ToolingStandard, FieldKeys.MaterialGrade,
            FieldKeys.BlankCode, FieldKeys.BlankSize, FieldKeys.MaterialUnit, FieldKeys.SignerName, FieldKeys.ProcessProductDesignation,
            FieldKeys.ProcessNote, FieldKeys.ProcessOrganization,
        ];
        Assert.All(story10, k => Assert.Contains(k, FieldKeys.All));
        Assert.All(FieldKeys.All, k => Assert.True(FieldKeys.KindOf(k) is not null || FieldKeys.UsesHistory(k), k));
        Assert.Equal(CatalogKind.Profession, FieldKeys.KindOf(FieldKeys.WorkerProfession));
        Assert.Equal(CatalogKind.MeasuringTool, FieldKeys.KindOf(FieldKeys.ToolingName, new Tooling { Kind = ToolingKind.MeasuringTool }));
        Assert.Equal(FieldKeys.CodeField, FieldKeys.CatalogField(FieldKeys.OperationCode));
        Assert.Equal("Model", FieldKeys.CatalogField(FieldKeys.EquipmentModel));
        Assert.Null(FieldKeys.CatalogField(FieldKeys.OperationName));
    }

    [Fact]
    public void Real_embedded_data_answers_brief_examples_when_present()
    {
        var std = new EmbeddedStandardCatalog();
        var s = new SuggestionService(Open(), std, new NextOperationAdvisor(std));
        if (std.Count(CatalogKind.Profession) > 0)
            Assert.Equal("Токарь", s.Suggest(FieldKeys.WorkerProfession, "Ток", NoProcess)[0].Text);
        if (std.Search(CatalogKind.Operation, "").Any(i => i.Code == "4110"))
            Assert.Equal("Токарная", s.Suggest(FieldKeys.OperationCode, "4110", NoProcess)[0].Item!.Name);
    }

    [Fact]
    public void Step_text_offers_templates_of_operation_step_kind()
    {
        var std = new EmbeddedStandardCatalog(TestStandardData.All().Append(new("StepTemplate.json", """
            { "kind": "StepTemplate", "source": "ГОСТ 3.1702-79 (тест)", "groups": [ { "name": "Переходы", "items": [
              { "name": "Точить поверхность", "fields": { "Text": "Точить поверхность {D}", "StepKind": "turning", "Keyword": "Точить" } },
              { "name": "Точить торец (фреза)", "fields": { "Text": "Точить торец фрезой", "StepKind": "milling" } },
              { "name": "Контроль", "fields": { "Text": "Точность проверить", "StepKind": "" } } ] } ] }
            """)));
        var step = new Step();
        var p = new TechProcess { Children = { new Operation { Name = "Токарная", Code = "4110", Children = { step } } } };
        var s = new SuggestionService(Open(), std, new NextOperationAdvisor(std)).Suggest(FieldKeys.StepText, "Точ", new SuggestContext(p, step));
        Assert.Equal(["Точить поверхность {D}", "Точность проверить"], s.Select(x => x.Text));
    }

    [Fact]
    public void Step_text_offers_templates_for_all_operations_in_turning_operation()
    {
        var std = new EmbeddedStandardCatalog();
        var step = new Step();
        var p = new TechProcess { Children = { new Operation { Name = "Токарная", Code = "4110", Children = { step } } } };
        var s = new SuggestionService(Open(), std, new NextOperationAdvisor(std)).Suggest(FieldKeys.StepText, "Уст", new SuggestContext(p, step));
        Assert.Contains(s, x => x.Text.StartsWith("Установить заготовку", StringComparison.Ordinal));
    }
}
