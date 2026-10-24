using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using ZiTech.Core.Editing;
using ZiTech.Storage;

namespace ZiTech.App.Views.Sketches;

/// <summary>Байты эскизов документа — ресурсы .zit.</summary>
internal sealed class AssetsSketchStorage(ZitAssets assets) : ISketchStorage
{
    public void Put(string fileName, byte[] data) => assets.Set(fileName, data);
    public void Remove(string fileName) => assets.Remove(fileName);
    public byte[]? TryGet(string fileName) => assets.Contains(fileName) ? assets.Get(fileName) : null;
}

/// <summary>Окружение эскизов: буфер обмена и запуск внешней программы (в тестах подменяется).</summary>
public interface ISketchPlatform
{
    /// <summary>Картинка из буфера обмена в PNG; null — в буфере нет картинки.</summary>
    byte[]? ClipboardImagePng();

    /// <summary>Открыть файл программой по ассоциации (пытается «изменить», затем «открыть»); false — не удалось.</summary>
    bool Launch(string path);
}

internal sealed class SketchPlatform : ISketchPlatform
{
    public byte[]? ClipboardImagePng()
    {
        try
        {
            if (!Clipboard.ContainsImage()) return null;
            var image = Clipboard.GetImage();
            return image is null ? null : SketchImages.ToPng(image);
        }
        catch (System.Runtime.InteropServices.ExternalException) { return null; }
    }

    public bool Launch(string path)
    {
        foreach (var verb in new[] { "edit", "open" })
        {
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true, Verb = verb });
                return true;
            }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException) { }
        }
        return false;
    }
}

/// <summary>Чтение и проверка картинок эскизов.</summary>
public static class SketchImages
{
    public static readonly string FileFilter = "Картинки (*.png;*.jpg;*.jpeg;*.bmp)|*.png;*.jpg;*.jpeg;*.bmp|Все файлы|*.*";

    /// <summary>Расширение в архиве по файлу: png, jpg или bmp; null — формат не поддерживается.</summary>
    public static string? ExtensionOf(string path) => Path.GetExtension(path).ToLowerInvariant() switch
    {
        ".png" => "png",
        ".jpg" or ".jpeg" => "jpg",
        ".bmp" => "bmp",
        _ => null,
    };

    /// <summary>Расширение по содержимому (сигнатура), чтобы сохранять эскиз с верным суффиксом.</summary>
    public static string ExtensionOf(byte[] d) =>
        d.Length > 3 && d[0] == 0x89 && d[1] == 0x50 ? "png" :
        d.Length > 2 && d[0] == 0xFF && d[1] == 0xD8 ? "jpg" :
        d.Length > 1 && d[0] == 0x42 && d[1] == 0x4D ? "bmp" : "png";

    /// <summary>Декодируется ли набор байтов как картинка.</summary>
    public static bool IsImage(byte[] data)
    {
        try { Decode(data); return true; }
        catch (Exception ex) when (ex is NotSupportedException or FileFormatException or InvalidOperationException or ArgumentException) { return false; }
    }

    public static BitmapSource Decode(byte[] data)
    {
        using var ms = new MemoryStream(data);
        var frame = BitmapFrame.Create(ms, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        frame.Freeze();
        return frame;
    }

    public static byte[] ToPng(BitmapSource image)
    {
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(image));
        using var ms = new MemoryStream();
        enc.Save(ms);
        return ms.ToArray();
    }
}
