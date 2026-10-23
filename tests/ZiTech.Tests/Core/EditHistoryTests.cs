using ZiTech.Core.Editing;
using ZiTech.Core.Model;

namespace ZiTech.Tests.Core;

public class EditHistoryTests
{
    [Fact]
    public void Designation_edit_undo_redo_and_dirty_flag()
    {
        var p = TechProcess.CreateNew();
        var h = new EditHistory(p);
        var changes = 0;
        h.Changed += (_, _) => changes++;
        Assert.False(h.IsDirty);
        Assert.False(h.CanUndo);

        h.Execute(ProcessOps.SetProperty(p.Info, nameof(ProcessInfo.DocumentDesignation), "Новая технология", "АБВГ.123.ТП"));
        Assert.Equal("АБВГ.123.ТП", p.Info.DocumentDesignation);
        Assert.True(h.IsDirty);
        Assert.True(h.CanUndo);

        h.Undo();
        Assert.Equal("Новая технология", p.Info.DocumentDesignation);
        Assert.False(h.IsDirty);
        Assert.True(h.CanRedo);

        h.Redo();
        Assert.Equal("АБВГ.123.ТП", p.Info.DocumentDesignation);
        Assert.Equal(3, changes);
    }

    [Fact]
    public void Saved_state_is_clean_and_new_edit_clears_redo()
    {
        var p = TechProcess.CreateNew();
        var h = new EditHistory(p);
        h.Execute(ProcessOps.SetProperty(p.Info, nameof(ProcessInfo.Note), "", "1"));
        h.MarkSaved();
        Assert.False(h.IsDirty);

        h.Undo();
        Assert.True(h.IsDirty);          // ушли от сохранённого состояния назад
        h.Execute(ProcessOps.SetProperty(p.Info, nameof(ProcessInfo.Note), "", "2"));
        Assert.False(h.CanRedo);
        Assert.True(h.IsDirty);          // к сохранённому состоянию уже не вернуться
    }
}
