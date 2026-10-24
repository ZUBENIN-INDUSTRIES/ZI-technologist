using CommunityToolkit.Mvvm.ComponentModel;
using ZiTech.Core.Editing;
using ZiTech.Core.Model;
using ZiTech.Storage;

namespace ZiTech.App.ViewModels;

/// <summary>
/// Открытый документ (вкладка): владеет <see cref="TechProcess"/>, <see cref="ZitAssets"/>, <see cref="EditHistory"/>,
/// путём файла и флагом «только чтение». Все изменения модели — через <see cref="Execute"/>.
/// </summary>
public sealed partial class DocumentViewModel : ObservableObject, IDisposable
{
    private DocumentLock? _lock;
    private object _selectedObject;

    public DocumentViewModel(TechProcess process, ZitAssets assets, string? filePath, DocumentLock? fileLock, string? readOnlyReason)
    {
        Process = process;
        Assets = assets;
        History = new EditHistory(process);
        _filePath = filePath;
        _lock = fileLock;
        _readOnlyReason = readOnlyReason;
        _selectedObject = process;
        History.Changed += OnHistoryChanged;
    }

    /// <summary>Постоянный Id вкладки (для автосохранения).</summary>
    public Guid TabId { get; } = Guid.NewGuid();

    public TechProcess Process { get; }
    /// <summary>
    /// Картинки эскизов и вложения документа. Менять — только командой через <see cref="Execute"/>
    /// (Do добавляет байты, Undo убирает) или с последующим <c>History.MarkDirty()</c>: сами по себе изменения
    /// <see cref="ZitAssets"/> не помечают документ «•» и не попадают в отмену.
    /// </summary>
    public ZitAssets Assets { get; }
    public EditHistory History { get; }

    /// <summary>Путь к .zit; null — ещё не сохранялся.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Header), nameof(ToolTip))]
    private string? _filePath;

    /// <summary>Почему документ только для чтения (null — правка разрешена).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsReadOnly))]
    private string? _readOnlyReason;

    /// <summary>Правка заблокирована; «Сохранить как» доступно.</summary>
    public bool IsReadOnly => ReadOnlyReason is not null;

    /// <summary>Есть несохранённые изменения.</summary>
    public bool IsDirty => History.IsDirty;

    /// <summary>Подпись вкладки — обозначение ТД (или имя файла).</summary>
    public string Title
    {
        get
        {
            var d = Process.Info.DocumentDesignation.Trim();
            if (d.Length > 0) return d;
            return FilePath is null ? TechProcess.NewDesignation : System.IO.Path.GetFileNameWithoutExtension(FilePath);
        }
    }

    /// <summary>Заголовок вкладки с «•» у изменённого.</summary>
    public string Header => IsDirty ? Title + " •" : Title;

    public string ToolTip => FilePath ?? "Не сохранён";

    /// <summary>
    /// Выбранный в навигаторе объект: <see cref="TechProcess"/> (корень) или <see cref="ProcessNode"/>.
    /// Редактор в центре показывает вкладки для него.
    /// </summary>
    public object SelectedObject
    {
        get => _selectedObject;
        set
        {
            if (ReferenceEquals(_selectedObject, value)) return;
            _selectedObject = value;
            OnPropertyChanged();
        }
    }

    /// <summary>Модель изменилась (правка, отмена, повтор, сохранение) — перечитать то, что показываете.</summary>
    public event EventHandler? Changed;

    /// <summary>Вызывается оболочкой, когда пользователь пытается править документ «только для чтения».</summary>
    internal Action<string>? ReadOnlyNotifier { get; set; }

    /// <summary>
    /// Выполнить правку через историю (с отменой). Документ только для чтения — правка не выполняется,
    /// пользователь получает сообщение, результат false. Ошибка команды (<see cref="InvalidOperationException"/>)
    /// тоже показывается и даёт false.
    /// </summary>
    public bool Execute(IEditCommand command)
    {
        if (IsReadOnly)
        {
            ReadOnlyNotifier?.Invoke("ТП открыт только для чтения. Чтобы править, сохраните копию: «Сохранить как».");
            return false;
        }
        try
        {
            History.Execute(command);
            return true;
        }
        catch (InvalidOperationException ex)
        {
            ReadOnlyNotifier?.Invoke(ex.Message);
            return false;
        }
    }

    public void Undo()
    {
        if (!IsReadOnly) History.Undo();
    }

    public void Redo()
    {
        if (!IsReadOnly) History.Redo();
    }

    /// <summary>Сменить файл и блокировку после «Сохранить как»; снимает «только чтение».</summary>
    internal void Rebind(string path, DocumentLock? newLock)
    {
        _lock?.Dispose();
        _lock = newLock;
        FilePath = path;
        ReadOnlyReason = null;
    }

    private void OnHistoryChanged(object? sender, EventArgs e)
    {
        // Выбранный узел мог исчезнуть (удаление, отмена вставки) — вернуться к корню.
        if (_selectedObject is ProcessNode n && Process.Find(n.Id) is null)
            SelectedObject = Process;
        OnPropertyChanged(nameof(IsDirty));
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(Header));
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Dispose()
    {
        History.Changed -= OnHistoryChanged;
        _lock?.Dispose();
        _lock = null;
    }
}
