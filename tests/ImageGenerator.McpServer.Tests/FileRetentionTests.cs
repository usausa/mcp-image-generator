namespace ImageGenerator.McpServer;

using ImageGenerator.McpServer.Models;
using ImageGenerator.McpServer.Services;
using ImageGenerator.McpServer.Settings;
using ImageGenerator.McpServer.Workers;

using Microsoft.Extensions.Logging.Abstractions;

public sealed class FileRetentionTests
{
    private static readonly DateTime Cutoff = new(2026, 12, 1, 0, 0, 0, DateTimeKind.Local);

    [Theory]
    [InlineData("generate")]
    [InlineData("edit")]
    [InlineData("resize")]
    [InlineData("crop")]
    [InlineData("trim")]
    [InlineData("convert")]
    [InlineData("transparent")]
    public void OldAutomaticallyNamedImageIsDeleted(string prefix)
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var paths = new ImagePathService(new ImageGeneratorSetting { OutputPath = directory.FullName }, TimeProvider.System);
            var name = Path.GetFileName(paths.CreateFilePaths(paths.ResolveOutput(null, null, ImageFormats.Png), prefix, 1, false)[0]);
            var path = CreateFile(directory.FullName, name, Cutoff.AddDays(-1));
            using var worker = CreateWorker(directory.FullName);
            Assert.Equal(1, worker.Cleanup(directory.FullName, Cutoff));
            Assert.False(File.Exists(path));
        }
        finally
        {
            directory.Delete(true);
        }
    }

    [Theory]
    [InlineData("reference.png")]
    [InlineData("important.txt")]
    [InlineData("generate-manual.png")]
    [InlineData("resize-manual.webp")]
    [InlineData("generate-20261201-010203-01-abcdef.tmp")]
    [InlineData("generate-20261201-010203-01-abcdef.png.bak")]
    [InlineData("edit-20261201-010203-01-zzzzzz.png")]
    [InlineData("custom-image.jpg")]
    public void ExistingUnrelatedFileIsPreserved(string name)
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var path = CreateFile(directory.FullName, name, Cutoff.AddDays(-1));
            using var worker = CreateWorker(directory.FullName);
            Assert.Equal(0, worker.Cleanup(directory.FullName, Cutoff));
            Assert.True(File.Exists(path));
        }
        finally
        {
            directory.Delete(true);
        }
    }

    [Fact]
    public void ImageAtCutoffIsPreserved()
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var path = CreateFile(directory.FullName, "generate-20261201-010203-01-abcdef.jpg", Cutoff);
            using var worker = CreateWorker(directory.FullName);
            Assert.Equal(0, worker.Cleanup(directory.FullName, Cutoff));
            Assert.True(File.Exists(path));
        }
        finally
        {
            directory.Delete(true);
        }
    }

    [Fact]
    public void NestedOutputIsPreserved()
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var nested = directory.CreateSubdirectory("custom");
            var path = CreateFile(nested.FullName, "edit-20261201-010203-01-abcdef.webp", Cutoff.AddDays(-1));
            using var worker = CreateWorker(directory.FullName);
            Assert.Equal(0, worker.Cleanup(directory.FullName, Cutoff));
            Assert.True(File.Exists(path));
        }
        finally
        {
            directory.Delete(true);
        }
    }

    private static string CreateFile(string directory, string name, DateTime time)
    {
        var path = Path.Combine(directory, name);
        File.WriteAllText(path, "image");
        File.SetLastWriteTime(path, time);
        return path;
    }

    private static FileRetentionWorker CreateWorker(string directory)
    {
        var setting = new ImageGeneratorSetting { OutputPath = directory, RetentionDays = 7 };
        return new(NullLogger<FileRetentionWorker>.Instance, setting, new ImagePathService(setting, TimeProvider.System), TimeProvider.System);
    }
}
