using System.Windows.Input;

namespace ZiTech.App.Shell;

/// <summary>
/// Простая команда для ленты и меню: доступность пересчитывается WPF автоматически
/// (по <see cref="CommandManager.RequerySuggested"/>; оболочка вызывает его после каждой правки и смены вкладки).
/// </summary>
public sealed class ShellCommand : ICommand
{
    private readonly Action _execute;
    private readonly Func<bool>? _canExecute;

    public ShellCommand(Action execute, Func<bool>? canExecute = null)
    {
        _execute = execute;
        _canExecute = canExecute;
    }

    public event EventHandler? CanExecuteChanged
    {
        add => CommandManager.RequerySuggested += value;
        remove => CommandManager.RequerySuggested -= value;
    }

    public bool CanExecute(object? parameter) => _canExecute?.Invoke() ?? true;

    public void Execute(object? parameter)
    {
        if (CanExecute(parameter)) _execute();
    }

    /// <summary>Попросить WPF перепроверить доступность всех команд.</summary>
    public static void Refresh() => CommandManager.InvalidateRequerySuggested();
}
