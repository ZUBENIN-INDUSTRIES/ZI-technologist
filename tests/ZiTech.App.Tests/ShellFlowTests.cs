using System.IO;
using ZiTech.App.Shell;
using ZiTech.App.ViewModels;
using ZiTech.Core.Editing;
using ZiTech.Core.Model;
using ZiTech.Storage;

namespace ZiTech.App.Tests;

/// <summary>Диалоги-заглушки: ответы задаются тестом, вопросы записываются.</summary>
internal sealed class FakeDialogs : IDialogService
{
    public Queue<SaveChoice> SaveAnswers { get; } = new();
    public Queue<string?> SavePaths { get; } = new();
    public List<string> Asked { get; } = [];
    public List<string> Errors { get; } = [];
    public List<string> Infos { get; } = [];

    public SaveChoice AskSave(string documentTitle) { Asked.Add(documentTitle); return SaveAnswers.Dequeue(); }
    public bool Confirm(string text, string title = "") => true;
    public void Info(string text, string title = "") => Infos.Add(text);
    public void Error(string text, string title = "") => Errors.Add(text);
    public string? OpenFile(string filter, string? initialFolder = null) => null;
    public string? SaveFile(string filter, string defaultName, string? initialFolder = null) => SavePaths.Dequeue();
}

internal sealed class FakeImporter : IProcessImporter
{
    public string Name => "Пример (*.tdoc)";
    public IReadOnlyList<string> Extensions => [".tdoc"];
    public ImportResult Import(string path)
    {
        var p = TechProcess.CreateNew();
        p.Info.DocumentDesignation = "Импорт";
        return new ImportResult(p, new ZitAssets(), ["Эскиз 2 не прочитан"]);
    }
}

public sealed class ShellFlowTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "zitech-app-tests-" + Guid.NewGuid().ToString("N"));
    private readonly FakeDialogs _dialogs = new();
    private readonly AppSettings _settings;
    private readonly RecentFiles _recent;
    private readonly AutosaveService _autosave;

    public ShellFlowTests()
    {
        Directory.CreateDirectory(_dir);
        _settings = AppSettings.Load(Path.Combine(_dir, "settings.json"));
        _recent = new RecentFiles(_settings);
        _autosave = new AutosaveService(Path.Combine(_dir, "Recovery"));
    }

    private readonly List<MainViewModel> _shells = [];

    public void Dispose()
    {
        foreach (var d in _shells.SelectMany(s => s.Documents)) d.Dispose();
        _autosave.Dispose();
        Directory.Delete(_dir, true);
    }

    private MainViewModel NewShell()
    {
        var shell = new MainViewModel(_settings, _recent, _autosave, [new FakeImporter()], _dialogs, Path.Combine(_dir, "Locks"));
        _shells.Add(shell);
        return shell;
    }

    private static void SetDesignation(DocumentViewModel d, string value) =>
        d.Execute(ProcessOps.SetProperty(d.Process.Info, nameof(ProcessInfo.DocumentDesignation), d.Process.Info.DocumentDesignation, value));

    [Fact]
    public void New_edit_undo_redo_save_as_close_and_reopen_keeps_values()
    {
        var shell = NewShell();
        var doc = shell.NewDocument();
        Assert.Equal("Новая технология", doc.Header);
        Assert.Equal(4, doc.Process.Cards.Cards.Count);

        SetDesignation(doc, "АБВГ.1");
        Assert.Equal("АБВГ.1 •", doc.Header);
        doc.Undo();
        Assert.Equal("Новая технология", doc.Header);
        doc.Redo();

        var path = Path.Combine(_dir, "Вал.zit");
        _dialogs.SavePaths.Enqueue(path);
        Assert.True(shell.Save(doc));                     // без пути — «Сохранить как»
        Assert.Equal("АБВГ.1", doc.Header);
        Assert.Equal(path, _recent.Items[0].Path);

        Assert.True(shell.CloseDocument(doc));            // не изменён — без вопроса
        Assert.Empty(_dialogs.Asked);

        var again = shell.OpenFile(path)!;
        Assert.Equal("АБВГ.1", again.Process.Info.DocumentDesignation);
        Assert.False(again.IsReadOnly);
    }

    [Fact]
    public void Closing_dirty_document_asks_yes_no_cancel()
    {
        var shell = NewShell();
        var doc = shell.NewDocument();
        SetDesignation(doc, "X");

        _dialogs.SaveAnswers.Enqueue(SaveChoice.Cancel);
        Assert.False(shell.CloseDocument(doc));
        Assert.Contains(doc, shell.Documents);

        _dialogs.SaveAnswers.Enqueue(SaveChoice.Discard);
        Assert.True(shell.CloseDocument(doc));
        Assert.DoesNotContain(doc, shell.Documents);
        Assert.Equal(["X", "X"], _dialogs.Asked);
    }

    [Fact]
    public void Exit_asks_for_each_dirty_document_and_can_be_cancelled()
    {
        var shell = NewShell();
        var a = shell.NewDocument();
        var b = shell.NewDocument();
        shell.NewDocument();                               // не изменён — не спрашивает
        SetDesignation(a, "A");
        SetDesignation(b, "B");

        _dialogs.SaveAnswers.Enqueue(SaveChoice.Discard);
        _dialogs.SaveAnswers.Enqueue(SaveChoice.Cancel);
        Assert.False(shell.ConfirmExit());
        Assert.Equal(["A", "B"], _dialogs.Asked);
    }

    [Fact]
    public void Second_copy_opens_read_only_and_editing_is_blocked()
    {
        var path = Path.Combine(_dir, "ro.zit");
        ZitFile.Save(path, TechProcess.CreateNew(), new ZitAssets());
        var first = NewShell().OpenFile(path)!;
        var second = NewShell().OpenFile(path)!;          // как другая копия программы

        Assert.False(first.IsReadOnly);
        Assert.True(second.IsReadOnly);
        SetDesignation(second, "нельзя");
        Assert.Equal("Новая технология", second.Process.Info.DocumentDesignation);
        Assert.Single(_dialogs.Infos);
    }

    [Fact]
    public void Missing_recent_file_is_reported_and_removed()
    {
        var gone = Path.Combine(_dir, "нет.zit");
        _recent.Touch(gone);
        var shell = NewShell();
        Assert.Null(shell.OpenFile(gone));
        Assert.Single(_dialogs.Errors);
        Assert.Empty(_recent.Items);
    }

    [Fact]
    public void Importer_result_opens_as_unsaved_dirty_tab_with_warnings_logged()
    {
        var src = Path.Combine(_dir, "old.tdoc");
        File.WriteAllText(src, "x");
        var shell = NewShell();
        Assert.Contains("*.tdoc", shell.OpenFilter);

        var doc = shell.OpenFile(src)!;
        Assert.Null(doc.FilePath);
        Assert.True(doc.IsDirty);
        Assert.Contains(shell.Messages, m => m.Text.Contains("Эскиз 2 не прочитан"));
    }
}
