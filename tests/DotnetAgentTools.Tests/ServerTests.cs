using System.Text.Json;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using Xunit;

namespace DotnetAgentTools.Tests;

/// <summary>
/// Starts the real server as a separate process and talks to it over stdio, as an agent does: the tools it lists and
/// what a call returns. The other tests call the runners directly, so only this one checks the wiring in Program.cs.
/// </summary>
public sealed class ServerTests
{
    private static readonly string ServerAssembly = Path.Combine(AppContext.BaseDirectory, "DotnetAgentTools.dll");

    [Fact]
    public async Task ListTools_OffersBuildAndTest()
    {
        using var workspace = new FixtureWorkspace("CompileError");
        await using var client = await StartAsync(workspace.Root);

        var tools = await client.ListToolsAsync(cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(["build", "test"], tools.Select(tool => tool.Name).Order());
    }

    [Fact]
    public async Task CallBuild_ReturnsTheCompileErrorAsJson()
    {
        using var workspace = new FixtureWorkspace("CompileError");
        await using var client = await StartAsync(workspace.Root);

        var result = await client.CallToolAsync(
            "build", new Dictionary<string, object?>(), cancellationToken: TestContext.Current.CancellationToken);

        Assert.NotEqual(true, result.IsError);
        var text = Assert.IsType<TextContentBlock>(Assert.Single(result.Content)).Text;
        using var report = JsonDocument.Parse(text);
        Assert.False(report.RootElement.GetProperty("ok").GetBoolean());
        Assert.Equal(1, report.RootElement.GetProperty("errors").GetInt32());
        Assert.Equal("CS0103", report.RootElement.GetProperty("items")[0].GetProperty("code").GetString());
    }

    private static Task<McpClient> StartAsync(string workspaceRoot)
    {
        var transport = new StdioClientTransport(new StdioClientTransportOptions
        {
            Name = "dotnet-agent-tools",
            Command = "dotnet",
            Arguments = [ServerAssembly, "--Workspace:Root", workspaceRoot],
        });
        return McpClient.CreateAsync(transport, cancellationToken: TestContext.Current.CancellationToken);
    }
}
