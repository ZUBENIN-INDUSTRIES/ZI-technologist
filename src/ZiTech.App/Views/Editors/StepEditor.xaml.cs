using System.Windows;
using System.Windows.Controls;
using ZiTech.App.Shell;
using ZiTech.App.ViewModels;
using ZiTech.App.Views.Catalogs;
using ZiTech.Core.Model;
using ZiTech.Core.Ops;
using ZiTech.Core.Text;

namespace ZiTech.App.Views.Editors;

/// <summary>Текст перехода, комментария или ТИ (простой текст) и номер перехода.</summary>
public partial class StepEditor : UserControl
{
    public StepEditor() => InitializeComponent();
}

/// <summary>
/// Вкладка текста узла. Id: «step.text» (переход), «comment.text» (комментарий), «instruction.text» (ТИ).
/// Полный редактор текста с объектами (таск 03) заменяет её, регистрируя провайдер с тем же Id.
/// </summary>
public sealed class NodeTextTabProvider(string id, string title, Func<object, bool> appliesTo) : IEditorTabProvider
{
    public static NodeTextTabProvider ForStep() => new("step.text", "Текст перехода", t => t is Step);
    public static NodeTextTabProvider ForComment() => new("comment.text", "Комментарий", t => t is Comment);
    public static NodeTextTabProvider ForInstruction() => new("instruction.text", "Технологическая инструкция", t => t is TechInstruction);

    public string Id => id;
    public string Title => title;
    public int Order => 0;
    public bool AppliesTo(object target) => appliesTo(target);

    public FrameworkElement Create(EditorContext context) =>
        new StepEditor { DataContext = new NodeTextViewModel(context.Document, (ProcessNode)context.Target) };
}

/// <summary>Вкладка «Оснащение» перехода — те же карточки, что у операции (подсказки из справочника — если он подключён).</summary>
public sealed class StepToolingTabProvider : IEditorTabProvider
{
    private readonly IResourceCatalogPicker? _picker;
    private readonly ICatalogSuggest? _suggest;

    public StepToolingTabProvider(IEnumerable<IResourceCatalogPicker> pickers) : this(pickers, []) { }

    public StepToolingTabProvider(IEnumerable<IResourceCatalogPicker> pickers, IEnumerable<ICatalogSuggest> suggests)
    {
        _picker = pickers.LastOrDefault();
        _suggest = suggests.LastOrDefault();
    }

    public string Id => "step.tooling";
    public string Title => "Оснащение";
    public int Order => 20;
    public bool AppliesTo(object target) => target is Step;

    public FrameworkElement Create(EditorContext context)
    {
        var step = (Step)context.Target;
        return new ResourceListView { DataContext = ResourceListViewModel.ForTooling(context.Document, () => step.Tooling, _picker, context.Shell, _suggest) };
    }
}

/// <summary>Простой текст узла; текст с объектами или форматированием здесь только показывается.</summary>
public sealed class NodeTextViewModel(DocumentViewModel doc, ProcessNode node) : EditorViewModelBase(doc)
{
    private RichText Rich => node switch
    {
        Step s => s.Text,
        Comment c => c.Text,
        TechInstruction t => t.Text,
        _ => new RichText(),
    };

    /// <summary>Только простые куски без форматирования — такой текст можно править как строку без потерь.</summary>
    public bool IsPlain => Rich.Segments.All(s => s is TextRun { Bold: false, Script: Script.Normal });

    public bool IsTextReadOnly => IsReadOnly || !IsPlain;
    public bool HasNotice => !IsPlain;
    public string Notice => "Текст содержит объекты или форматирование — правка в полном редакторе текста.";

    public string Text
    {
        get => Rich.ToPlain();
        set
        {
            if (IsTextReadOnly) return;
            var v = (value ?? "").TrimEnd();
            if (v == Rich.ToPlain()) return;
            Set(node, "Text", new RichText(v));
        }
    }

    public bool HasNumber => node is Step;

    public string Number
    {
        get => (node as Step)?.Number ?? "";
        set
        {
            if (node is not Step s) return;
            var v = (value ?? "").Trim();
            if (v == s.Number) return;
            if (!Doc.Execute(NumberingOps.SetNumber(s.Id, v))) OnPropertyChanged(string.Empty);
        }
    }

    public string NumberHint => "Введённый вручную номер («1а») автонумерация не меняет; пустое поле — снова автоматический.";
}
