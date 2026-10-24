using ZiTech.Documents;

namespace ZiTech.Tests.Documents;

/// <summary>R04: во вшитых сетках форм нет следов данных Timeline.</summary>
public sealed class FormResourcesTests
{
    private static readonly string[] Forbidden = ["timeline", "SDI Solution", "Фиксатор"];

    [Fact]
    public void EmbeddedResources_HaveNoTimelineTraces()
    {
        var asm = typeof(FormCatalog).Assembly;
        var names = asm.GetManifestResourceNames();
        Assert.NotEmpty(names);
        foreach (var name in names)
        {
            Assert.DoesNotContain("timeline", name, StringComparison.OrdinalIgnoreCase);
            using var s = asm.GetManifestResourceStream(name)!;
            using var r = new StreamReader(s);
            var text = r.ReadToEnd();
            foreach (var word in Forbidden)
                Assert.False(text.Contains(word, StringComparison.OrdinalIgnoreCase), $"«{word}» в ресурсе {name}");
        }
    }

    [Fact]
    public void TitleSheetGrid_IsEmbedded_UnderNeutralName()
    {
        var names = typeof(FormCatalog).Assembly.GetManifestResourceNames();
        Assert.Contains("ZiTech.Documents.Forms.TL_3.1105-84_A3.json", names);
    }
}
