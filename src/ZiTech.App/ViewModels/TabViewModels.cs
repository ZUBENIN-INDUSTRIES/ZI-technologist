using System.Collections.ObjectModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using ZiTech.Storage;

namespace ZiTech.App.ViewModels;

/// <summary>Вкладка «Домой»: последние файлы и папки.</summary>
public sealed partial class HomeViewModel : ObservableObject
{
    private readonly RecentFiles _recent;

    public HomeViewModel(RecentFiles recent)
    {
        _recent = recent;
        _recent.Changed += (_, _) => Refresh();
        Refresh();
    }

    public string Header => "Домой";

    public ObservableCollection<RecentTile> Files { get; } = [];
    public ObservableCollection<RecentFolder> Folders { get; } = [];

    [ObservableProperty] private bool _isEmpty;

    public void Refresh()
    {
        Files.Clear();
        foreach (var i in _recent.Items)
            Files.Add(new RecentTile(i.Path, i.Title, System.IO.Path.GetFileName(i.Path), i.OpenedAt.ToString("dd.MM.yyyy HH:mm")));
        Folders.Clear();
        foreach (var f in _recent.Folders)
            Folders.Add(new RecentFolder(f, System.IO.Path.GetFileName(f.TrimEnd('\\')) is { Length: > 0 } n ? n : f));
        IsEmpty = Files.Count == 0;
    }
}

public sealed record RecentTile(string Path, string Title, string FileName, string When);

public sealed record RecentFolder(string Path, string Name);

/// <summary>Служебная вкладка модуля (настройки, справочники, PDF).</summary>
public sealed class ToolTabViewModel(string id, string header, FrameworkElement content)
{
    public string Id { get; } = id;
    public string Header { get; } = header;
    public FrameworkElement Content { get; } = content;
}

/// <summary>Строка панели «Сообщения».</summary>
public sealed record ShellMessage(DateTime Time, Shell.MessageSeverity Severity, string Text)
{
    public string TimeText => Time.ToString("HH:mm:ss");
}
