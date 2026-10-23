using System.IO;
using Microsoft.Extensions.DependencyInjection;
using ZiTech.App.Views.Catalogs;
using ZiTech.Catalogs;

namespace ZiTech.App.Tests;

public sealed class CatalogsUiTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "zitech-catui-" + Guid.NewGuid().ToString("N"));
    private readonly SqliteCatalogStore _store;
    private readonly FakeDialogs _dialogs = new();

    public CatalogsUiTests()
    {
        Directory.CreateDirectory(_dir);
        _store = new SqliteCatalogStore(Path.Combine(_dir, "catalogs.db"));
    }

    public void Dispose()
    {
        _store.Dispose();
        try { Directory.Delete(_dir, true); } catch (IOException) { }
    }

    private CatalogsViewModel Vm(Func<string, string, string, string?>? prompt = null) =>
        new(_store, _dialogs, prompt ?? ((_, _, _) => null));

    [Fact]
    public void Empty_section_shows_hint_for_every_kind()
    {
        var vm = Vm();
        foreach (var kind in vm.Kinds)
        {
            vm.SelectedKind = kind;
            Assert.True(vm.IsEmpty, kind.Title);
            Assert.Empty(vm.Items);
        }
        Assert.Equal("Справочник пуст — добавьте запись или импортируйте из Excel", vm.EmptyText);
    }

    [Fact]
    public void Card_shows_fields_of_selected_kind_and_saved_record_appears_in_table()
    {
        var vm = Vm();
        vm.SelectedKind = vm.Kinds.First(k => k.Kind == CatalogKind.Equipment);
        vm.AddItem();
        Assert.True(vm.HasEdit);
        Assert.Contains(vm.EditFields, f => f.Def.Key == "MaxRpm");

        vm.EditCode = "16К20";
        vm.EditName = "Станок токарный";
        vm.EditFields.First(f => f.Def.Key == "MaxRpm").Value = "1600";
        vm.SaveItem();

        Assert.False(vm.IsEmpty);
        var row = Assert.Single(vm.Items);
        Assert.Equal("1600", row.Fields["MaxRpm"]);
        Assert.Equal(row.Id, vm.SelectedItem?.Id);
        Assert.Equal(1, _store.Count(CatalogKind.Equipment));
    }

    [Fact]
    public void Saving_without_name_shows_error_and_stores_nothing()
    {
        var vm = Vm();
        vm.AddItem();
        vm.EditCode = "X";
        vm.SaveItem();
        Assert.Single(_dialogs.Errors);
        Assert.Equal(0, _store.Count(vm.SelectedKind.Kind));
    }

    [Fact]
    public void Group_added_through_prompt_becomes_selected_and_filters_new_records()
    {
        var vm = Vm((_, _, _) => "Резцы");
        vm.SelectedKind = vm.Kinds.First(k => k.Kind == CatalogKind.CuttingTool);
        vm.AddGroup();
        Assert.Equal("Резцы", vm.SelectedGroup?.Name);
        vm.AddItem();
        vm.EditName = "Резец проходной";
        vm.SaveItem();
        Assert.Equal(vm.SelectedGroup?.Id, vm.SelectedItem?.GroupId);
    }

    [Fact]
    public void Search_text_filters_table()
    {
        _store.Save(new CatalogItem(0, CatalogKind.Material, null, "1", "Сталь 45", []));
        _store.Save(new CatalogItem(0, CatalogKind.Material, null, "2", "Латунь", []));
        var vm = Vm();
        vm.SelectedKind = vm.Kinds.First(k => k.Kind == CatalogKind.Material);
        Assert.Equal(2, vm.Items.Count);
        vm.SearchText = "лат";
        Assert.Equal(["Латунь"], vm.Items.Select(i => i.Name));
    }

    [Fact]
    public void AddFrom_saves_card_data_once_and_rejects_empty_name()
    {
        var picker = new CatalogPicker(_store, new ServiceCollection().BuildServiceProvider());
        var fields = new Dictionary<string, string> { ["Code"] = "16К20", ["Name"] = "Станок токарный", ["MaxRpm"] = "1600", ["Bogus"] = "x" };

        var a = picker.AddFrom(CatalogKind.Equipment, fields);
        var b = picker.AddFrom(CatalogKind.Equipment, fields);

        Assert.NotNull(a);
        Assert.Equal(a!.Id, b!.Id);
        var saved = Assert.Single(_store.Search(CatalogKind.Equipment, ""));
        Assert.Equal("1600", saved.Fields["MaxRpm"]);
        Assert.False(saved.Fields.ContainsKey("Bogus"));
        Assert.Null(picker.AddFrom(CatalogKind.Equipment, new Dictionary<string, string> { ["Name"] = "  " }));
    }

    [Fact]
    public void Picker_and_suggest_services_are_registered_and_suggest_uses_catalog_and_process_values()
    {
        var services = new ServiceCollection();
        App.ConfigureServices(services, Path.Combine(_dir, "settings.json"));
        services.AddSingleton<ICatalogStore>(_store);   // не трогать настоящий %AppData%
        using var sp = services.BuildServiceProvider();
        Assert.NotNull(sp.GetRequiredService<ICatalogPicker>());
        var suggest = sp.GetRequiredService<ICatalogSuggest>();
        Assert.Equal(["Сталь 20"], suggest.Suggest(CatalogKind.Material, "ст", ["Сталь 20"]));
    }

    [Fact]
    public void Catalogs_view_and_picker_window_load_without_exceptions()
    {
        Exception? error = null;
        var t = new Thread(() =>
        {
            try
            {
                var app = System.Windows.Application.Current ?? new App();
                if (app.Resources.MergedDictionaries.Count == 0) ((App)app).InitializeComponent();
                var vm = Vm();
                var view = new CatalogsView(vm);
                var host = new System.Windows.Window { Content = view, Width = 1100, Height = 650 };
                host.Show();
                host.UpdateLayout();
                foreach (var k in vm.Kinds) { vm.SelectedKind = k; host.UpdateLayout(); }
                vm.AddItem();
                host.UpdateLayout();
                host.Close();
            }
            catch (Exception e) { error = e; }
        });
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
        t.Join();
        Assert.Null(error);
    }
}
