using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace ZiTech.App.Views.SourceData;

/// <summary>Список файлов чертежа или 3D-модели с просмотром картинки (DataContext — <see cref="AttachmentsViewModel"/>).</summary>
public partial class AttachmentsView : UserControl
{
    public AttachmentsView() => InitializeComponent();
}

/// <summary>true → Collapsed, false → Visible.</summary>
public sealed class NotVisible : IValueConverter
{
    public static readonly NotVisible Instance = new();
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value is true ? Visibility.Collapsed : Visibility.Visible;
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
}
