using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using ZiTech.App.ViewModels;

namespace ZiTech.App.Shell.BuiltIn;

/// <summary>Нижняя панель «Сообщения» — журнал оболочки (<see cref="IShell.Log"/>): импорт, сохранение, ошибки.</summary>
public sealed class MessagesPanelProvider(MainViewModel shell) : IBottomPanelProvider
{
    public string Id => "shell.messages";
    public string Title => "Сообщения";
    public int Order => 100;

    public FrameworkElement Create(PanelContext context)
    {
        var list = new ListView
        {
            ItemsSource = shell.Messages,
            ItemTemplate = (DataTemplate)Application.Current.FindResource("ZsMessageTemplate"),
            BorderThickness = new Thickness(0),
            Background = System.Windows.Media.Brushes.Transparent,
        };
        void Update()
        {
            var n = shell.Messages.Count;
            context.SetTitle(n == 0 ? "Сообщения" : $"Сообщения ({n})");
            if (n > 0) list.ScrollIntoView(shell.Messages[^1]);
        }
        NotifyCollectionChangedEventHandler h = (_, _) => Update();
        shell.Messages.CollectionChanged += h;
        list.Unloaded += (_, _) => shell.Messages.CollectionChanged -= h;
        list.Loaded += (_, _) => { shell.Messages.CollectionChanged -= h; shell.Messages.CollectionChanged += h; Update(); };
        Update();
        return list;
    }
}
