using System.Windows;
using System.Windows.Input;
using Wpf.Ui.Controls;
using ZiTech.App.ViewModels;

namespace ZiTech.App.Shell.BuiltIn;

/// <summary>
/// Панель быстрого доступа в заголовке окна (Создать, Открыть, Сохранить | Отменить, Вернуть) и вкладка «Файл»
/// (Сохранить как, Последние, Выход). Каждая команда показана в одном месте; клавиши — у кнопок панели.
/// «Сформировать карты (PDF)» в панель кладёт модуль документов.
/// </summary>
public sealed class FileRibbonContributor(MainViewModel shell) : IRibbonContributor
{
    public IEnumerable<RibbonItem> GetItems()
    {
        const string tab = RibbonTabs.File;
        var has = () => shell.ActiveDocument is not null;

        yield return new RibbonItem(tab, "Документ", "Создать", SymbolRegular.DocumentAdd24, new ShellCommand(() => shell.NewDocument()))
        {
            Id = "file.new", QuickAccess = 0, ToolTip = "Создать новый технологический процесс",
            Gesture = new KeyGesture(Key.N, ModifierKeys.Control),
        };
        yield return new RibbonItem(tab, "Документ", "Открыть", SymbolRegular.FolderOpen24, new ShellCommand(() => shell.OpenWithDialog()))
        {
            Id = "file.open", QuickAccess = 1, ToolTip = "Открыть ТП (.zit) или импортировать файл другой программы",
            Gesture = new KeyGesture(Key.O, ModifierKeys.Control),
        };
        yield return new RibbonItem(tab, "Документ", "Сохранить", SymbolRegular.Save24, new ShellCommand(() => shell.Save(shell.ActiveDocument!), has))
        {
            Id = "file.save", QuickAccess = 2, ToolTip = "Сохранить ТП в его файл .zit",
            Gesture = new KeyGesture(Key.S, ModifierKeys.Control),
        };
        yield return new RibbonItem(tab, "Правка", "Отменить", SymbolRegular.ArrowUndo24,
            new ShellCommand(() => shell.ActiveDocument?.Undo(), () => shell.ActiveDocument is { IsReadOnly: false, History.CanUndo: true }))
        {
            Id = "edit.undo", QuickAccess = 10, ToolTip = "Отменить последнее действие",
            Gesture = new KeyGesture(Key.Z, ModifierKeys.Control),
        };
        yield return new RibbonItem(tab, "Правка", "Вернуть", SymbolRegular.ArrowRedo24,
            new ShellCommand(() => shell.ActiveDocument?.Redo(), () => shell.ActiveDocument is { IsReadOnly: false, History.CanRedo: true }))
        {
            Id = "edit.redo", QuickAccess = 11, ToolTip = "Вернуть отменённое действие",
            Gesture = new KeyGesture(Key.Y, ModifierKeys.Control),
        };

        yield return new RibbonItem(tab, "Документ", "Сохранить как", SymbolRegular.SaveCopy24, new ShellCommand(() => shell.SaveAs(shell.ActiveDocument!), has))
        {
            Id = "file.saveAs", Order = 0, ToolTip = "Сохранить ТП в новый файл .zit",
            Gesture = new KeyGesture(Key.S, ModifierKeys.Control | ModifierKeys.Shift),
        };
        yield return new RibbonItem(tab, "Документ", "Последние", SymbolRegular.History24, new ShellCommand(shell.ShowHome))
        { Id = "file.recent", Order = 1, ToolTip = "Стартовая страница: последние открытые ТП, папки и шаблоны" };
        yield return new RibbonItem(tab, "Программа", "Выход", SymbolRegular.ArrowExit20, new ShellCommand(() => Application.Current?.MainWindow?.Close()))
        { Id = "file.exit", Order = 20, ToolTip = "Закрыть программу; несохранённые ТП — с вопросом" };
    }
}
