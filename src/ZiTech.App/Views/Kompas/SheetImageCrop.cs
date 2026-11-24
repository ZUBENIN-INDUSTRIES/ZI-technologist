using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using ZiTech.Core.Drawings;

namespace ZiTech.App.Views.Kompas;

/// <summary>«Без рамки»: вырезка чертежа из PNG листа по прямоугольнику листа, с привязкой к целым пикселям.</summary>
public static class SheetImageCrop
{
    /// <summary>
    /// Вырезать <paramref name="crop"/> (мм листа) из PNG экспорта, покрывающего <paramref name="gabarit"/> при <paramref name="dpi"/>.
    /// Возвращает PNG вырезки и ровно покрытый им прямоугольник листа (<see cref="SketchDrawingSource.Crop"/>); null — не вышло.
    /// </summary>
    public static (byte[] Png, RectMm Crop)? Crop(byte[] png, RectMm gabarit, double dpi, RectMm crop)
    {
        try
        {
            var frame = BitmapDecoder.Create(new MemoryStream(png), BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad).Frames[0];
            var map = new SheetPixelMap(gabarit, dpi, frame.PixelWidth, frame.PixelHeight);
            var (x, y, w, h, exact) = SheetCrop.Snap(map, crop, frame.PixelWidth, frame.PixelHeight);
            var cut = new CroppedBitmap(frame, new Int32Rect(x, y, w, h));
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(cut));
            using var ms = new MemoryStream();
            enc.Save(ms);
            return (ms.ToArray(), exact);
        }
        catch (Exception e) when (e is NotSupportedException or ArgumentException or IOException or FileFormatException or InvalidOperationException)
        {
            return null;
        }
    }
}
