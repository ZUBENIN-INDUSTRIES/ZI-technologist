using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using ZiTech.App.Shell;
using ZiTech.Core.Model;
using ZiTech.Storage;

namespace ZiTech.App.ViewModels;

/// <summary>
/// Модель главного окна и реализация <see cref="IShell"/>: вкладки (Домой, документы, служебные),
/// открытие/сохранение/закрытие, сообщения, автосохранение.
/// </summary>
public sealed partial class MainViewModel : ObservableObject, IShell
{
    private readonly AppSettings _settings;
    private readonly RecentFiles _recent;
    private readonly AutosaveService _autosave;
    private readonly IReadOnlyList<IProcessImporter> _importers;
    private readonly string? _lockFolder;

    public MainViewModel(AppSettings settings, RecentFiles recent, AutosaveService autosave,
        IEnumerable<IProcessImporter> importers, IDialogService dialogs)
        : this(settings, recent, autosave, importers, dialogs, null) { }

    /// <param name="lockFolder">Папка блокировок документов (для тестов); null — по умолчанию.</param>
    internal MainViewModel(AppSettings settings, RecentFiles recent, AutosaveService autosave,
        IEnumerable<IProcessImporter> importers, IDialogService dialogs, string? lockFolder)
    {
        _settings = settings;
        _recent = recent;
        _autosave = autosave;
        _importers = importers.ToList();
        _lockFolder = lockFolder;
        Dialogs = dialogs;
        Home = new HomeViewModel(recent);
        Tabs.Add(Home);
        _selectedTab = Home;
    }

    public IDialogService Dialogs { get; }
    public AppSettings Settings => _settings;
    public HomeViewModel Home { get; }

    /// <summary>Вкладки окна: <see cref="HomeViewModel"/>, <see cref="DocumentViewModel"/>, <see cref="ToolTabViewModel"/>.</summary>
    public ObservableCollection<object> Tabs { get; } = [];

