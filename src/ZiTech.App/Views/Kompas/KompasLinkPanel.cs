using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Shapes;
using ZiTech.App.Shell;
using ZiTech.App.ViewModels;
using ZiTech.Kompas;

namespace ZiTech.App.Views.Kompas;

/// <summary>
/// Нижняя панель «Связь с КОМПАС» (Id <c>kompas.link</c>): состояние подключения, кнопка «Подключить» и последние
/// действия с КОМПАС (сообщения оболочки, начинающиеся с «КОМПАС»).
/// </summary>
internal sealed class KompasLinkPanelProvider(IKompasBridge bridge, KompasController kompas, MainViewModel shell) : IBottomPanelProvider
{
    public const string PanelId = "kompas.link";
    public const int MaxActions = 50;

    public string Id => PanelId;
    public string Title => "Связь с КОМПАС";
    public int Order => 110;

    /// <summary>Последние действия с КОМПАС (новые внизу).</summary>
    public static IReadOnlyList<ShellMessage> Actions(IEnumerable<ShellMessage> messages) =>
        messages.Where(m => m.Text.StartsWith("КОМПАС", StringComparison.Ordinal)).TakeLast(MaxActions).ToList();

    public FrameworkElement Create(PanelContext context)
    {
        var root = new DockPanel { LastChildFill = true };

        var head = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(4, 2, 0, 6) };
        var dot = new Ellipse { Width = 9, Height = 9, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
        var status = new TextBlock { VerticalAlignment = VerticalAlignment.Center, FontWeight = FontWeights.SemiBold };
        var connect = new Button
        {
            Content = "Подключить",
            Margin = new Thickness(16, 0, 0, 0),
            Padding = new Thickness(12, 3, 12, 3),
            ToolTip = "Подключиться к запущенному КОМПАС-3D или запустить его",
        };
        connect.Click += (_, _) => kompas.ConnectAsync().Forget(shell);
        head.Children.Add(dot);
        head.Children.Add(status);
        head.Children.Add(connect);
        DockPanel.SetDock(head, Dock.Top);
        root.Children.Add(head);

        var list = new ListView
        {
            ItemTemplate = (DataTemplate)Application.Current.FindResource("ZsMessageTemplate"),
            BorderThickness = new Thickness(0),
            Background = System.Windows.Media.Brushes.Transparent,
        };
        var empty = new TextBlock
        {
            Text = "Действий с КОМПАС в этом сеансе ещё не было. Команды — на вкладке ленты «КОМПАС».",
            Margin = new Thickness(4),
            TextWrapping = TextWrapping.Wrap,
        };
        empty.SetResourceReference(TextBlock.ForegroundProperty, "Zs.Muted");
        var body = new Grid();
        body.Children.Add(list);
        body.Children.Add(empty);
        root.Children.Add(body);

        void UpdateStatus()
        {
            status.Text = bridge.StatusText;
            connect.Visibility = bridge.IsAvailable && !bridge.IsConnected ? Visibility.Visible : Visibility.Collapsed;
            dot.SetResourceReference(Shape.FillProperty, bridge.IsConnected ? "Zs.Success" : bridge.IsAvailable ? "Zs.TextSecondary" : "Zs.Warning");
            status.SetResourceReference(TextBlock.ForegroundProperty, bridge.IsConnected ? "Zs.Success" : "Zs.Text");
        }
        void UpdateList()
        {
            var items = Actions(shell.Messages);
            list.ItemsSource = items;
            empty.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            if (items.Count > 0) list.ScrollIntoView(items[^1]);
        }
        void OnState(object? s, EventArgs e) => root.Dispatcher.BeginInvoke(UpdateStatus);
        NotifyCollectionChangedEventHandler onMessages = (_, _) => UpdateList();
        root.Loaded += (_, _) =>
        {
            bridge.StateChanged -= OnState;
            bridge.StateChanged += OnState;
            shell.Messages.CollectionChanged -= onMessages;
            shell.Messages.CollectionChanged += onMessages;
            UpdateStatus();
            UpdateList();
        };
        root.Unloaded += (_, _) =>
        {
            bridge.StateChanged -= OnState;
            shell.Messages.CollectionChanged -= onMessages;
        };
        UpdateStatus();
        UpdateList();
        return root;
    }
}
