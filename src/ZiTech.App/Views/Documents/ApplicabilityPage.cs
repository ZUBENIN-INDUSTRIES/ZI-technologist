using System.Windows.Automation;
using ZiTech.App.UI.Hints;
using System.Windows;
using System.Windows.Controls;
using Wpf.Ui.Controls;
using Button = System.Windows.Controls.Button;
using CheckBox = System.Windows.Controls.CheckBox;
using TextBlock = System.Windows.Controls.TextBlock;

namespace ZiTech.App.Views.Documents;

/// <summary>Подвкладка «Применяемость»: строки — операции, столбцы — карты; щелчок по заголовку — весь столбец.</summary>
public sealed class ApplicabilityPage : UserControl
{
    private readonly ApplicabilityViewModel _vm;
    private readonly ScrollViewer _scroll = new() { HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };

    public ApplicabilityPage(ApplicabilityViewModel vm)
    {
        _vm = vm;
        DataContext = vm;
        Content = _scroll;
        _vm.PropertyChanged += (_, _) => Dispatcher.BeginInvoke(Rebuild);
        Rebuild();
    }

    private void Rebuild()
    {
        var cards = _vm.Cards;
        var ops = _vm.Operations;
        var root = new StackPanel();
        root.Children.Add(new TextBlock
        {
            Text = "Флажок — операция попадает в карту. Щелчок по заголовку карты ставит или снимает все флажки столбца.",
            Style = (Style)FindResource("MutedText"),
            Margin = new Thickness(0, 0, 0, 8),
            TextWrapping = TextWrapping.Wrap,
        });
        if (ops.Count == 0 || cards.Count == 0)
        {
            root.Children.Add(new TextBlock
            {
                Text = ops.Count == 0 ? "В ТП пока нет операций." : "В комплекте нет ни одной карты.",
                Style = (Style)FindResource("MutedText"),
            });
            _scroll.Content = root;
            return;
        }

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto, MinWidth = 220 });
        foreach (var _ in cards) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        foreach (var _ in ops) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        for (var c = 0; c < cards.Count; c++)
        {
            var card = cards[c];
            var header = new Button
            {
                Content = new TextBlock { Text = card.Title, TextWrapping = TextWrapping.Wrap, MaxWidth = 130, TextAlignment = TextAlignment.Center },
                Margin = new Thickness(3, 0, 3, 6),
                IsEnabled = _vm.CanEdit(card.Id),
                VerticalAlignment = VerticalAlignment.Stretch,
            };
            Hint.SetKey(header, "applicability.card");
            AutomationProperties.SetName(header, card.Title);
            var id = card.Id;
            header.Click += (_, _) => _vm.ToggleColumn(id);
            Grid.SetColumn(header, c + 1);
            grid.Children.Add(header);
        }

        for (var r = 0; r < ops.Count; r++)
        {
            var op = ops[r];
            var label = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 12, 2), VerticalAlignment = VerticalAlignment.Center };
            label.Children.Add(new SymbolIcon { Symbol = SymbolRegular.Wrench20, FontSize = 16, Margin = new Thickness(0, 0, 6, 0) });
            label.Children.Add(new TextBlock { Text = op.Label, VerticalAlignment = VerticalAlignment.Center });
            Grid.SetRow(label, r + 1);
            grid.Children.Add(label);
            for (var c = 0; c < cards.Count; c++)
            {
                var cardId = cards[c].Id;
                var opId = op.Id;
                var box = new CheckBox
                {
                    IsChecked = _vm.IsApplicable(cardId, opId),
                    IsEnabled = _vm.CanEdit(cardId),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 2, 0, 2),
                    MinWidth = 0,
                };
                Hint.SetKey(box, "applicability.cell");
                AutomationProperties.SetName(box, $"{op.Label}: {cards[c].Title}");
                box.Click += (_, _) => _vm.Set(cardId, opId, box.IsChecked == true);
                Grid.SetRow(box, r + 1);
                Grid.SetColumn(box, c + 1);
                grid.Children.Add(box);
            }
        }
        root.Children.Add(grid);
        _scroll.Content = root;
    }
}

