using System.IO;
using ZiTech.Core.Editing;
using ZiTech.Core.Model;
using ZiTech.App.Shell;
using ZiTech.App.ViewModels;
using ZiTech.App.Views.Kompas;
using ZiTech.Kompas;
using ZiTech.Storage;

namespace ZiTech.App.Tests.Kompas;

/// <summary>Разбор текстов КОМПАС и сопоставление с полями ТП — без КОМПАС.</summary>
public class KompasTextTests
{
    [Theory]
    [InlineData("Сталь 45 ГОСТ 1050-2013", "", "Сталь", "45", "ГОСТ 1050-2013")]
    [InlineData("$dКруг 20-h12 ГОСТ 2590-2006;Сталь 45 ГОСТ 1050-2013$", "Круг 20-h12 ГОСТ 2590-2006", "Сталь", "45", "ГОСТ 1050-2013")]
    [InlineData("Сталь 12Х18Н10Т ГОСТ 5632-2014", "", "Сталь", "12Х18Н10Т", "ГОСТ 5632-2014")]
    [InlineData("АМг6 ГОСТ 4784-2019", "", "АМг6", "", "ГОСТ 4784-2019")]
    [InlineData("Бронза БрАЖ9-4 ГОСТ 18175-78", "", "Бронза", "БрАЖ9-4", "ГОСТ 18175-78")]
    [InlineData("Капролон", "", "Капролон", "", "")]
    public void Material_is_split_into_profile_name_grade_standard(string raw, string profile, string name, string grade, string standard)
    {
        Assert.Equal(new KompasMaterial(profile, name, grade, standard), KompasText.ParseMaterial(raw));
    }

    [Theory]
    [InlineData("0,42", 0.42)]
    [InlineData("1.5 кг", 1.5)]
    [InlineData("250 г", 0.25)]
    [InlineData("-", null)]
    [InlineData("", null)]
    public void Mass_from_stamp_in_kg(string raw, double? expected)
    {
        Assert.Equal(expected, KompasText.ParseMass(raw));
    }

    [Fact]
    public void Stamp_text_loses_line_breaks_and_fraction_markup()
    {
        Assert.Equal("Вал ведомый", KompasText.Clean("Вал\r\nведомый "));
        Assert.Equal("Круг 20 / Сталь 45", KompasText.Clean("$dКруг 20;Сталь 45$"));
    }
}

public class KompasImportTests
{
    private static readonly KompasDocInfo Shaft = new(@"C:\cad\078.505.0.0101.00.m3d", "078.505.0.0101.00", "Вал ведомый",
        "Сталь 45 ГОСТ 1050-2013", 1.234);

    [Fact]
    public void Plan_lists_every_field_that_will_change()
    {
        var p = new TechProcess();
        p.Info.ProductName = "Старое";

        var plan = KompasImport.Plan(p, Shaft);

        var byField = plan.Changes.ToDictionary(c => c.Field);
        Assert.Equal(("Старое", "Вал ведомый"), (byField["Изделие: наименование"].OldValue, byField["Изделие: наименование"].NewValue));
        Assert.Equal("078.505.0.0101.00", byField["Изделие: обозначение"].NewValue);
        Assert.Equal("078.505.0.0101.00", byField["ДСЕ: обозначение"].NewValue);
        Assert.Equal("Вал ведомый", byField["ДСЕ: наименование"].NewValue);
        Assert.Equal("1,234", byField["ДСЕ: масса, кг"].NewValue);
        Assert.Equal("Сталь 45 ГОСТ 1050-2013", byField["Материал"].NewValue);
        Assert.Equal("078.505.0.0101.00.m3d", byField["Модель"].NewValue);
    }

