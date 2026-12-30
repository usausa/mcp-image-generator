namespace ImageGenerator.McpServer;

using System.Diagnostics;

using ImageGenerator.McpServer.Errors;
using ImageGenerator.McpServer.Services;
using ImageGenerator.McpServer.Settings;

public sealed class PathBoundaryTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task InputDirectoryLinkCannotEscapeRoot(bool junction)
    {
        var (root, allowed, outside, paths) = CreatePaths();
        try
        {
            var file = Path.Combine(outside.FullName, "secret.png");
            await File.WriteAllTextAsync(file, "secret", TestContext.Current.CancellationToken).ConfigureAwait(true);
            var link = Path.Combine(allowed.FullName, "link");
            await CreateDirectoryLinkAsync(link, outside.FullName, junction).ConfigureAwait(true);
            var exception = Assert.Throws<AppException>(() => paths.ResolveInputPath(Path.Combine(link, "secret.png"), "input"));
            Assert.Equal(AppErrorCode.InputNotAllowed, exception.Code);
            Assert.Equal(AppErrorCode.InputNotAllowed, Assert.Throws<AppException>(() => paths.ResolveInputDirectory(link)).Code);
        }
        finally
        {
            root.Delete(true);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task InputFileLinkIsRejectedEvenWhenBroken(bool broken)
    {
        var (root, allowed, outside, paths) = CreatePaths();
        try
        {
            var target = Path.Combine(outside.FullName, "secret.png");
            await File.WriteAllTextAsync(target, "secret", TestContext.Current.CancellationToken).ConfigureAwait(true);
            var link = Path.Combine(allowed.FullName, "link.png");
            File.CreateSymbolicLink(link, target);
            if (broken)
            {
                File.Delete(target);
            }
            var exception = Assert.Throws<AppException>(() => paths.ResolveInputPath(link, "input"));
            Assert.Equal(AppErrorCode.InputNotAllowed, exception.Code);
        }
        finally
        {
            root.Delete(true);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OutputDirectoryLinkIsRejectedForNewFiles(bool broken)
    {
        var (root, allowed, outside, paths) = CreatePaths();
        try
        {
            var link = Path.Combine(allowed.FullName, "link");
            Directory.CreateSymbolicLink(link, outside.FullName);
            if (broken)
            {
                outside.Delete();
            }
            var output = Path.Combine(link, "new", "result.png");
            Assert.Equal(AppErrorCode.OutputNotAllowed, Assert.Throws<AppException>(() => paths.ResolveOutput(output, null, "png")).Code);
            Assert.Equal(AppErrorCode.OutputNotAllowed, Assert.Throws<AppException>(() => paths.ResolveOutputDirectory(link)).Code);
        }
        finally
        {
            root.Delete(true);
        }
    }

    [Fact]
    public async Task OutputFileLinkIsRejected()
    {
        var (root, allowed, outside, paths) = CreatePaths();
        try
        {
            var target = Path.Combine(outside.FullName, "secret.png");
            await File.WriteAllTextAsync(target, "secret", TestContext.Current.CancellationToken).ConfigureAwait(true);
            var link = Path.Combine(allowed.FullName, "link.png");
            File.CreateSymbolicLink(link, target);
            Assert.Equal(AppErrorCode.OutputNotAllowed, Assert.Throws<AppException>(() => paths.ResolveOutput(link, null, "png")).Code);
        }
        finally
        {
            root.Delete(true);
        }
    }

    [Fact]
    public void DefaultInputDirectoryRespectsInputRoots()
    {
        var (root, allowed, outside, _) = CreatePaths();
        try
        {
            var setting = new ImageGeneratorSetting { OutputPath = allowed.FullName };
            setting.InputRoots.Add(outside.FullName);
            var paths = new ImagePathService(setting, TimeProvider.System);
            Assert.Equal(AppErrorCode.InputNotAllowed, Assert.Throws<AppException>(() => paths.ResolveInputDirectory(null)).Code);
        }
        finally
        {
            root.Delete(true);
        }
    }

    [Fact]
    public async Task NormalPathsAndUnrestrictedLinksKeepWorking()
    {
        var (root, allowed, outside, paths) = CreatePaths();
        try
        {
            var file = Path.Combine(allowed.FullName, "normal.png");
            await File.WriteAllTextAsync(file, "image", TestContext.Current.CancellationToken).ConfigureAwait(true);
            Assert.Equal(file, paths.ResolveInputPath(file, "input"));
            Assert.Equal(allowed.FullName, paths.ResolveInputDirectory(null));
            Assert.Equal(Path.Combine(allowed.FullName, "new", "result.png"), paths.ResolveOutput("new/result.png", null, "png").Path);
            var external = Path.Combine(outside.FullName, "external.png");
            await File.WriteAllTextAsync(external, "image", TestContext.Current.CancellationToken).ConfigureAwait(true);
            var link = Path.Combine(allowed.FullName, "link.png");
            File.CreateSymbolicLink(link, external);
            var unrestricted = new ImagePathService(new ImageGeneratorSetting { OutputPath = allowed.FullName }, TimeProvider.System);
            Assert.Equal(link, unrestricted.ResolveInputPath(link, "input"));
            Assert.Equal(link, unrestricted.ResolveOutput(link, null, "png").Path);
        }
        finally
        {
            root.Delete(true);
        }
    }

    [Fact]
    public async Task LinkChangedAfterPlanningCannotWriteOutside()
    {
        var (root, allowed, outside, paths) = CreatePaths();
        try
        {
            var work = allowed.CreateSubdirectory("work");
            var output = paths.ResolveOutput("work/result.png", null, "png").Path;
            work.Delete();
            Directory.CreateSymbolicLink(work.FullName, outside.FullName);
            var exception = await Assert.ThrowsAsync<AppException>(() => paths.WriteOutputAsync(output, new byte[1], true, TestContext.Current.CancellationToken)).ConfigureAwait(true);
            Assert.Equal(AppErrorCode.OutputNotAllowed, exception.Code);
            Assert.False(File.Exists(Path.Combine(outside.FullName, "result.png")));
        }
        finally
        {
            root.Delete(true);
        }
    }

    [Fact]
    public async Task DriveRootAllowsNormalPaths()
    {
        var (root, allowed, outside, _) = CreatePaths();
        try
        {
            var file = Path.Combine(allowed.FullName, "normal.png");
            await File.WriteAllTextAsync(file, "image", TestContext.Current.CancellationToken).ConfigureAwait(true);
            var setting = new ImageGeneratorSetting { OutputPath = allowed.FullName };
            setting.InputRoots.Add(Path.GetPathRoot(allowed.FullName)!);
            setting.OutputRoots.Add(Path.GetPathRoot(allowed.FullName)!);
            var paths = new ImagePathService(setting, TimeProvider.System);
            Assert.Equal(file, paths.ResolveInputPath(file, "input"));
            var output = Path.Combine(outside.FullName, "result.png");
            Assert.Equal(output, paths.ResolveOutput(output, null, "png").Path);
        }
        finally
        {
            root.Delete(true);
        }
    }

    private static (DirectoryInfo Root, DirectoryInfo Allowed, DirectoryInfo Outside, ImagePathService Paths) CreatePaths()
    {
        var root = Directory.CreateTempSubdirectory();
        var allowed = root.CreateSubdirectory("allowed");
        var outside = root.CreateSubdirectory("outside");
        var setting = new ImageGeneratorSetting { OutputPath = allowed.FullName };
        setting.InputRoots.Add(allowed.FullName);
        setting.OutputRoots.Add(allowed.FullName);
        return (root, allowed, outside, new ImagePathService(setting, TimeProvider.System));
    }

    private static async Task CreateDirectoryLinkAsync(string link, string target, bool junction)
    {
        if (!junction)
        {
            Directory.CreateSymbolicLink(link, target);
            return;
        }
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("Windows junction test.");
        }
        var startInfo = new ProcessStartInfo("powershell.exe") { UseShellExecute = false, CreateNoWindow = true };
        startInfo.ArgumentList.Add("-NoProfile");
        startInfo.ArgumentList.Add("-NonInteractive");
        startInfo.ArgumentList.Add("-Command");
        startInfo.ArgumentList.Add($"New-Item -ItemType Junction -Path '{link.Replace("'", "''", StringComparison.Ordinal)}' -Target '{target.Replace("'", "''", StringComparison.Ordinal)}' -ErrorAction Stop | Out-Null");
        using var process = Process.Start(startInfo)!;
        await process.WaitForExitAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
        Assert.Equal(0, process.ExitCode);
    }
}
