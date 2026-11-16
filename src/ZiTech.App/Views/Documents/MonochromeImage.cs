using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ZiTech.App.Views.Documents;

/// <summary>
/// Эскиз для PDF — чёрно-белый: цветные линии КОМПАС становятся чёрными, фон — белым. Яркость пикселя берётся по
/// самому тёмному каналу (насыщенный красный, синий, жёлтый → чёрный), прозрачное — на белом; тёмнее
/// <see cref="BlackBelow"/> — чёрное, светлее <see cref="WhiteAbove"/> — белое, между ними — серый (сглаживание линий).
/// </summary>
public static class MonochromeImage
{
    public const byte BlackBelow = 170;
    public const byte WhiteAbove = 235;

    /// <summary>PNG в оттенках серого; нечитаемая картинка возвращается как есть.</summary>
    public static byte[] Convert(byte[] image)
    {
        try
        {
            using var input = new MemoryStream(image);
            var frame = BitmapDecoder.Create(input, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad).Frames[0];
            var bgra = new FormatConvertedBitmap(frame, PixelFormats.Bgra32, null, 0);
            int w = bgra.PixelWidth, h = bgra.PixelHeight;
            var src = new byte[w * h * 4];
            bgra.CopyPixels(src, w * 4, 0);
            var gray = new byte[w * h];
            for (var i = 0; i < gray.Length; i++)
                gray[i] = Level(src[i * 4 + 2], src[i * 4 + 1], src[i * 4], src[i * 4 + 3]);
            var result = BitmapSource.Create(w, h, frame.DpiX > 0 ? frame.DpiX : 96, frame.DpiY > 0 ? frame.DpiY : 96,
                PixelFormats.Gray8, null, gray, w);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(result));
            using var output = new MemoryStream();
            enc.Save(output);
            return output.ToArray();
        }
        catch (Exception e) when (e is NotSupportedException or ArgumentException or InvalidOperationException or IOException
                                      or System.Runtime.InteropServices.COMException or FileFormatException)
        {
            return image;
        }
    }

    /// <summary>Уровень серого пикселя: 0 — чёрный, 255 — белый.</summary>
    public static byte Level(byte r, byte g, byte b, byte a = 255)
    {
        var dark = Math.Min(r, Math.Min(g, b));
        var v = 255 - (255 - dark) * a / 255;   // прозрачное — на белом фоне
        if (v < BlackBelow) return 0;
        if (v > WhiteAbove) return 255;
        return (byte)((v - BlackBelow) * 255 / (WhiteAbove - BlackBelow));
    }
}
