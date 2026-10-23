using System.Windows;
using System.Windows.Controls;
using ZiTech.App.ViewModels;
using ZiTech.Storage;

namespace ZiTech.App.Views.Home;

/// <summary>Стартовая вкладка «Домой»: Создать, Открыть, Импорт, последние ТП и папки.</summary>
public partial class HomeView : UserControl
{
    private readonly MainViewModel _shell;
    private readonly RecentFiles _recent;
    private readonly IReadOnlyList<IProcessImporter> _importers;

    public HomeView(MainViewModel shell, RecentFiles recent, IEnumerable<IProcessImporter> importers)
    {
        _shell = shell;
        _recent = recent;
        _importers = importers.ToList();
        InitializeComponent();
        DataContext = shell.Home;
        // «Импорт из Timeline» — только когда модуль импорта .tdoc зарегистрирован
        ImportButton.Visibility = _importers.Any(i => i.Extensions.Contains(".tdoc")) ? Visibility.Visible : Visibility.Collapsed;
    }

    private void New_Click(object sender, RoutedEventArgs e) => _shell.NewDocument();

    private void Open_Click(object sender, RoutedEventArgs e) => _shell.OpenWithDialog();

    private void Import_Click(object sender, RoutedEventArgs e)
    {
        var tdoc = _importers.First(i => i.Extensions.Contains(".tdoc"));
        var path = _shell.Dialogs.OpenFile($"{tdoc.Name}|{string.Join(";", tdoc.Extensions.Select(x => "*" + x))}");
        if (path is not null) _shell.OpenFile(path);
    }

    private void Tile_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string path }) _shell.OpenFile(path);
    }

    private void Folder_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string path }) _shell.OpenWithDialog(path);
    }

    private void Forget_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string path }) _recent.Remove(path);
    }
}
