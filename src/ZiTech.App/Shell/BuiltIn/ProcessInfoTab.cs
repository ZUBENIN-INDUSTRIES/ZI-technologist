using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using ZiTech.App.ViewModels;
using ZiTech.Core.Editing;
using ZiTech.Core.Model;

namespace ZiTech.App.Shell.BuiltIn;

/// <summary>
/// Встроенная вкладка корня «Информация о ТП». Модуль редакторов может заменить её,
/// зарегистрировав провайдер с тем же <see cref="Id"/> («process.info»).
/// </summary>
public sealed class ProcessInfoTabProvider : IEditorTabProvider
{
    public string Id => "process.info";
    public string Title => "Информация о ТП";
    public int Order => 0;
    public bool AppliesTo(object target) => target is TechProcess;

    public FrameworkElement Create(EditorContext context) =>
        new ProcessInfoView { DataContext = new ProcessInfoViewModel(context.Document) };
}

/// <summary>Поля «Информации о ТП»; каждая правка — команда истории (отменяема).</summary>
public sealed class ProcessInfoViewModel : ObservableObject, IDisposable
{
    private readonly DocumentViewModel _doc;

    public ProcessInfoViewModel(DocumentViewModel doc)
    {
        _doc = doc;
        _doc.Changed += OnChanged;
        _doc.PropertyChanged += OnDocPropertyChanged;
    }

    private ProcessInfo Info => _doc.Process.Info;

    public bool IsReadOnly => _doc.IsReadOnly;

    public string DocumentDesignation { get => Info.DocumentDesignation; set => Set(nameof(ProcessInfo.DocumentDesignation), Info.DocumentDesignation, value); }
    public string ProductDesignation { get => Info.ProductDesignation; set => Set(nameof(ProcessInfo.ProductDesignation), Info.ProductDesignation, value); }
    public string ProductName { get => Info.ProductName; set => Set(nameof(ProcessInfo.ProductName), Info.ProductName, value); }
    public string Organization { get => Info.Organization; set => Set(nameof(ProcessInfo.Organization), Info.Organization, value); }
    public string Note { get => Info.Note; set => Set(nameof(ProcessInfo.Note), Info.Note, value); }

    public string Letter1 { get => Letter(0); set => SetLetter(0, value); }
    public string Letter2 { get => Letter(1); set => SetLetter(1, value); }
    public string Letter3 { get => Letter(2); set => SetLetter(2, value); }

    private string Letter(int i) => i < Info.Letters.Length ? Info.Letters[i] : "";

    private void SetLetter(int i, string value)
    {
        value ??= "";
        if (Letter(i) == value) return;
        var next = new string[3];
        for (var k = 0; k < 3; k++) next[k] = Letter(k);
        next[i] = value.Trim();
        if (!_doc.Execute(ProcessOps.SetProperty(Info, nameof(ProcessInfo.Letters), Info.Letters, next)))
            OnPropertyChanged(string.Empty);
    }

    private void Set(string property, string old, string value)
    {
        value ??= "";
        if (old == value) return;
        if (!_doc.Execute(ProcessOps.SetProperty(Info, property, old, value)))
            OnPropertyChanged(string.Empty);   // правка не принята — вернуть поле
    }

    private void OnChanged(object? sender, EventArgs e) => OnPropertyChanged(string.Empty);

    private void OnDocPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(DocumentViewModel.IsReadOnly)) OnPropertyChanged(nameof(IsReadOnly));
    }

    public void Dispose()
    {
        _doc.Changed -= OnChanged;
        _doc.PropertyChanged -= OnDocPropertyChanged;
    }
}
