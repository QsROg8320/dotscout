using DotScout.Cli.Configuration;

namespace DotScout.E2E.Tests.Configuration;

public class McpConfigTests
{
    [Test]
    public async Task McpConfig_DefaultEnabledIsFalse()
    {
        var config = new McpConfig();
        await Assert.That(config.Enabled).IsFalse();
    }

    [Test]
    public async Task McpConfig_DefaultPortIs5050()
    {
        var config = new McpConfig();
        await Assert.That(config.Port).IsEqualTo(5050);
    }

    [Test]
    public async Task CliConfig_HasMcpSection()
    {
        var config = new CliConfig();
        await Assert.That(config.Mcp).IsNotNull();
    }

    [Test]
    public async Task CliConfig_McpDefaultsAreCorrect()
    {
        var config = new CliConfig();
        await Assert.That(config.Mcp.Enabled).IsFalse();
        await Assert.That(config.Mcp.Port).IsEqualTo(5050);
    }
}
