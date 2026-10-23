using System.Security.Cryptography;
using System.Text;

namespace ZiTech.Storage;

/// <summary>
/// Блокировка открытого документа между копиями программы. Пока объект жив, другая копия, открывающая
/// тот же файл, получает null и причину — документ открывается «Только чтение».
/// Файл блокировки лежит не рядом с документом, а в <c>%LocalAppData%\ZI-technologist\Locks</c>
/// (имя — хеш полного пути) и удаляется ОС при закрытии дескриптора, даже после аварийного завершения.
/// </summary>
public sealed class DocumentLock : IDisposable
{
    private FileStream? _handle;

    private DocumentLock(FileStream handle) => _handle = handle;

    public static string DefaultFolder => Path.Combine(AppSettings.LocalDataFolder, "Locks");

    /// <summary>
    /// Захватить документ для правки. null — открыть только для чтения; причина — в <paramref name="readOnlyReason"/>
    /// (файл с атрибутом «только чтение», нет прав на запись или открыт в другой копии программы).
    /// </summary>
    public static DocumentLock? TryAcquire(string path, out string? readOnlyReason, string? lockFolder = null)
    {
        path = Path.GetFullPath(path);
        readOnlyReason = null;

        if (File.Exists(path))
        {
            if ((File.GetAttributes(path) & FileAttributes.ReadOnly) != 0)
            {
                readOnlyReason = "Файл помечен «только для чтения».";
                return null;
            }
            try
            {
                using var probe = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite);
            }
            catch (UnauthorizedAccessException)
            {
                readOnlyReason = "Нет прав на запись в файл — открыт только для чтения.";
                return null;
            }
            catch (IOException)
            {
                readOnlyReason = "Файл занят другой программой — открыт только для чтения.";
                return null;
            }
        }

        var folder = lockFolder ?? DefaultFolder;
        Directory.CreateDirectory(folder);
        var key = Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(path.ToUpperInvariant())));
        try
        {
            var fs = new FileStream(Path.Combine(folder, key + ".lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite,
                FileShare.None, 1, FileOptions.DeleteOnClose);
            return new DocumentLock(fs);
        }
        catch (IOException)
        {
            readOnlyReason = "Файл уже открыт в другой копии программы — открыт только для чтения.";
            return null;
        }
    }

    public void Dispose()
    {
        _handle?.Dispose();
        _handle = null;
    }
}
