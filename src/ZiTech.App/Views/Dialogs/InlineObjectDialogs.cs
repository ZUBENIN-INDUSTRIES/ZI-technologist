using System.Windows;
using ZiTech.Core.Text;

namespace ZiTech.App.Views.Dialogs;

/// <summary>Вид вставляемого объекта текста (кнопки «Вставка» и Alt-клавиши).</summary>
public enum InlineKind { Dimension, Angle, Roughness, Thread, FormTolerance, Quantity, Marker, Symbol }

/// <summary>
/// Диалоги объектов текста. Правка возвращает изменённую копию (тот же Id) или null при «Отмене»;
/// исходный объект не меняется — в модель результат записывает вызывающий командой.
/// </summary>
public interface IInlineObjectDialogs
{
    /// <summary>Новый объект вида <paramref name="kind"/>; <paramref name="context"/> — текст, куда вставляется (номер маркера).</summary>
    InlineObject? Create(InlineKind kind, RichText context);

    /// <summary>Правка объекта в его диалоге.</summary>
    InlineObject? Edit(InlineObject obj, RichText context);

    /// <summary>Таблица символов; <paramref name="chosen"/> вызывается на каждый выбранный символ.</summary>
    void PickSymbols(Action<string> chosen);
}

/// <summary>Диалоги на WPF (владелец — главное окно).</summary>
public sealed class InlineObjectDialogs(SymbolFavorites favorites) : IInlineObjectDialogs
{
    private static Window? Owner => Application.Current?.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive) ?? Application.Current?.MainWindow;

    /// <summary>ViewModel диалога для объекта (null — у объекта нет диалога).</summary>
    public static InlineDialogViewModel? ViewModelFor(InlineObject obj, RichText context)
    {
        var next = RichTextOps.NextMarker(context);
        return obj switch
        {
            DimensionObj d => new DimensionDialogViewModel(d, next),
            AngleObj a => new AngleDialogViewModel(a, next),
            RoughnessObj r => new RoughnessDialogViewModel(r),
            ThreadObj t => new ThreadDialogViewModel(t),
            FormToleranceObj f => new FormToleranceDialogViewModel(f),
            QuantityObj q => new QuantityDialogViewModel(q),
            MarkerObj m => new MarkerDialogViewModel(m),
            _ => null,
        };
    }

    /// <summary>Заготовка нового объекта.</summary>
    public static InlineObject? NewObject(InlineKind kind, RichText context) => kind switch
    {
        InlineKind.Dimension => new DimensionObj(),
        InlineKind.Angle => new AngleObj(),
        InlineKind.Roughness => new RoughnessObj { Value = 3.2 },
        InlineKind.Thread => new ThreadObj { Diameter = 10, Pitch = 1.5, Tolerance = "6g" },
        InlineKind.FormTolerance => new FormToleranceObj(),
        InlineKind.Quantity => new QuantityObj { Unit = "мм" },
        InlineKind.Marker => new MarkerObj { Number = RichTextOps.NextMarker(context) },
        _ => null,
    };

    public InlineObject? Create(InlineKind kind, RichText context) =>
        NewObject(kind, context) is { } o ? Edit(o, context) : null;

    public InlineObject? Edit(InlineObject obj, RichText context)
    {
        if (ViewModelFor(obj, context) is not { } vm) return null;
        var w = new InlineObjectWindow(vm) { Owner = Owner };
        return w.ShowDialog() == true ? w.Result : null;
    }

    public void PickSymbols(Action<string> chosen)
    {
        var w = new SymbolTableWindow(new SymbolTableViewModel(favorites)) { Owner = Owner };
        w.Chosen += chosen;
        w.ShowDialog();
    }
}
