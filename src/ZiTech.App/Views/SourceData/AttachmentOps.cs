using ZiTech.Core.Editing;
using ZiTech.Core.Model;
using ZiTech.Storage;

namespace ZiTech.App.Views.SourceData;

/// <summary>
/// Команды вложений (чертёж, 3D-модель): запись в список модели вместе с байтами в архиве документа.
/// Do/Undo держат файл и запись в согласии — отмена не оставляет «осиротевших» файлов в .zit.
/// </summary>
public static class AttachmentOps
{
    /// <summary>Добавить вложение: байты — в архив под <c>attachment.FileName</c>, запись — в конец списка.</summary>
    public static IEditCommand Add(ZitAssets assets, List<Attachment> list, Attachment attachment, byte[] data) =>
        new AddCommand(assets, list, attachment, data);

    /// <summary>Удалить вложение вместе с файлом в архиве.</summary>
    public static IEditCommand Remove(ZitAssets assets, List<Attachment> list, Attachment attachment) =>
        new RemoveCommand(assets, list, attachment);

    private sealed class AddCommand(ZitAssets assets, List<Attachment> list, Attachment attachment, byte[] data) : IEditCommand
    {
        public string Title => "Добавить файл";

        public void Do(TechProcess p)
        {
            assets.Set(attachment.FileName, data);
            list.Add(attachment);
        }

        public void Undo(TechProcess p)
        {
            list.Remove(attachment);
            assets.Remove(attachment.FileName);
        }
    }

    private sealed class RemoveCommand(ZitAssets assets, List<Attachment> list, Attachment attachment) : IEditCommand
    {
        private int _index;
        private byte[]? _data;

        public string Title => "Удалить файл";

        public void Do(TechProcess p)
        {
            _index = list.IndexOf(attachment);
            if (_index < 0) throw new InvalidOperationException("Файл не найден.");
            _data = assets.Contains(attachment.FileName) ? assets.Get(attachment.FileName) : null;
            list.RemoveAt(_index);
            assets.Remove(attachment.FileName);
        }

        public void Undo(TechProcess p)
        {
            if (_data is not null) assets.Set(attachment.FileName, _data);
            list.Insert(Math.Min(_index, list.Count), attachment);
        }
    }
}
