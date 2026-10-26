using Wpf.Ui.Controls;

namespace ZiTech.App.Shell.BuiltIn;

/// <summary>Кнопка боковой панели с действием-делегатом.</summary>
public sealed class SidebarItem(string id, string title, SymbolRegular icon, int order, Action<IShell> activate) : ISidebarItemProvider
{
    public string Id => id;
    public string Title => title;
    public SymbolRegular Icon => icon;
    public int Order => order;
    public void Activate(IShell shell) => activate(shell);
}

/// <summary>Встроенные разделы боковой панели (44 px слева): Дерево ТП, Исходные данные, Комплект карт, Справочники, Поиск, Настройки.</summary>
public static class SidebarItems
{
    public static IEnumerable<ISidebarItemProvider> Create(ShellLayout layout, RibbonRegistry registry, IGlobalSearch? search) =>
    [
        new SidebarItem("sidebar.tree", "Дерево ТП", SymbolRegular.TextBulletListTree24, 0, shell =>
        {
            if (shell.ActiveDocument is null) { shell.ShowHome(); return; }
            layout.NavigatorVisible = !layout.NavigatorVisible;
        }),
        new SidebarItem("sidebar.source", "Исходные данные", SymbolRegular.DocumentData24, 10, shell => OpenRootTab(shell, "Исходные данные")),
        new SidebarItem("sidebar.cards", "Комплект карт", SymbolRegular.DocumentMultiple24, 20, shell => OpenRootTab(shell, "Комплект карт")),
        new SidebarItem("sidebar.catalogs", "Справочники", SymbolRegular.Library24, 30, _ => registry.Execute("catalogs.open")),
        new SidebarItem("sidebar.search", "Поиск по справочникам (Ctrl+K)", SymbolRegular.Search24, 40, shell => search?.Open(shell)),
        new SidebarItem("sidebar.settings", "Настройки", SymbolRegular.Settings24, 100, _ => registry.Execute("service.settings")),
    ];

    /// <summary>Выбрать корень ТП и открыть его вкладку редактора с заголовком <paramref name="header"/>.</summary>
    public static void OpenRootTab(IShell shell, string header)
    {
        if (shell.ActiveDocument is not { } doc)
        {
            shell.Dialogs.Info("Сначала откройте или создайте ТП.");
            return;
        }
        doc.SelectedObject = doc.Process;
        EditorTabSelector.SelectInMainWindow(header);
    }
}
