using DotScout.Application.Queries.Symbol;
using DotScout.Cli.Output;
using DotScout.Cli.Server;
using FluentResults;
using LiteBus.Commands.Abstractions;
using LiteBus.Queries.Abstractions;
using NSubstitute;
using System.Text.Json;

namespace DotScout.E2E.Tests.Server;

public class ServerIntegrationTests
{
    [Test]
    public async Task Server_AcceptsConnection_AndRespondsToRequest()
    {
        var pipeName = "dotscout-test-" + Guid.NewGuid().ToString("N")[..8];
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));

        var mockQ = Substitute.For<IQueryMediator>();
        var mockC = Substitute.For<ICommandMediator>();

        var fakeResult = new ListSymbolsResult(
            "OrderService.cs",
            [],
            0, 0, 100);

        mockQ.QueryAsync(Arg.Any<ListSymbolsQuery>(), Arg.Any<CancellationToken>())
             .Returns(Task.FromResult(Result.Ok(fakeResult)));

        var formatter = new JsonOutputFormatter(plain: false);
        var server = new DotScoutServer(mockQ, mockC, formatter);

        // Start server in background
        var serverTask = Task.Run(() => server.RunAsync(pipeName, cts.Token), cts.Token);

        // Poll until connected
        var proxy = new ServerProxy(pipeName, plain: false);
        bool connected = false;
        for (int i = 0; i < 30; i++)
        {
            await Task.Delay(100, cts.Token);
            if (await proxy.TryConnectAsync())
            {
                connected = true;
                break;
            }
        }

        await Assert.That(connected).IsTrue();

        // Capture output
        var capturedOutput = new StringWriter();
        var outputFormatter = new JsonOutputFormatter(plain: false);

        var query = new ListSymbolsQuery("OrderService.cs", null, false, 100, 0);
        var sent = await proxy.TrySendAsync("symbol-list", query, outputFormatter, cts.Token);

        await Assert.That(sent).IsTrue();

        cts.Cancel();
        proxy.Dispose();

        try { await serverTask; } catch (OperationCanceledException) { }
    }

    [Test]
    public async Task Server_DuplicateInstance_ExitsSilently()
    {
        var pipeName = "dotscout-dup-" + Guid.NewGuid().ToString("N")[..8];
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));

        var mockQ = Substitute.For<IQueryMediator>();
        var mockC = Substitute.For<ICommandMediator>();
        var formatter = new JsonOutputFormatter(plain: false);

        var server1 = new DotScoutServer(mockQ, mockC, formatter);
        var server2 = new DotScoutServer(mockQ, mockC, formatter);

        // First server takes the pipe in background
        _ = Task.Run(() => server1.RunAsync(pipeName, cts.Token), cts.Token);

        // Wait until server1 is genuinely accepting connections (not just a delay)
        using var probeProxy = new ServerProxy(pipeName, plain: false);
        bool bound = false;
        for (int i = 0; i < 50; i++)
        {
            await Task.Delay(100, cts.Token);
            if (await probeProxy.TryConnectAsync()) { bound = true; break; }
        }
        await Assert.That(bound).IsTrue();

        // Second server must exit immediately because pipe is taken
        bool exited = false;
        var dupTask = Task.Run(async () =>
        {
            await server2.RunAsync(pipeName, CancellationToken.None);
            exited = true;
        });

        await Task.WhenAny(dupTask, Task.Delay(2000, cts.Token));

        await Assert.That(exited).IsTrue();

        cts.Cancel();
    }

    [Test]
    public async Task DispatchAsync_UnknownCommand_ReturnsErrorResponse()
    {
        var mockQ = Substitute.For<IQueryMediator>();
        var mockC = Substitute.For<ICommandMediator>();
        var formatter = new JsonOutputFormatter(plain: false);
        var server = new DotScoutServer(mockQ, mockC, formatter);

        var request = new ServerRequest("test-id", "not-a-real-command", false,
            JsonSerializer.SerializeToElement(new { }));

        var response = await server.DispatchAsync(request, CancellationToken.None);

        await Assert.That(response.Ok).IsFalse();
        await Assert.That(response.Content).IsNotNull();
        await Assert.That(response.Content!.Contains("UNKNOWN_COMMAND")).IsTrue();
    }
}
