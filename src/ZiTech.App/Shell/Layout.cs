namespace ZiTech.App.Shell;

/// <summary>
/// Общее для окон документов состояние раскладки, которое не хранится в настройках: показано ли дерево ТП
/// (кнопка «Дерево ТП» боковой панели). Размеры панелей — в <see cref="ZiTech.Storage.WindowLayout"/>.
/// </summary>
/// <remarks>
/// Выбора «Компоновка» больше нет (история 11): старый ключ <c>layout.preset</c> в <see cref="ZiTech.Storage.AppSettings.Extra"/>
/// читается вместе с настройками и ничего не меняет.
/// </remarks>
public sealed class ShellLayout
{
    /// <summary>Дерево ТП показано (кнопка «Дерево ТП» боковой панели прячет и возвращает его; не сохраняется).</summary>
    public bool NavigatorVisible
    {
        get => _navigatorVisible;
        set
        {
            if (_navigatorVisible == value) return;
            _navigatorVisible = value;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    private bool _navigatorVisible = true;

    /// <summary>Раскладка сменилась — окна документов перечитывают видимость дерева.</summary>
    public event EventHandler? Changed;
}
