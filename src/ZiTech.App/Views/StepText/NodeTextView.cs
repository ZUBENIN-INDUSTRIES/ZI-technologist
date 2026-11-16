using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using ZiTech.App.UI.Hints;
using ZiTech.App.Shell;
using ZiTech.App.ViewModels;
using ZiTech.App.Views.Dialogs;
using ZiTech.App.Views.Editors;
using ZiTech.Core.Model;
using ZiTech.Core.Ops;

namespace ZiTech.App.Views.StepText;

/// <summary>Поле «Номер перехода»: ручной номер («1а») — через <see cref="NumberingOps.SetNumber"/>, пусто — снова автоматический.</summary>
public sealed class StepNumberViewModel(DocumentViewModel doc, Step step) : EditorViewModelBase(doc)
{
    public string Number
    {
        get => step.Number;
        set
        {
            var v = (value ?? "").Trim();
            if (v == step.Number) return;
            if (!Doc.Execute(NumberingOps.SetNumber(step.Id, v))) OnPropertyChanged(string.Empty);
        }
    }

    public string NumberHint => "Введённый вручную номер («1а») автонумерация не меняет; пустое поле — снова автоматический.";
}

/// <summary>
/// Вкладка «Текст»: номер перехода (у перехода), редактор текста с объектами и — у комментария и ТИ — таблица параметров
/// под ним (у перехода «Параметры» — отдельная вкладка).
/// </summary>
public sealed class NodeTextView : UserControl, IDisposable
{
    private readonly List<IDisposable> _owned = [];

    public NodeTextView(NodeTextSession session, TextInsertService hub, bool withParameters, IDimensionLinkActions? links = null)
    {
        Editor = new RichTextEditor(session, hub, links);
        _owned.Add(Editor);
        var grid = new Grid();
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star), MinHeight = 140 });

        if (session.Node is Step step)
        {
            var vm = new StepNumberViewModel(session.Document, step);
            _owned.Add(vm);
            var header = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8), DataContext = vm };
            var label = new TextBlock { Text = "Номер перехода", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
            label.SetResourceReference(StyleProperty, "MutedText");
            NumberBox = new TextBox { Width = 100 };
            NumberBox.SetBinding(TextBox.TextProperty, new Binding(nameof(StepNumberViewModel.Number)));
            NumberBox.SetBinding(TextBox.IsReadOnlyProperty, new Binding(nameof(EditorViewModelBase.IsReadOnly)));
            Hint.SetKey(NumberBox, "step.number");
            header.Children.Add(label);
            header.Children.Add(NumberBox);
            grid.Children.Add(header);
        }

        Grid.SetRow(Editor, 1);
        grid.Children.Add(Editor);

        if (withParameters)
        {
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(170) });
            var caption = new TextBlock { Text = "ПАРАМЕТРЫ", Margin = new Thickness(0, 10, 0, 4) };
            caption.SetResourceReference(StyleProperty, "ZsSectionLabel");
            Grid.SetRow(caption, 2);
            grid.Children.Add(caption);
            var pvm = new ParametersViewModel(session, Editor.Highlight);
            Parameters = new ParametersView(pvm);
            _owned.Add(Parameters);
            Grid.SetRow(Parameters, 3);
            grid.Children.Add(Parameters);
        }
        Content = grid;
    }

    public RichTextEditor Editor { get; }
    public TextBox? NumberBox { get; }
    public ParametersView? Parameters { get; }

    public void Dispose()
    {
        foreach (var d in _owned) d.Dispose();
        _owned.Clear();
    }
}

/// <summary>
/// Вкладка текста узла с объектами. Id те же, что у простой вкладки T02 («step.text», «comment.text», «instruction.text») —
/// регистрация модуля заменяет её.
/// </summary>
public sealed class RichTextTabProvider(string id, string title, Func<object, bool> appliesTo, bool withParameters,
    TextInsertService hub, IInlineObjectDialogs dialogs, Func<IDimensionLinkActions?>? links = null) : IEditorTabProvider
{
    public string Id => id;
    public string Title => title;
    public int Order => 0;
    public bool AppliesTo(object target) => appliesTo(target);

    public FrameworkElement Create(EditorContext context) =>
        new NodeTextView(new NodeTextSession(context.Document, (ProcessNode)context.Target, dialogs), hub, withParameters, links?.Invoke());
}

/// <summary>Вкладка «Параметры» перехода (Id «step.params»).</summary>
public sealed class StepParametersTabProvider(IInlineObjectDialogs dialogs) : IEditorTabProvider
{
    public string Id => "step.params";
    public string Title => "Параметры";
    public int Order => 35;
    public bool AppliesTo(object target) => target is Step;

    public FrameworkElement Create(EditorContext context) =>
        new ParametersView(new ParametersViewModel(new NodeTextSession(context.Document, (Step)context.Target, dialogs)));
}
