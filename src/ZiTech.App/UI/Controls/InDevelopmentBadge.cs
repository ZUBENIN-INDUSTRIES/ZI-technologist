using System.Windows;
using System.Windows.Controls;
using ZiTech.App.UI.Effects;

namespace ZiTech.App.UI.Controls;

/// <summary>
/// Плашка «*в разработке» (рамка и текст цветом <c>Zs.Warning</c>) над разделами, которые ещё не доведены:
/// расчёт режимов резания и нормирование времени.
/// </summary>
public sealed class InDevelopmentBadge : Border
{
    public const string Caption = "*в разработке";

    public InDevelopmentBadge()
    {
        BorderThickness = new Thickness(1);
        CornerRadius = new CornerRadius(4);
        Padding = new Thickness(8, 2, 8, 2);
        HorizontalAlignment = HorizontalAlignment.Left;
        VerticalAlignment = VerticalAlignment.Center;
        this.Themed(BorderBrushProperty, "Zs.Warning");
        var text = new TextBlock { Text = Caption, FontWeight = FontWeights.SemiBold }.Themed(TextBlock.ForegroundProperty, "Zs.Warning");
        Child = text;
        System.Windows.Automation.AutomationProperties.SetName(this, Caption);
    }
}
