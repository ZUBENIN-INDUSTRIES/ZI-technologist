using System.Windows;
using Xunit;
using ZiTech.App.Shell;
using ZiTech.App.Views.Help;

namespace ZiTech.App.Tests.Help;

[Collection(WpfCollection.Name)]
public sealed class AgentPromptTests(WpfApp wpf)
{
    [Fact]
    public void Button_is_in_help_group()
    {
        var item = new HelpRibbon(null!).GetItems().Single(i => i.Id == "help.agentPrompt");
        Assert.Equal(RibbonTabs.Service, item.Tab);
        Assert.Equal("Справка", item.Group);
    }

    [Fact]
    public void Prompt_text_has_version_substituted()
    {
        var text = AgentPromptWindow.PromptText("9.9.9");
        Assert.Contains("9.9.9", text);
        Assert.DoesNotContain("{version}", text);
        Assert.DoesNotContain("{version}", AgentPromptWindow.PromptText());
    }

    [Fact]
    public void Prompt_text_has_agent_dir_substituted()
    {
        var text = AgentPromptWindow.PromptText("9.9.9", @"C:\Program Files\ZI-technologist\agent");
        Assert.Contains(@"C:\Program Files\ZI-technologist\agent\zitagent.exe", text);
        Assert.Contains(@"C:\Program Files\ZI-technologist\agent\skill\SKILL.md", text);
        Assert.DoesNotContain("{agentDir}", text);
        Assert.Contains("git clone", text);   // запасной путь, если папки нет
        var byDefault = AgentPromptWindow.PromptText();
        Assert.DoesNotContain("{agentDir}", byDefault);
        Assert.Contains(AgentPromptWindow.AgentDir.TrimEnd('\\'), byDefault);
    }

    [Fact]
    public void Window_shows_prompt_and_copies()
    {
        wpf.Run(() =>
        {
            var w = new AgentPromptWindow();
            Assert.Equal(AgentPromptWindow.PromptText(), w.PromptBox.Text);
            Assert.True(w.PromptBox.IsReadOnly);
            // Буфер обмена общий с системой и может быть занят — проверяем только успешный путь, если буфер доступен.
            if (w.CopyPrompt()) Assert.Equal(Visibility.Visible, w.CopiedText.Visibility);
        });
    }
}
