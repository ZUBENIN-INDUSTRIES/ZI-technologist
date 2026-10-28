using System.IO;
using ZiTech.App.Views.Catalogs;
using ZiTech.Catalogs;

namespace ZiTech.App.Tests.Suggesting;

/// <summary>Окно «Справочники»: ветка «Стандартные (только чтение)», «Копировать в Мои», экспорт только «Мои».</summary>
public sealed class StandardBranchTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "zitech-stdbranch-" + Guid.NewGuid().ToString("N"));
    private readonly SqliteCatalogStore _store;
    private readonly EmbeddedStandardCatalog _standard = new();
    private readonly FakeDialogs _dialogs = new();

    public StandardBranchTests()
    {
        Directory.CreateDirectory(_dir);
        _store = new SqliteCatalogStore(Path.Combine(_dir, "catalogs.db"));
    }

    public void Dispose()
    {
        _store.Dispose();
        try { Directory.Delete(_dir, true); } catch (IOException) { }
    }

    private CatalogsViewModel Vm(CatalogKind kind = CatalogKind.Profession)
    {
        var vm = new CatalogsViewModel(_store, _dialogs, (_, _, _) => null, _standard);
        vm.SelectedKind = vm.Kinds.First(k => k.Kind == kind);
        return vm;
    }

    private static GroupNode StandardRoot(CatalogsViewModel vm) => vm.GroupRoots.Single(r => r.IsStandard);

    [Fact]
    public void Standard_branch_lists_groups_and_records_read_only()
    {
        var vm = Vm();
        Assert.Equal(["Все записи", "Стандартные (только чтение)"], vm.GroupRoots.Select(r => r.Name));
        Assert.NotEmpty(StandardRoot(vm).Children);

        vm.SelectedGroup = StandardRoot(vm);
        Assert.Equal(_standard.Count(CatalogKind.Profession), vm.Items.Count);
        Assert.All(vm.Items, i => Assert.True(i.IsStandard));
        Assert.True(vm.IsStandardBranch);
        Assert.False(vm.CanEdit);

        vm.SelectedGroup = StandardRoot(vm).Children[0];       // группа: только её записи
        Assert.InRange(vm.Items.Count, 1, _standard.Count(CatalogKind.Profession) - 1);
        Assert.All(vm.Items, i => Assert.Equal(StandardRoot(vm).Children[0].Id, GroupOfRoot(vm, i)));
    }

    private long? GroupOfRoot(CatalogsViewModel vm, CatalogItem i) => i.GroupId;

    [Fact]
    public void Standard_record_cannot_be_edited_or_deleted()
    {
        var vm = Vm();
        vm.SelectedGroup = StandardRoot(vm);
        vm.SearchText = "Токарь";
        vm.SelectedItem = vm.Items.First(i => i.Name == "Токарь");
        Assert.True(vm.HasEdit);
        Assert.True(vm.IsCardReadOnly);
        Assert.False(vm.SaveItemCommand.CanExecute(null));
        Assert.False(vm.DeleteItemCommand.CanExecute(null));
        Assert.False(vm.AddItemCommand.CanExecute(null));
        Assert.False(vm.AddGroupCommand.CanExecute(null));

        vm.EditName = "Испорчено";
        vm.SaveItem();
        vm.DeleteItem();
        Assert.Equal(0, _store.Count(CatalogKind.Profession));
        Assert.Equal("Токарь", _standard.Search(CatalogKind.Profession, "Токарь").First().Name);
        Assert.Empty(_dialogs.Errors);
    }

    [Fact]
    public void Copy_to_mine_makes_an_editable_record_in_mine_and_leaves_standard_untouched()
    {
        var vm = Vm();
        vm.SelectedGroup = StandardRoot(vm);
        vm.SearchText = "Токарь";
        var source = vm.Items.First(i => i.Name == "Токарь");
        vm.SelectedItem = source;
        Assert.True(vm.CopyToMineCommand.CanExecute(null));

        vm.CopyToMine();

        var copy = Assert.Single(_store.Search(CatalogKind.Profession, ""));
        Assert.Equal((source.Code, source.Name), (copy.Code, copy.Name));
        Assert.Equal(source.Fields, copy.Fields);
        Assert.False(copy.IsStandard);
        Assert.False(vm.IsStandardBranch);                       // окно перешло в «Мои» и выбрало копию
        Assert.Equal(copy.Id, vm.SelectedItem?.Id);
        Assert.False(vm.IsCardReadOnly);

        vm.EditName = "Токарь-универсал";
        vm.SaveItem();
        Assert.Equal("Токарь-универсал", Assert.Single(_store.Search(CatalogKind.Profession, "")).Name);
        Assert.Equal("Токарь", _standard.Search(CatalogKind.Profession, "Токарь").First().Name);
    }

    [Fact]
    public void Copying_the_same_standard_record_twice_does_not_duplicate_it()
    {
        var vm = Vm();
        vm.SelectedGroup = StandardRoot(vm);
        vm.SearchText = "Токарь";
        vm.SelectedItem = vm.Items.First(i => i.Name == "Токарь");
        vm.CopyToMine();
        vm.SelectedGroup = StandardRoot(vm);
        vm.SearchText = "Токарь";
        vm.SelectedItem = vm.Items.First(i => i.Name == "Токарь");
        vm.CopyToMine();
        Assert.Equal(1, _store.Count(CatalogKind.Profession));
    }

    [Fact]
    public void All_records_show_mine_and_standard_and_standard_ones_stay_read_only()
    {
        var vm = Vm(CatalogKind.Equipment);
        Assert.Equal("Все записи", vm.SelectedGroup?.Name);
        Assert.Equal(_standard.Count(CatalogKind.Equipment), vm.Items.Count);       // «Мои» пусты — видны стандартные станки
        Assert.False(vm.IsEmpty);
        Assert.Contains("Стандарт", vm.Status);

        _store.Save(new CatalogItem(0, CatalogKind.Equipment, null, "1", "Свой станок", []));
        vm.Reload();
        Assert.Equal(_standard.Count(CatalogKind.Equipment) + 1, vm.Items.Count);
        Assert.False(vm.Items[0].IsStandard);                                      // сначала «Мои»

        vm.SelectedItem = vm.Items.First(i => i.IsStandard);
        Assert.True(vm.IsCardReadOnly);
        Assert.False(vm.SaveItemCommand.CanExecute(null));
        Assert.False(vm.DeleteItemCommand.CanExecute(null));
        Assert.True(vm.CopyToMineCommand.CanExecute(null));
        vm.DeleteItem();
        Assert.Equal(_standard.Count(CatalogKind.Equipment) + 1, vm.Items.Count);

        vm.SelectedItem = vm.Items.First(i => !i.IsStandard);                       // своя — правится
        Assert.False(vm.IsCardReadOnly);
        Assert.True(vm.SaveItemCommand.CanExecute(null));

        var empty = new CatalogsViewModel(_store, _dialogs, (_, _, _) => null);     // ни своих, ни стандартных
        empty.SelectedKind = empty.Kinds.First(k => k.Kind == CatalogKind.Profession);
        Assert.True(empty.IsEmpty);
    }

    [Fact]
    public void Export_xlsx_writes_only_mine_even_when_the_standard_branch_is_open()
    {
        _store.Save(new CatalogItem(0, CatalogKind.Profession, null, "99999", "Своя профессия", []));
        var vm = Vm();
        vm.SelectedGroup = StandardRoot(vm);
        var path = Path.Combine(_dir, "out.xlsx");
        _dialogs.SavePaths.Enqueue(path);

        vm.ExportExcel();

        using var other = new SqliteCatalogStore(Path.Combine(_dir, "other.db"));
        var report = CatalogExcel.Import(other, CatalogKind.Profession, path);
        Assert.Equal(1, report.Imported);
        Assert.Equal("Своя профессия", Assert.Single(other.Search(CatalogKind.Profession, "")).Name);
    }
}
