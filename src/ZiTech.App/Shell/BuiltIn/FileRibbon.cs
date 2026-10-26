using System.Windows;
using Wpf.Ui.Controls;
using ZiTech.App.ViewModels;

namespace ZiTech.App.Shell.BuiltIn;

/// <summary>
/// Вкладка «Файл» (первая): Создать, Открыть, Сохранить, Сохранить как, Последние, Печать / экспорт, Настройки, Выход.
/// Горячие клавиши остаются у кнопок «Главной» — здесь те же команды без повторных привязок.
/// </summary>
public sealed class FileRibbonContributor(MainViewModel shell, RibbonRegistry registry) : IRibbonContributor
{
    public IEnumerable<RibbonItem> GetItems()
    {
        const string tab = RibbonTabs.File;
        var has = () => shell.ActiveDocument is not null;
        yield return new RibbonItem(tab, "Документ", "Создать", SymbolRegular.DocumentAdd24, new ShellCommand(() => shell.NewDocument()))
        { Id = "file.new", Order = 0, ToolTip = "Создать новый технологический процесс (Ctrl+N)" };
        yield return new RibbonItem(tab, "Документ", "Открыть", SymbolRegular.FolderOpen24, new ShellCommand(() => shell.OpenWithDialog()))
        { Id = "file.open", Order = 1, ToolTip = "Открыть ТП (.zit) или импортировать файл другой программы (Ctrl+O)" };
        yield return new RibbonItem(tab, "Документ", "Сохранить", SymbolRegular.Save24, new ShellCommand(() => shell.Save(shell.ActiveDocument!), has))
        { Id = "file.save", Order = 2, ToolTip = "Сохранить ТП в его файл .zit (Ctrl+S)" };
        yield return new RibbonItem(tab, "Документ", "Сохранить как", SymbolRegular.SaveCopy24, new ShellCommand(() => shell.SaveAs(shell.ActiveDocument!), has))
        { Id = "file.saveAs", Order = 3, ToolTip = "Сохранить ТП в новый файл .zit (Ctrl+Shift+S)" };
        yield return new RibbonItem(tab, "Документ", "Последние", SymbolRegular.History24, new ShellCommand(shell.ShowHome))
        { Id = "file.recent", Order = 4, ToolTip = "Стартовая страница: последние открытые ТП и папки" };
        yield return new RibbonItem(tab, "Вывод", "Печать / экспорт", SymbolRegular.Print24,
            new ShellCommand(() => registry.Execute("documents.generate"), () => has() && registry.Find("documents.generate") is not null))
        { Id = "file.export", Order = 10, ToolTip = "Сформировать комплект карт в PDF или XLSX для печати (Ctrl+P)" };
        yield return new RibbonItem(tab, "Программа", "Настройки", SymbolRegular.Settings24,
            new ShellCommand(() => registry.Execute("service.settings"), () => registry.Find("service.settings") is not null))
        { Id = "file.settings", Order = 20, ToolTip = "Тема, шрифт, папки, автосохранение, предприятие, КОМПАС" };
        yield return new RibbonItem(tab, "Программа", "Выход", SymbolRegular.ArrowExit20, new ShellCommand(() => Application.Current?.MainWindow?.Close()))
        { Id = "file.exit", Order = 21, ToolTip = "Закрыть программу; несохранённые ТП — с вопросом" };
    }
}
