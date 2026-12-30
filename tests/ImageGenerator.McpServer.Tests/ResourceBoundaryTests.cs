namespace ImageGenerator.McpServer;

using ImageGenerator.McpServer.Services;
using ImageGenerator.McpServer.Settings;
using ImageGenerator.McpServer.Tools;

using Microsoft.Extensions.DependencyInjection;

using ModelContextProtocol;
using ModelContextProtocol.Protocol;

[Collection(ServerCollectionDefinition.Name)]
public sealed class ResourceBoundaryTests(TestApplicationFactory factory)
{
    [Fact]
    public async Task LinkedFileIsNotListedAsResource()
    {
        var outside = Directory.CreateTempSubdirectory();
        var name = $"linked-{Guid.NewGuid():N}.png";
        var link = Path.Combine(factory.OutputDirectory, name);
        try
        {
            var file = Path.Combine(outside.FullName, "secret.png");
            await File.WriteAllTextAsync(file, "secret", TestContext.Current.CancellationToken).ConfigureAwait(true);
            Directory.CreateDirectory(factory.OutputDirectory);
            File.CreateSymbolicLink(link, file);
            await using var client = await factory.CreateMcpClientAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
            var resources = await client.ListResourcesAsync(cancellationToken: TestContext.Current.CancellationToken).ConfigureAwait(true);
            Assert.DoesNotContain(resources, resource => resource.Name == name);
        }
        finally
        {
            File.Delete(link);
            outside.Delete(true);
        }
    }

    [Fact]
    public async Task RecursiveListingDoesNotFollowDirectoryLinks()
    {
        var outside = Directory.CreateTempSubdirectory();
        var name = $"linked-dir-{Guid.NewGuid():N}";
        var link = Path.Combine(factory.OutputDirectory, name);
        var normal = $"normal-{Guid.NewGuid():N}.png";
        try
        {
            await File.WriteAllBytesAsync(Path.Combine(outside.FullName, "outside.png"), TestImages.CreatePng(16, 16, false), TestContext.Current.CancellationToken).ConfigureAwait(true);
            Directory.CreateDirectory(factory.OutputDirectory);
            await File.WriteAllBytesAsync(Path.Combine(factory.OutputDirectory, normal), TestImages.CreatePng(16, 16, false), TestContext.Current.CancellationToken).ConfigureAwait(true);
            Directory.CreateSymbolicLink(link, outside.FullName);
            var setting = new ImageGeneratorSetting { OutputPath = factory.OutputDirectory };
            setting.InputRoots.Add(factory.OutputDirectory);
            var paths = new ImagePathService(setting, TimeProvider.System);
            var tools = ActivatorUtilities.CreateInstance<ImageTools>(factory.Services, paths);
            var result = await tools.ListImagesAsync(TestContext.Current.CancellationToken, recursive: true).ConfigureAwait(true);
            Assert.NotEqual(true, result.IsError);
            var text = Assert.Single(result.Content.OfType<TextContentBlock>()).Text;
            Assert.Contains(normal, text, StringComparison.Ordinal);
            Assert.DoesNotContain("outside.png", text, StringComparison.Ordinal);
        }
        finally
        {
            if (Directory.Exists(link))
            {
                Directory.Delete(link);
            }
            File.Delete(Path.Combine(factory.OutputDirectory, normal));
            outside.Delete(true);
        }
    }

    [Fact]
    public async Task LinkedResourceCannotReadExternalFile()
    {
        var outside = Directory.CreateTempSubdirectory();
        var name = $"linked-{Guid.NewGuid():N}.png";
        var link = Path.Combine(factory.OutputDirectory, name);
        try
        {
            var file = Path.Combine(outside.FullName, "secret.png");
            await File.WriteAllTextAsync(file, "secret", TestContext.Current.CancellationToken).ConfigureAwait(true);
            Directory.CreateDirectory(factory.OutputDirectory);
            File.CreateSymbolicLink(link, file);
            await using var client = await factory.CreateMcpClientAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
            await Assert.ThrowsAnyAsync<McpException>(async () =>
            {
                await client.ReadResourceAsync(new ReadResourceRequestParams { Uri = "generated-image://" + name }, TestContext.Current.CancellationToken).ConfigureAwait(true);
            }).ConfigureAwait(true);
        }
        finally
        {
            File.Delete(link);
            outside.Delete(true);
        }
    }
}