    [Fact]
    public void Command_fills_fields_in_one_undoable_step()
    {
        var p = new TechProcess();
        var history = new EditHistory(p);

        history.Execute(KompasImport.Plan(p, Shaft).Command);

        Assert.Equal("078.505.0.0101.00", p.Info.ProductDesignation);
        Assert.Equal("Вал ведомый", p.Info.ProductName);
        Assert.Equal("Вал ведомый", p.Source.Part.Name);
        Assert.Equal(1.234, p.Source.Part.Mass);
        var row = Assert.Single(p.Source.Materials);
        Assert.Equal(("Сталь", "45", "ГОСТ 1050-2013"), (row.Name, row.Grade, row.Standard));
        Assert.Equal(@"C:\cad\078.505.0.0101.00.m3d", Assert.Single(p.Source.Models).OriginalPath);

        history.Undo();

        Assert.Equal("", p.Info.ProductDesignation);
        Assert.Equal("", p.Source.Part.Name);
        Assert.Null(p.Source.Part.Mass);
        Assert.Empty(p.Source.Materials);
        Assert.Empty(p.Source.Models);
        Assert.False(history.CanUndo);
    }

    [Fact]
    public void Existing_material_row_is_updated_and_empty_values_do_not_erase()
    {
        var p = new TechProcess();
        p.Info.ProductName = "Вал";
        var row = new MaterialRow { Name = "Сталь", Grade = "40Х", Standard = "ГОСТ 4543-2016", BlankSize = "Круг 30" };
        p.Source.Materials.Add(row);
        var drawing = new KompasDocInfo(@"C:\cad\vale.cdw", "078.505.0.0101.00", "", "Сталь 45 ГОСТ 1050-2013", null);

        var plan = KompasImport.Plan(p, drawing);
        new EditHistory(p).Execute(plan.Command);

        Assert.DoesNotContain(plan.Changes, c => c.Field == "Изделие: наименование");
        Assert.Equal("Вал", p.Info.ProductName);
        Assert.Same(row, Assert.Single(p.Source.Materials));
        Assert.Equal(("45", "ГОСТ 1050-2013", "Круг 30"), (row.Grade, row.Standard, row.BlankSize));
        Assert.Single(p.Source.Drawings);
    }

    [Fact]
    public void Same_data_again_means_no_changes()
    {
        var p = new TechProcess();
        new EditHistory(p).Execute(KompasImport.Plan(p, Shaft).Command);

        Assert.False(KompasImport.Plan(p, Shaft).HasChanges);
    }
}

public class NullKompasBridgeTests
{
    [Fact]
    public async Task Without_kompas_everything_returns_nothing_and_says_not_found()
    {
        IKompasBridge b = new NullKompasBridge();
        Assert.False(b.IsAvailable);
        Assert.False(await b.ConnectAsync(true));
        Assert.Null(await b.ReadFileAsync(@"C:\nope.m3d"));
        Assert.Null(await b.ExportSheetPngAsync(@"C:\nope.cdw"));
        Assert.Equal("КОМПАС: не найден", b.StatusText);
    }
}

public class KompasPathSettingTests
{
    [Fact]
    public void Bridge_takes_kompas_executable_from_settings_when_the_file_exists()
    {
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "zitech-kompaspath-" + Guid.NewGuid().ToString("N"))).FullName;
        try
        {
            var exe = Path.Combine(dir, "kompas.exe");
            File.WriteAllBytes(exe, []);
            var settings = new AppSettings { KompasPath = exe };
            var services = new Microsoft.Extensions.DependencyInjection.ServiceCollection();
            Microsoft.Extensions.DependencyInjection.ServiceCollectionServiceExtensions.AddSingleton(services, settings);
            services.AddKompas();
            using var sp = Microsoft.Extensions.DependencyInjection.ServiceCollectionContainerBuilderExtensions.BuildServiceProvider(services);

            // Путь задан — КОМПАС считается установленным, даже если ProgID не зарегистрирован.
            var bridge = Assert.IsType<KompasBridge>(Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetRequiredService<IKompasBridge>(sp));
            Assert.True(bridge.IsAvailable);
            Assert.Equal(exe, bridge.ExecutablePath);

            // Настройка читается при каждом обращении; пустой или несуществующий путь — как не задан.
            settings.KompasPath = Path.Combine(dir, "нет.exe");
            Assert.Null(bridge.ExecutablePath);
            settings.KompasPath = "";
            Assert.Null(bridge.ExecutablePath);
        }
        finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
    }
}

