using System.Diagnostics;
using System.IO.Pipes;
using System.Text.Json;
using System.Text.Json.Serialization;
using DotScout.Cli.Output;

namespace DotScout.Cli.Server;

public sealed class ServerProxy : IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    private readonly string _pipeName;
    private readonly bool _plain;
    private NamedPipeClientStream? _pipe;
    private StreamReader? _reader;
    private StreamWriter? _writer;

    public ServerProxy(string pipeName, bool plain)
    {
        _pipeName = pipeName;
        _plain = plain;
    }

    public async Task<bool> TryConnectAsync()
    {
        try
        {
            var pipe = new NamedPipeClientStream(".", _pipeName, PipeDirection.InOut,
                PipeOptions.Asynchronous);
            await pipe.ConnectAsync(200);
            _pipe = pipe;
            _reader = new StreamReader(pipe, leaveOpen: true);
            _writer = new StreamWriter(pipe, leaveOpen: true) { AutoFlush = true };
            return true;
        }
        catch
        {
            return false;
        }
    }

    public async Task EnsureServerAsync(string[] extraArgs)
    {
        SpawnServer(extraArgs);

        for (int i = 0; i < 50; i++) // up to ~5 seconds
        {
            await Task.Delay(100);
            if (await TryConnectAsync())
                return;
        }

        throw new TimeoutException("dotscout server failed to start within 5 seconds.");
    }

    public async Task<bool> TrySendAsync<T>(
        string cmd, T args, JsonOutputFormatter output, CancellationToken ct)
    {
        if (_writer == null || _reader == null || _pipe == null || !_pipe.IsConnected)
            return false;

        try
        {
            var request = new ServerRequest(
                Guid.NewGuid().ToString("N"),
                cmd,
                _plain,
                JsonSerializer.SerializeToElement(args, JsonOptions));

            var json = JsonSerializer.Serialize(request, JsonOptions);
            await _writer.WriteLineAsync(json.AsMemory(), ct);

            var responseLine = await _reader.ReadLineAsync(ct);
            if (responseLine is null)
                return false;

            var response = JsonSerializer.Deserialize<ServerResponse>(responseLine, JsonOptions);
            if (response is null)
                return false;

            output.WriteRaw(response.Content ?? "");
            return true;
        }
        catch
        {
            return false;
        }
    }

    private void SpawnServer(string[] extraArgs)
    {
        var currentExe = ResolveCurrentExecutable();
        var exeName = Path.GetFileNameWithoutExtension(currentExe);

        var pipeArg = $"server --pipe {_pipeName}";
        if (extraArgs.Length > 0)
            pipeArg += " " + string.Join(" ", extraArgs.Select(a => a.Contains(' ') ? $"\"{a}\"" : a));

        ProcessStartInfo psi;
        if (exeName.Equals("dotnet", StringComparison.OrdinalIgnoreCase))
        {
            var dll = typeof(ServerProxy).Assembly.Location;
            psi = new ProcessStartInfo(currentExe, $"\"{dll}\" {pipeArg}");
        }
        else
        {
            psi = new ProcessStartInfo(currentExe, pipeArg);
        }

        psi.UseShellExecute = false;
        psi.CreateNoWindow = true;

        Process.Start(psi);
    }

    private static string ResolveCurrentExecutable()
    {
        // DOTNET_HOST_PATH is set by the .NET runtime when running under dotnet.exe
        // (global tool or dotnet run) — points to the real host, bypassing PATH shims.
        var hostPath = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH");
        if (!string.IsNullOrEmpty(hostPath) && File.Exists(hostPath))
            return hostPath;

        // Environment.ProcessPath is reliable for self-contained binaries and avoids
        // the MainModule access issue in Conda/sandboxed environments.
        var processPath = Environment.ProcessPath;
        if (!string.IsNullOrEmpty(processPath) && File.Exists(processPath))
            return processPath;

        return Process.GetCurrentProcess().MainModule?.FileName ?? "dotnet";
    }

    public void Dispose()
    {
        _reader?.Dispose();
        _writer?.Dispose();
        _pipe?.Dispose();
    }
}