    /// <summary>Сообщения для нижней панели.</summary>
    public ObservableCollection<ShellMessage> Messages { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ActiveDocument), nameof(WindowTitle), nameof(WindowTitleToolTip))]
    private object? _selectedTab;

    /// <summary>Правая панель окна документа развёрнута.</summary>
    public bool RightPanelVisible
    {
        get => _settings.Layout.RightPanelVisible;
        set { _settings.Layout.RightPanelVisible = value; OnPropertyChanged(); ShellCommand.Refresh(); }
    }

    /// <summary>Вкладка правой панели по умолчанию — «Документация» (предпросмотр карт).</summary>
    public const string DefaultRightPanelTab = "documents.preview";

    /// <summary>Id выбранной вкладки правой панели; помнится в настройках между запусками.</summary>
    public string RightPanelTab
    {
        get => _settings.Layout.RightPanelTab ?? DefaultRightPanelTab;
        set
        {
            if (_settings.Layout.RightPanelTab == value) return;
            _settings.Layout.RightPanelTab = value;
            OnPropertyChanged();
        }
    }

    /// <summary>Развернуть правую панель на вкладке <paramref name="panelId"/>.</summary>
    public void ShowRightPanel(string panelId)
    {
        RightPanelTab = panelId;
        RightPanelVisible = true;
    }

    /// <summary>Нижняя панель окна документа развёрнута.</summary>
    public bool BottomPanelVisible
    {
        get => _settings.Layout.BottomPanelVisible;
        set { _settings.Layout.BottomPanelVisible = value; OnPropertyChanged(); ShellCommand.Refresh(); }
    }

    /// <summary>
    /// «Подсказочный маршрут» внизу окна документа (Сервис → Вид, крестик на полосе). Выбор сразу пишется в settings.json.
    /// </summary>
    public bool ShowWorkflowGuide
    {
        get => _settings.ShowWorkflowGuide;
        set
        {
            if (_settings.ShowWorkflowGuide == value) return;
            _settings.ShowWorkflowGuide = value;
            try { _settings.Save(); }
            catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException) { }
            OnPropertyChanged();
            ShellCommand.Refresh();
        }
    }

    public DocumentViewModel? ActiveDocument => SelectedTab as DocumentViewModel;

    public IReadOnlyList<DocumentViewModel> Documents => Tabs.OfType<DocumentViewModel>().ToList();

    public event EventHandler? ActiveDocumentChanged;

    /// <summary>Заголовок окна: имя файла (<c>Вал.zit — ZI-technologist</c>) или название несохранённого ТП.</summary>
    public string WindowTitle => ActiveDocument is { } d
        ? $"{(d.FilePath is { } path ? System.IO.Path.GetFileName(path) : d.Title)} — ZI-technologist"
        : "ZI-technologist";

    /// <summary>Подсказка к заголовку: полный путь файла (null — документа нет или он не сохранён).</summary>
    public string? WindowTitleToolTip => ActiveDocument?.FilePath;

    partial void OnSelectedTabChanged(object? value)
    {
        ActiveDocumentChanged?.Invoke(this, EventArgs.Empty);
        ShellCommand.Refresh();
    }

    // ── Открытие ──

    /// <summary>Фильтр диалога «Открыть»: все поддерживаемые, .zit, затем каждый импортёр.</summary>
    public string OpenFilter
    {
        get
        {
            var all = new[] { "*" + ZitFile.Extension }.Concat(_importers.SelectMany(i => i.Extensions).Select(e => "*" + e));
            var parts = new List<string> { $"Все поддерживаемые|{string.Join(";", all)}", ZitFile.DialogFilter };
            parts.AddRange(_importers.Select(i => $"{i.Name}|{string.Join(";", i.Extensions.Select(e => "*" + e))}"));
            return string.Join("|", parts);
        }
    }

    public DocumentViewModel NewDocument() => Add(new DocumentViewModel(TechProcess.CreateNew(), new ZitAssets(), null, null, null));

    /// <summary>Диалог «Открыть» (Ctrl+O).</summary>
    public void OpenWithDialog(string? folder = null)
    {
        var path = Dialogs.OpenFile(OpenFilter, folder ?? DefaultFolder);
        if (path is not null) OpenFile(path);
    }

    public DocumentViewModel? OpenFile(string path)
    {
        path = Path.GetFullPath(path);
        var open = Documents.FirstOrDefault(d => string.Equals(d.FilePath, path, StringComparison.OrdinalIgnoreCase));
        if (open is not null)
        {
            SelectedTab = open;
            return open;
        }
        if (!File.Exists(path))
        {
            Dialogs.Error($"Файл не найден:\n{path}\n\nОн удалён из списка последних.");
            _recent.Remove(path);
            SaveSettings();
            return null;
        }

        var ext = Path.GetExtension(path).ToLowerInvariant();
        try
        {
            if (ext == ZitFile.Extension)
            {
                var process = ZitFile.Load(path, out var assets);
                var fileLock = DocumentLock.TryAcquire(path, out var reason, _lockFolder);
                var doc = Add(new DocumentViewModel(process, assets, path, fileLock, reason));
                if (reason is not null) Log($"«{doc.Title}»: {reason}", MessageSeverity.Warning);
                Touch(doc);
                return doc;
            }

            var importer = _importers.FirstOrDefault(i => i.Extensions.Contains(ext));
            if (importer is null)
            {
                Dialogs.Error($"Формат файла «{Path.GetFileName(path)}» не поддерживается.");
                return null;
            }
            var r = importer.Import(path);
            var imported = OpenProcess(r.Process, r.Assets, null, markDirty: true);
            foreach (var w in r.Warnings) Log($"Импорт «{Path.GetFileName(path)}»: {w}", MessageSeverity.Warning);
            Log($"Импортирован «{Path.GetFileName(path)}» ({importer.Name}). Сохраните его как .zit.");
            return imported;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            Dialogs.Error($"Не удалось открыть «{Path.GetFileName(path)}».\n\n{ex.Message}");
            Log($"Ошибка открытия «{path}»: {ex.Message}", MessageSeverity.Error);
            return null;
        }
    }

    public DocumentViewModel OpenProcess(TechProcess process, ZitAssets assets, string? path, bool markDirty)
    {
        DocumentLock? fileLock = null;
        string? reason = null;
        if (path is not null) fileLock = DocumentLock.TryAcquire(path, out reason, _lockFolder);
        var doc = Add(new DocumentViewModel(process, assets, path, fileLock, reason));
        if (markDirty) doc.History.MarkDirty();
        return doc;
    }

    private DocumentViewModel Add(DocumentViewModel doc)
    {
        doc.ReadOnlyNotifier = text => Dialogs.Info(text);
        doc.PropertyChanged += (_, e) =>
        {
            if (ReferenceEquals(doc, ActiveDocument) && e.PropertyName is nameof(DocumentViewModel.FilePath) or nameof(DocumentViewModel.Title))
            {
                OnPropertyChanged(nameof(WindowTitle));
                OnPropertyChanged(nameof(WindowTitleToolTip));
            }
        };
        doc.Changed += (_, _) => ShellCommand.Refresh();
        Tabs.Add(doc);
        SelectedTab = doc;
        return doc;
    }

    // ── Сохранение ──

    public bool Save(DocumentViewModel doc)
    {
        if (doc.FilePath is null || doc.IsReadOnly) return SaveAs(doc);
        return WriteTo(doc, doc.FilePath);
    }

    public bool SaveAs(DocumentViewModel doc)
    {
        var folder = doc.FilePath is not null ? Path.GetDirectoryName(doc.FilePath) : DefaultFolder;
        var name = SafeFileName(doc.Title) + ZitFile.Extension;
        var path = Dialogs.SaveFile(ZitFile.DialogFilter, name, folder);
        if (path is null) return false;
        path = Path.GetFullPath(path);
        if (!path.EndsWith(ZitFile.Extension, StringComparison.OrdinalIgnoreCase)) path += ZitFile.Extension;

        var other = Documents.FirstOrDefault(d => !ReferenceEquals(d, doc) && string.Equals(d.FilePath, path, StringComparison.OrdinalIgnoreCase));
        if (other is not null)
        {
            Dialogs.Error($"Файл «{Path.GetFileName(path)}» открыт в другой вкладке. Закройте её или выберите другое имя.");
            return false;
        }

        DocumentLock? newLock = null;
        if (!string.Equals(path, doc.FilePath, StringComparison.OrdinalIgnoreCase) || doc.IsReadOnly)
        {
            newLock = DocumentLock.TryAcquire(path, out var reason, _lockFolder);
            if (newLock is null)
            {
                Dialogs.Error($"Нельзя сохранить в «{Path.GetFileName(path)}»: {reason}");
                return false;
            }
        }
        if (!WriteTo(doc, path))
        {
            newLock?.Dispose();
            return false;
        }
        if (newLock is not null) doc.Rebind(path, newLock);
        return true;
    }

    private bool WriteTo(DocumentViewModel doc, string path, bool quiet = false)
    {
        try
        {
            ZitFile.Save(path, doc.Process, doc.Assets);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            if (quiet)
            {
                Log($"Автосохранение «{path}» не удалось, повторим позже: {ex.Message}", MessageSeverity.Warning);
                return false;
            }
            Dialogs.Error($"Не удалось сохранить «{Path.GetFileName(path)}». Прежний файл не изменён.\n\n{ex.Message}");
            Log($"Ошибка сохранения «{path}»: {ex.Message}", MessageSeverity.Error);
            return false;
        }
        doc.History.MarkSaved();
        Touch(doc, path);
        Log(quiet ? $"Сохранено автоматически: {path}" : $"Сохранено: {path}");
        return true;
    }

    private void Touch(DocumentViewModel doc, string? path = null)
    {
        path ??= doc.FilePath;
        if (path is null) return;
        _recent.Touch(path, doc.Title);
        SaveSettings();
    }

    // ── Закрытие ──

    public bool CloseDocument(DocumentViewModel doc)
    {
        if (doc.IsDirty)
        {
            SelectedTab = doc;
            switch (Dialogs.AskSave(doc.Title))
            {
                case SaveChoice.Cancel: return false;
                case SaveChoice.Save when !Save(doc): return false;
            }
        }
        var i = Tabs.IndexOf(doc);
        Tabs.Remove(doc);
        doc.Dispose();
        if (ReferenceEquals(SelectedTab, doc) || SelectedTab is null)
            SelectedTab = Tabs.Count > 0 ? Tabs[Math.Clamp(i - 1, 0, Tabs.Count - 1)] : null;
        if (Tabs.Count == 0) ShowHome();
        return true;
    }

    /// <summary>Закрыть любую вкладку (документ — с вопросом).</summary>
    public void CloseTab(object tab)
    {
        if (tab is DocumentViewModel d) { CloseDocument(d); return; }
        var i = Tabs.IndexOf(tab);
        Tabs.Remove(tab);
        if (tab is ToolTabViewModel { Content: IDisposable disp }) disp.Dispose();
        if (SelectedTab is null || ReferenceEquals(SelectedTab, tab))
            SelectedTab = Tabs.Count > 0 ? Tabs[Math.Clamp(i - 1, 0, Tabs.Count - 1)] : null;
        if (Tabs.Count == 0) ShowHome();
    }

    /// <summary>Выход: вопрос по каждому изменённому документу. false — пользователь отменил выход.</summary>
    public bool ConfirmExit()
    {
        foreach (var doc in Documents.Where(d => d.IsDirty))
        {
            SelectedTab = doc;
            switch (Dialogs.AskSave(doc.Title))
            {
                case SaveChoice.Cancel: return false;
                case SaveChoice.Save when !Save(doc): return false;
            }
        }
        _settings.OpenDocuments = Documents.Where(d => d.FilePath is not null).Select(d => d.FilePath!).ToList();
        foreach (var d in Documents) d.Dispose();
        SaveSettings();
        return true;
    }

    // ── Прочее ──

    public void ShowHome()
    {
        if (!Tabs.Contains(Home)) Tabs.Insert(0, Home);
        Home.Refresh();
        SelectedTab = Home;
    }

    public void ShowToolTab(string id, string title, Func<FrameworkElement> create)
    {
        var tab = Tabs.OfType<ToolTabViewModel>().FirstOrDefault(t => t.Id == id);
        if (tab is null)
        {
            tab = new ToolTabViewModel(id, title, create());
            Tabs.Add(tab);
        }
        SelectedTab = tab;
    }

    public void Log(string text, MessageSeverity severity = MessageSeverity.Info) =>
        Messages.Add(new ShellMessage(DateTime.Now, severity, text));

    /// <summary>
    /// Сохранить в свои файлы изменённые документы с путём (не «только для чтения») — без диалогов.
    /// Сбой записи — сообщение и повтор на следующем тике. Документы без пути не трогаются (для них — копия восстановления).
    /// </summary>
    public void AutosaveToFiles()
    {
        foreach (var doc in Documents.ToList())
        {
            if (!doc.IsDirty || doc.IsReadOnly || doc.FilePath is null) continue;
            WriteTo(doc, doc.FilePath, quiet: true);
        }
    }

    /// <summary>Тик автосохранения: файлы (если включено), затем снимки для папки восстановления.</summary>
    public IEnumerable<OpenDocument> AutosaveTick()
    {
        if (_settings.AutosaveToFile) AutosaveToFiles();
        return AutosaveSnapshot();
    }

    /// <summary>Снимки изменённых документов для автосохранения.</summary>
    public IEnumerable<OpenDocument> AutosaveSnapshot() =>
        Documents.Select(d => new OpenDocument(d.TabId, d.FilePath, d.Title, d.Process, d.Assets, d.IsDirty)).ToList();

    /// <summary>После аварийного закрытия: предложить восстановить автосохранённые документы.</summary>
    public void OfferRecovery()
    {
        var items = _autosave.FindRecoverable();
        if (items.Count == 0) return;
        var list = string.Join("\n", items.Select(i => $"• {i.Title} ({i.SavedAt:dd.MM.yyyy HH:mm})"));
        if (Dialogs.Confirm($"Программа была закрыта аварийно. Найдены автосохранённые документы:\n\n{list}\n\nВосстановить их?", "Восстановление"))
        {
            foreach (var i in items)
            {
                try
                {
                    var p = ZitFile.Load(i.RecoveryPath, out var a);
                    var doc = OpenProcess(p, a, i.OriginalPath is not null && File.Exists(i.OriginalPath) ? i.OriginalPath : null, markDirty: true);
                    Log($"Восстановлен «{doc.Title}» из автосохранения {i.SavedAt:dd.MM.yyyy HH:mm}.");
                }
                catch (Exception ex) when (ex is IOException or InvalidDataException)
                {
                    Log($"Не удалось восстановить «{i.Title}»: {ex.Message}", MessageSeverity.Error);
                }
            }
        }
        _autosave.DeleteRecoverable();
    }

    private string DefaultFolder =>
        _settings.DefaultFolder is { Length: > 0 } f && Directory.Exists(f)
            ? f
            : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);

    private void SaveSettings()
    {
        try { _settings.Save(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log($"Не удалось записать настройки: {ex.Message}", MessageSeverity.Warning);
        }
    }

    private static string SafeFileName(string s)
    {
        foreach (var c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
        return s.Trim().Length > 0 ? s.Trim() : "ТП";
    }
}
