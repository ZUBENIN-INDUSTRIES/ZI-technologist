using System.IO;
using ZiTech.App.ViewModels;
using ZiTech.App.Views.GlobalSearch;
using ZiTech.Catalogs;
using ZiTech.Core.Model;
using ZiTech.Storage;

namespace ZiTech.App.Tests.Shell;

/// <summary>Ctrl+K: поиск по всем справочникам (свои + стандартные) и вставка в выбранный объект.</summary>
public sealed class GlobalSearchTests : IDisposable
{
    private const string Standard = """
        { "kind": "Operation", "source": "КТО", "groups": [ { "name": "Резание", "items": [
          { "code": "4110", "name": "Токарная" }, { "code": "4260", "name": "Фрезерная" } ] } ] }
        """;
    private const string Professions = """
        { "kind": "Profession", "source": "ОК 016-94", "groups": [ { "name": "Станочники", "items": [
          { "code": "19149", "name": "Токарь", "fields": { "Grade": "2–6" } } ] } ] }
        """;
    private const string Machines = """
        { "kind": "Equipment", "source": "Паспорта", "groups": [ { "name": "Токарные", "items": [
          { "code": "16", "name": "Станок токарно-винторезный", "fields": { "Model": "16К20", "MaxRpm": "1600", "MaxPowerKw": "11" } } ] } ] }
        """;

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "zitech-gs-" + Guid.NewGuid().ToString("N"));
    private readonly SqliteCatalogStore _store;
    private readonly GlobalSearchModel _model;
    private readonly DocumentViewModel _doc = new(TechProcess.CreateNew(), new ZitAssets(), null, null, null);

    public GlobalSearchTests()
    {
        Directory.CreateDirectory(_dir);
        _store = new SqliteCatalogStore(Path.Combine(_dir, "catalogs.db"));
        _store.Save(new CatalogItem(0, CatalogKind.Profession, null, "99999", "Токарь-расточник (мой)", []));
        var std = new EmbeddedStandardCatalog([new("Operation.json", Standard), new("Profession.json", Professions), new("Equipment.json", Machines)]);
        _model = new GlobalSearchModel(_store, std);
    }

    public void Dispose()
    {
        _doc.Dispose();
        _store.Dispose();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { Directory.Delete(_dir, true); } catch (IOException) { }
    }

    [Fact]
    public void Search_finds_in_all_catalogs_mine_first_then_standard()
    {
        var hits = _model.Search("ток");
        Assert.Equal(["Токарь-расточник (мой)", "Токарная", "Токарь", "Станок токарно-винторезный"], hits.Select(h => h.Item.Name));
        Assert.Equal("Мои", hits[0].SourceLabel);
        Assert.Equal("Стандарт", hits[1].SourceLabel);
        Assert.Equal(CatalogKind.Operation, _model.Search("4110").Single().Kind);
    }

    [Fact]
    public void Enter_on_operation_sets_name_and_code_of_selected_operation_in_one_undo_step()
    {
        var op = new Operation { Number = "005" };
        _doc.Process.Children.Add(op);
        var hit = _model.Search("4110").Single();
        Assert.True(GlobalSearchModel.CanApply(hit, op));
        Assert.Null(GlobalSearchModel.Apply(hit, op, _doc));
        Assert.Equal(("Токарная", "4110"), (op.Name, op.Code));
        _doc.Undo();
        Assert.Equal(("", ""), (op.Name, op.Code));
    }

    [Fact]
    public void Enter_on_machine_adds_equipment_and_on_profession_adds_worker_to_operation()
    {
        var step = new Step();
        var op = new Operation { Number = "005", Children = { step } };
        _doc.Process.Children.Add(op);

        var machine = _model.Search("16К20").Single();
        Assert.Null(GlobalSearchModel.Apply(machine, step, _doc));          // переход — в его операцию
        var e = Assert.Single(op.Equipment);
        Assert.Equal(("16", "Станок токарно-винторезный", "16К20", 1600.0), (e.Code, e.Name, e.Model, e.MaxSpindleRpm));

        var prof = _model.Search("19149").Single();
        Assert.Null(GlobalSearchModel.Apply(prof, op, _doc));
        var w = Assert.Single(op.Workers);
        Assert.Equal(("19149", "Токарь"), (w.ProfessionCode, w.Profession));

        Assert.False(GlobalSearchModel.CanApply(machine, _doc.Process));
        Assert.NotNull(GlobalSearchModel.Apply(machine, _doc.Process, _doc));   // не подходит — сообщение, без правки
    }
}
