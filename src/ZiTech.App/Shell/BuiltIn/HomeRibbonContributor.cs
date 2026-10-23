using System.Windows.Input;
using Wpf.Ui.Controls;
using ZiTech.App.ViewModels;

namespace ZiTech.App.Shell.BuiltIn;

/// <summary>Вкладка «Главная»: Создать, Открыть, Сохранить ▾ (Сохранить как), Домой, Отменить, Повторить.</summary>
public sealed class HomeRibbonContributor(MainViewModel shell) : IRibbonContributor
{
    public IEnumerable<RibbonItem> GetItems()
    {
        const string tab = RibbonTabs.Home;
        var saveAs = new RibbonItem(tab, "Файл", "Сохранить как…", SymbolRegular.SaveCopy24,
            new ShellCommand(() => shell.SaveAs(shell.ActiveDocument!), () => shell.ActiveDocument is not null))
        {
            Id = "home.saveAs",
            ToolTip = "Сохранить ТП в новый файл .zit",
            Gesture = new KeyGesture(Key.S, ModifierKeys.Control | ModifierKeys.Shift),
        };
        yield return new RibbonItem(tab, "Файл", "Создать", SymbolRegular.DocumentAdd24, new ShellCommand(() => shell.NewDocument()))
        {
            Id = "home.new", Order = 0, ToolTip = "Создать новый технологический процесс", Gesture = new KeyGesture(Key.N, ModifierKeys.Control),
        };
        yield return new RibbonItem(tab, "Файл", "Открыть", SymbolRegular.FolderOpen24, new ShellCommand(() => shell.OpenWithDialog()))
        {
            Id = "home.open", Order = 1, ToolTip = "Открыть ТП (.zit) или импортировать файл другой программы", Gesture = new KeyGesture(Key.O, ModifierKeys.Control),
        };
        yield return new RibbonItem(tab, "Файл", "Сохранить", SymbolRegular.Save24,
            new ShellCommand(() => shell.Save(shell.ActiveDocument!), () => shell.ActiveDocument is not null))
        {
            Id = "home.save", Order = 2, ToolTip = "Сохранить ТП", Gesture = new KeyGesture(Key.S, ModifierKeys.Control),
            MenuItems = [saveAs],
        };
        yield return new RibbonItem(tab, "Файл", "Домой", SymbolRegular.Home24, new ShellCommand(shell.ShowHome))
        {
            Id = "home.home", Order = 3, ToolTip = "Стартовая страница: последние ТП и папки",
        };
        yield return new RibbonItem(tab, "Правка", "Отменить", SymbolRegular.ArrowUndo24,
            new ShellCommand(() => shell.ActiveDocument?.Undo(), () => shell.ActiveDocument is { IsReadOnly: false, History.CanUndo: true }))
        {
            Id = "home.undo", Order = 10, ToolTip = "Отменить последнее действие", Gesture = new KeyGesture(Key.Z, ModifierKeys.Control),
        };
        yield return new RibbonItem(tab, "Правка", "Повторить", SymbolRegular.ArrowRedo24,
            new ShellCommand(() => shell.ActiveDocument?.Redo(), () => shell.ActiveDocument is { IsReadOnly: false, History.CanRedo: true }))
        {
            Id = "home.redo", Order = 11, ToolTip = "Повторить отменённое действие", Gesture = new KeyGesture(Key.Y, ModifierKeys.Control),
        };
    }
}
