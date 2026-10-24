using System.Diagnostics;
using System.IO;

namespace ZiTech.App.Tests;

/// <summary>publish.ps1 не удаляет чужую папку вывода: только пустую или с ZI-technologist.exe.</summary>
public sealed class PublishScriptTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "zitech-publish-" + Guid.NewGuid().ToString("N"));

    public PublishScriptTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { Directory.Delete(_dir, true); } catch (IOException) { }
    }

    private static string Script()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "publish.ps1");
            if (File.Exists(p)) return p;
        }
        throw new FileNotFoundException("publish.ps1 не найден выше папки тестов");
    }

    [Fact]
    public async Task Foreign_non_empty_output_folder_is_left_intact()
    {
        var output = Path.Combine(_dir, "чужая папка");
        Directory.CreateDirectory(output);
        var keep = Path.Combine(output, "важный документ.txt");
        File.WriteAllText(keep, "не удалять");

        var psi = new ProcessStartInfo("powershell.exe")
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        foreach (var a in new[] { "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-File", Script(), "-Output", output })
            psi.ArgumentList.Add(a);
        using var p = Process.Start(psi)!;
        var stdout = p.StandardOutput.ReadToEndAsync();
        var stderr = p.StandardError.ReadToEndAsync();
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(2));
        try { await p.WaitForExitAsync(timeout.Token); }
        catch (OperationCanceledException) { p.Kill(true); Assert.Fail("publish.ps1 не завершился за 2 минуты"); }

        Assert.NotEqual(0, p.ExitCode);
        Assert.True(File.Exists(keep), "publish.ps1 удалил чужую папку вывода: " + await stdout + await stderr);
    }
}
