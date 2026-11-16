using ZiTech.Core.Model;
using ZiTech.Storage;

namespace ZiTech.Tests.Storage;

public sealed class SettingsAndSessionTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "zitech-tests-" + Guid.NewGuid().ToString("N"));

    public SettingsAndSessionTests() => Directory.CreateDirectory(_dir);
    public void Dispose()
    {
        foreach (var f in Directory.GetFiles(_dir, "*", SearchOption.AllDirectories)) File.SetAttributes(f, FileAttributes.Normal);
        Directory.Delete(_dir, true);
    }

    [Fact]
    public void AutosaveToFile_defaults_to_true_and_old_settings_file_is_read()
    {
        Assert.True(new AppSettings().AutosaveToFile);
        var path = Path.Combine(_dir, "old.json");
        File.WriteAllText(path, "{\"AutosaveEnabled\": true, \"AutosaveMinutes\": 5}");
        var s = AppSettings.Load(path);
        Assert.True(s.AutosaveToFile);
        Assert.Equal(5, s.AutosaveMinutes);
        s.AutosaveToFile = false;
        s.Save();
        Assert.False(AppSettings.Load(path).AutosaveToFile);
    }

    [Fact]
    public void Settings_round_trip_and_corrupt_file_gives_defaults()
    {
        var path = Path.Combine(_dir, "settings.json");
        var s = AppSettings.Load(path);
        Assert.Equal(10, s.AutosaveMinutes);
        s.Organization = "ЗАО «Завод»";
        s.Layout.NavigatorWidth = 333;
        s.Extra["catalogs.lastKind"] = "Equipment";
        s.Save();

        var t = AppSettings.Load(path);
        Assert.Equal("ЗАО «Завод»", t.Organization);
        Assert.Equal(333, t.Layout.NavigatorWidth);
        Assert.Equal("Equipment", t.Extra["catalogs.lastKind"]);

        File.WriteAllText(path, "{ не json");
        Assert.Equal("", AppSettings.Load(path).Organization);
    }

    [Fact]
    public void Recent_files_newest_first_limited_and_removable()
    {
        var s = AppSettings.Load(Path.Combine(_dir, "s.json"));
        s.RecentCount = 2;
        var r = new RecentFiles(s);
        r.Touch(Path.Combine(_dir, "a", "1.zit"));
        r.Touch(Path.Combine(_dir, "b", "2.zit"));
        r.Touch(Path.Combine(_dir, "a", "3.zit"));
        Assert.Equal(["3", "2"], r.Items.Select(i => i.Title));
        r.Touch(Path.Combine(_dir, "b", "2.zit"));
        Assert.Equal(["2", "3"], r.Items.Select(i => i.Title));
        Assert.Equal([Path.Combine(_dir, "b"), Path.Combine(_dir, "a")], r.Folders);
        r.Remove(Path.Combine(_dir, "b", "2.zit"));
        Assert.Equal(["3"], r.Items.Select(i => i.Title));
    }

    [Fact]
    public void Second_open_of_same_file_and_readonly_file_are_read_only()
    {
        var locks = Path.Combine(_dir, "locks");
        var file = Path.Combine(_dir, "x.zit");
        File.WriteAllText(file, "x");

        using (var first = DocumentLock.TryAcquire(file, out var reason1, locks))
        {
            Assert.NotNull(first);
            Assert.Null(reason1);
            Assert.Null(DocumentLock.TryAcquire(file, out var reason2, locks));
            Assert.Contains("другой копии", reason2);
        }
        using (var again = DocumentLock.TryAcquire(file, out _, locks))
            Assert.NotNull(again);   // после закрытия файл снова свободен

        File.SetAttributes(file, FileAttributes.ReadOnly);
        Assert.Null(DocumentLock.TryAcquire(file, out var reason3, locks));
        Assert.Contains("только для чтения", reason3);
    }

    [Fact]
    public void Autosave_is_recoverable_only_after_crash()
    {
        var root = Path.Combine(_dir, "Recovery");
        var p = TechProcess.CreateNew();
        p.Info.DocumentDesignation = "Вал";
        var a = new ZitAssets();
        a.Add([1, 2, 3], "png");
        var original = Path.Combine(_dir, "Вал.zit");

        var running = new AutosaveService(root);
        running.SaveNow([
            new OpenDocument(Guid.NewGuid(), original, "Вал", p, a, IsDirty: true),
            new OpenDocument(Guid.NewGuid(), null, "Чистый", TechProcess.CreateNew(), new ZitAssets(), IsDirty: false),
        ]);

        using (var other = new AutosaveService(root))
            Assert.Empty(other.FindRecoverable());          // первая копия жива — не трогаем

        running.SimulateCrash();
        using (var next = new AutosaveService(root))
        {
            var item = Assert.Single(next.FindRecoverable());   // только изменённый документ
            Assert.Equal(original, item.OriginalPath);
            Assert.Equal("Вал", item.Title);
            Assert.Equal("Вал", ZitFile.Load(item.RecoveryPath, out var ra).Info.DocumentDesignation);
            Assert.Single(ra.Names);
            next.DeleteRecoverable();
            Assert.Empty(next.FindRecoverable());
        }

        var clean = new AutosaveService(root);
        clean.SaveNow([new OpenDocument(Guid.NewGuid(), null, "Новый", p, a, true)]);
        clean.Dispose();                                     // нормальный выход — восстанавливать нечего
        using var after = new AutosaveService(root);
        Assert.Empty(after.FindRecoverable());
    }
}
