using ConsoleAppFramework;
using DotScout.Cli.Output;
using System.Diagnostics;
using System.IO.Pipes;

namespace DotScout.Cli.Commands;

public class ServerCommands(JsonOutputFormatter output)
{
    /// <summary>Stop all running dotscout background server processes.</summary>
    [Command("server stop-all")]
    public async Task StopAll()
    {
        var sw = Stopwatch.StartNew();
        var signaled = new List<string>();
        var unreachable = new List<string>();

        if (OperatingSystem.IsWindows())
        {
            try
            {
                foreach (var pipePath in Directory.GetFiles(@"\\.\pipe\", "dotscout-*"))
                {
                    var pipeName = Path.GetFileName(pipePath);
                    if (await TrySendShutdownAsync(pipeName))
                        signaled.Add(pipeName);
                    else
                        unreachable.Add(pipeName);
                }
            }
            catch { }
        }

        output.Write(ResponseEnvelopeFactory.Success("server stop-all",
            new { signaled = signaled.Count, servers = signaled, unreachable },
            sw.ElapsedMilliseconds));
    }

    private static async Task<bool> TrySendShutdownAsync(string pipeName)
    {
        try
        {
            using var pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
            await pipe.ConnectAsync(500);
            using var writer = new StreamWriter(pipe, leaveOpen: true) { AutoFlush = true };
            using var reader = new StreamReader(pipe, leaveOpen: true);
            var req = $"{{\"id\":\"{Guid.NewGuid():N}\",\"cmd\":\"shutdown\",\"plain\":false,\"args\":{{}}}}";
            await writer.WriteLineAsync(req);
            using var cts = new CancellationTokenSource(500);
            await reader.ReadLineAsync(cts.Token);
            return true;
        }
        catch
        {
            return false;
        }
    }
}