internal sealed class FakeKompasBridge(KompasDocInfo? info) : IKompasBridge
{
    public bool IsAvailable => true;
    public bool IsConnected => true;
    public string StatusText => "КОМПАС: подключён";
    public string? LastError => info is null ? "В КОМПАС нет активного документа." : null;
    public event EventHandler? StateChanged { add { } remove { } }
    public Task<bool> ConnectAsync(bool startIfNotRunning) => Task.FromResult(true);
    public Task<KompasDocInfo?> ReadActiveAsync() => Task.FromResult(info);
    public Task<KompasDocInfo?> ReadFileAsync(string path) => Task.FromResult(info);
    public Task<byte[]?> ExportSheetPngAsync(string cdwPath, int dpi = 200) => Task.FromResult<byte[]?>(null);
    public Task OpenInKompasAsync(string path) => Task.CompletedTask;
}

internal sealed class KompasFakeShell(DocumentViewModel doc, bool confirm) : IShell, IDialogService
{
    public List<string> Asked { get; } = [];
    public List<string> Errors { get; } = [];
    public DocumentViewModel? ActiveDocument => doc;
    public event EventHandler? ActiveDocumentChanged { add { } remove { } }
    public IReadOnlyList<DocumentViewModel> Documents => [doc];
    public IDialogService Dialogs => this;
    public DocumentViewModel NewDocument() => throw new NotSupportedException();
    public DocumentViewModel? OpenFile(string path) => throw new NotSupportedException();
    public DocumentViewModel OpenProcess(TechProcess process, ZitAssets assets, string? path, bool markDirty) => throw new NotSupportedException();
    public bool Save(DocumentViewModel d) => false;
    public bool SaveAs(DocumentViewModel d) => false;
    public bool CloseDocument(DocumentViewModel d) => false;
    public void ShowHome() { }
    public void ShowToolTab(string id, string title, Func<System.Windows.FrameworkElement> create) { }
    public void Log(string text, MessageSeverity severity = MessageSeverity.Info) { }
    public SaveChoice AskSave(string documentTitle) => SaveChoice.Cancel;
    public bool Confirm(string text, string title = "") { Asked.Add(text); return confirm; }
    public void Info(string text, string title = "") { }
    public void Error(string text, string title = "") => Errors.Add(text);
    public string? OpenFile(string filter, string? initialFolder = null) => null;
    public string? SaveFile(string filter, string defaultName, string? initialFolder = null) => null;
}

public class KompasControllerTests
{
    private static readonly KompasDocInfo Wheel = new(@"C:\cad\078.505.0.0103.00.cdw", "078.505.0.0103.00", "Колесо", "Сталь 38ХА ГОСТ 4543-2016", 6.4);

    [Fact]
    public async Task Take_data_shows_preview_and_applies_one_undoable_command()
    {
        var doc = new DocumentViewModel(new TechProcess(), new ZitAssets(), null, null, null);
        var shell = new KompasFakeShell(doc, confirm: true);

        Assert.True(await new KompasController(new FakeKompasBridge(Wheel), shell).TakeDataAsync(null));

        Assert.Contains("ДСЕ: масса, кг: 6,4", Assert.Single(shell.Asked));
        Assert.Equal("Колесо", doc.Process.Info.ProductName);
        Assert.Equal("38ХА", doc.Process.Source.Materials[0].Grade);
        doc.History.Undo();
        Assert.Equal("", doc.Process.Info.ProductName);
        Assert.False(doc.History.CanUndo);
    }

    [Fact]
    public async Task Declined_preview_or_read_error_changes_nothing()
    {
        var doc = new DocumentViewModel(new TechProcess(), new ZitAssets(), null, null, null);

        Assert.False(await new KompasController(new FakeKompasBridge(Wheel), new KompasFakeShell(doc, false)).TakeDataAsync(null));
        var failing = new KompasFakeShell(doc, true);
        Assert.False(await new KompasController(new FakeKompasBridge(null), failing).TakeDataAsync(@"C:\x.m3d"));

        Assert.Equal("В КОМПАС нет активного документа.", Assert.Single(failing.Errors));
        Assert.False(doc.History.CanUndo);
        Assert.Equal("", doc.Process.Info.ProductName);
    }
}
