using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using ZiTech.App.Shell;
using ZiTech.App.ViewModels;
using ZiTech.Core.Model;
using ZiTech.Storage;

namespace ZiTech.App.Views.SourceData;

/// <summary>
/// Список файлов «Чертёж» или «3D-модель»: добавить с диска, удалить, посмотреть картинку, открыть внешней программой.
/// Файлы лежат в архиве .zit; добавление и удаление — отменяемые команды (<see cref="AttachmentOps"/>).
/// </summary>
public sealed class AttachmentsViewModel : ObservableObject, IDisposable
{
    private static readonly string[] ImageExtensions = [".png", ".jpg", ".jpeg", ".bmp", ".gif", ".tif", ".tiff"];

    private readonly DocumentViewModel _doc;
    private readonly Func<List<Attachment>> _list;
    private readonly IShell? _shell;
    private readonly Func<string?> _pickFile;
    private readonly Action<string> _openExternal;
    private Attachment? _selected;

    /// <param name="pickFile">Выбор файла на диске (null — отказ); по умолчанию — диалог «Открыть» оболочки.</param>
    /// <param name="openExternal">Открыть файл внешней программой; по умолчанию — оболочка Windows.</param>
    public AttachmentsViewModel(DocumentViewModel doc, Func<List<Attachment>> list, string noun, string filter, IShell? shell,
        Func<string?>? pickFile = null, Action<string>? openExternal = null)
    {
        _doc = doc;
        _list = list;
        _shell = shell;
        Noun = noun;
        _pickFile = pickFile ?? (() => shell?.Dialogs.OpenFile(filter));
        _openExternal = openExternal ?? (path => Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }));
        AddCommand = new ShellCommand(Add, () => CanEdit);
        RemoveCommand = new ShellCommand(Remove, () => CanEdit && Selected is not null);
        OpenCommand = new ShellCommand(OpenExternal, () => Selected is not null);
        Sync();
        _doc.Changed += OnDocChanged;
    }

    /// <summary>«чертёж» / «3D-модель» — для подсказок.</summary>
    public string Noun { get; }

    public ObservableCollection<Attachment> Items { get; } = [];

    public Attachment? Selected
    {
        get => _selected;
        set
        {
            if (SetProperty(ref _selected, value))
            {
                OnPropertyChanged(nameof(Preview));
                OnPropertyChanged(nameof(HasPreview));
                OnPropertyChanged(nameof(PreviewText));
            }
        }
    }

    public bool CanEdit => !_doc.IsReadOnly;
    public bool IsEmpty => Items.Count == 0;
    public ICommand AddCommand { get; }
    public ICommand RemoveCommand { get; }
    public ICommand OpenCommand { get; }

    /// <summary>Картинка выбранного файла (png, jpg, bmp, gif, tif); для остальных форматов — null.</summary>
    public BitmapSource? Preview
    {
        get
        {
            if (Selected is not { } a || !IsImage(a) || !_doc.Assets.Contains(a.FileName)) return null;
            try
            {
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.StreamSource = new MemoryStream(_doc.Assets.Get(a.FileName));
                bmp.EndInit();
                bmp.Freeze();
                return bmp;
            }
            catch (Exception ex) when (ex is NotSupportedException or FileFormatException or InvalidOperationException or IOException)
            {
                return null;
            }
        }
    }

    public bool HasPreview => Preview is not null;

    public string PreviewText => Selected is null
        ? $"Добавьте файл ({Noun}) кнопкой «+»."
        : HasPreview ? "" : "Просмотр этого формата недоступен — откройте файл внешней программой.";

    /// <summary>Добавить файл с диска: содержимое копируется в документ.</summary>
    public void Add()
    {
        if (_pickFile() is not { Length: > 0 } path) return;
        byte[] data;
        try { data = File.ReadAllBytes(path); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _shell?.Dialogs.Error($"Не удалось прочитать файл «{path}»: {ex.Message}");
            return;
        }
        var ext = Path.GetExtension(path);
        var attachment = new Attachment
        {
            Title = Path.GetFileName(path),
            FileName = $"{ZitAssets.AttachmentsFolder}/{Guid.NewGuid():N}{ext.ToLowerInvariant()}",
            OriginalPath = path,
        };
        if (_doc.Execute(AttachmentOps.Add(_doc.Assets, _list(), attachment, data))) Selected = attachment;
    }

    public void Remove()
    {
        if (Selected is not { } a) return;
        var index = Items.IndexOf(a);
        if (!_doc.Execute(AttachmentOps.Remove(_doc.Assets, _list(), a))) return;
        Selected = Items.Count == 0 ? null : Items[Math.Clamp(index, 0, Items.Count - 1)];
    }

    /// <summary>
    /// Открыть выбранный файл программой по умолчанию (копия во временной папке). Расширение копии — из имени
    /// ресурса в архиве, а не из подписи; исполняемые типы не открываются (<see cref="ExternalFiles"/>).
    /// </summary>
    public void OpenExternal()
    {
        if (Selected is not { } a || !_doc.Assets.Contains(a.FileName)) return;
        if (ExternalFiles.IsBlocked(a.FileName))
        {
            _shell?.Dialogs.Error(ExternalFiles.BlockedMessage(a.Title, a.FileName));
            return;
        }
        try
        {
            var dir = Path.Combine(Path.GetTempPath(), "ZI-technologist", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            var path = Path.Combine(dir, ExternalFiles.TempName(a.Title, a.FileName));
            File.WriteAllBytes(path, _doc.Assets.Get(a.FileName));
            _openExternal(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            _shell?.Dialogs.Error($"Не удалось открыть файл «{a.Title}»: {ex.Message}");
        }
    }

    private static bool IsImage(Attachment a) =>
        ImageExtensions.Contains(Path.GetExtension(a.FileName), StringComparer.OrdinalIgnoreCase);

    private void OnDocChanged(object? sender, EventArgs e) => Sync();

    private void Sync()
    {
        var model = _list();
        if (!Items.SequenceEqual(model))
        {
            Items.Clear();
            foreach (var a in model) Items.Add(a);
        }
        if (Selected is not null && !Items.Contains(Selected)) Selected = null;
        OnPropertyChanged(nameof(CanEdit));
        OnPropertyChanged(nameof(IsEmpty));
    }

    public void Dispose() => _doc.Changed -= OnDocChanged;
}
