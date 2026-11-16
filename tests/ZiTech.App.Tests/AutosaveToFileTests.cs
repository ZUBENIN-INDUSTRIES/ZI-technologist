using System.IO;
using ZiTech.App.Shell;
using ZiTech.App.ViewModels;
using ZiTech.Core.Editing;
using ZiTech.Core.Model;
using ZiTech.Storage;

namespace ZiTech.App.Tests;

[Collection(WpfCollection.Name)]
public sealed class AutosaveToFileTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "zitech-autosave-" + Guid.NewGuid().ToString("N"));
    private readonly FakeDialogs _dialogs = new();
    private readonly AppSettings _settings;
    private readonly AutosaveService _autosave;
    private readonly MainViewModel _shell;

    public AutosaveToFileTests()
    {
        Directory.CreateDirectory(_dir);
        _settings = AppSettings.Load(Path.Combine(_dir, "settings.json"));
        _autosave = new AutosaveService(Path.Combine(_dir, "Recovery"));
        _shell = new MainViewModel(_settings, new RecentFiles(_settings), _autosave, [], _dialogs, Path.Combine(_dir, "Locks"));
    }

    public void Dispose()
    {
        foreach (var d in _shell.Documents) d.Dispose();
        _autosave.Dispose();
        Directory.Delete(_dir, true);
    }

    private static void SetDesignation(DocumentViewModel d, string v) =>
        d.Execute(ProcessOps.SetProperty(d.Process.Info, nameof(ProcessInfo.DocumentDesignation), d.Process.Info.DocumentDesignation, v));

    private DocumentViewModel SavedDoc(out string path)
    {
        var doc = _shell.NewDocument();
        path = Path.Combine(_dir, "a.zit");
        _dialogs.SavePaths.Enqueue(path);
        Assert.True(_shell.Save(doc));
        return doc;
    }

    [Fact]
    public void Tick_saves_dirty_document_with_path_and_keeps_undo()
    {
        var doc = SavedDoc(out var path);
        SetDesignation(doc, "Вал-1");
        Assert.True(doc.IsDirty);

        var snapshot = _shell.AutosaveTick().ToList();

        Assert.False(doc.IsDirty);
        Assert.Equal("Вал-1", ZitFile.Load(path, out _).Info.DocumentDesignation);
        Assert.DoesNotContain(snapshot, d => d.IsDirty);
        Assert.Contains(_shell.Messages, m => m.Text.Contains("Сохранено автоматически"));
        doc.History.Undo();
        Assert.NotEqual("Вал-1", doc.Process.Info.DocumentDesignation);
    }

    [Fact]
    public void Tick_does_not_save_document_without_path_and_asks_nothing()
    {
        var doc = _shell.NewDocument();
        SetDesignation(doc, "Новый");

        var snapshot = _shell.AutosaveTick().ToList();

        Assert.True(doc.IsDirty);
        Assert.Null(doc.FilePath);
        Assert.Contains(snapshot, d => d.IsDirty);       // копия восстановления
        Assert.Empty(_dialogs.SavePaths);
        Assert.Empty(Directory.GetFiles(_dir, "*.zit"));
    }

    [Fact]
    public void Tick_respects_setting_off()
    {
        var doc = SavedDoc(out var path);
        _settings.AutosaveToFile = false;
        SetDesignation(doc, "Вал-2");
        _shell.AutosaveTick();
        Assert.True(doc.IsDirty);
        Assert.NotEqual("Вал-2", ZitFile.Load(path, out _).Info.DocumentDesignation);
    }

    [Fact]
    public void Write_failure_is_reported_quietly_and_retried()
    {
        var doc = SavedDoc(out var path);
        SetDesignation(doc, "Вал-3");
        using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            _shell.AutosaveTick();                        // не должно бросить
        }
        Assert.True(doc.IsDirty);
        Assert.Empty(_dialogs.Errors);
        Assert.Contains(_shell.Messages, m => m.Severity == MessageSeverity.Warning);
        Assert.Equal("Вал-3", doc.Process.Info.DocumentDesignation);

        _shell.AutosaveTick();                            // файл свободен — повтор
        Assert.False(doc.IsDirty);
        Assert.Equal("Вал-3", ZitFile.Load(path, out _).Info.DocumentDesignation);
    }
}
