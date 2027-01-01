namespace ImageGenerator.McpServer;

using Microsoft.Extensions.Options;

[Collection(ServerCollectionDefinition.Name)]
public sealed class HostTests
{
    private readonly TestApplicationFactory factory;

    public HostTests(TestApplicationFactory factory)
    {
        this.factory = factory;
    }

    [Fact]
    public async Task HealthReturnsOk()
    {
        // Arrange
        var client = factory.CreateClient();

        // Act
        var response = await client.GetAsync(new Uri("/health", UriKind.Relative), TestContext.Current.CancellationToken);

        // Assert
        response.EnsureSuccessStatusCode();
    }

    [Theory]
    [InlineData("")]
    [InlineData("foundry.example.invalid")]
    public void StartupFailsWithInvalidEndpoint(string endpoint)
    {
        // Arrange
        using var invalid = factory.WithWebHostBuilder(builder => builder.UseSetting("ImageGenerator:Endpoint", endpoint));

        // Act & Assert
        Assert.Throws<OptionsValidationException>(invalid.CreateClient);
    }
}
