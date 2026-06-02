// IMPORTANT: This file must NOT contain any Microsoft.CodeAnalysis using statements.
// It must be called as the very first statement in Program.cs before any Roslyn code runs.
using System.Runtime.InteropServices;
using Microsoft.Build.Locator;

namespace DotScout.Infrastructure;

public static class MsBuildRegistration
{
    private static Exception? _registrationError;

    public static void Register()
    {
        if (MSBuildLocator.IsRegistered) return;

        // Ensure DOTNET_ROOT points to the real SDK before MSBuildLocator runs dotnet.
        // Without this, PATH shims (e.g. Conda wrappers) can shadow dotnet.exe and
        // cause "not a valid application for this OS platform" errors.
        EnsureDotnetRoot();

        try { MSBuildLocator.RegisterDefaults(); return; } catch { }

        // Fallback 1: query available instances
        try
        {
            var instances = MSBuildLocator.QueryVisualStudioInstances().ToArray();
            if (instances.Length > 0)
            {
                MSBuildLocator.RegisterInstance(instances.OrderByDescending(i => i.Version).First());
                return;
            }
        }
        catch { }

        // Fallback 2: find .NET SDK path via dotnet process or DOTNET_ROOT
        try
        {
            var sdkPath = FindDotnetSdkPath();
            if (sdkPath != null)
            {
                MSBuildLocator.RegisterMSBuildPath(sdkPath);
                return;
            }
        }
        catch (Exception ex) { _registrationError = ex; return; }

        _registrationError = new InvalidOperationException(
            "Could not locate MSBuild. Install the .NET SDK from https://dot.net/download.");
    }

    public static void ThrowIfNotRegistered()
    {
        if (MSBuildLocator.IsRegistered) return;
        var hint = _registrationError?.Message ?? "MSBuild not registered.";
        throw new InvalidOperationException(
            $"{hint} Install the .NET SDK and ensure 'dotnet' is on your PATH.\n" +
            "Hint: run 'dotnet --list-sdks' to verify SDK installation.");
    }

    private static void EnsureDotnetRoot()
    {
        // Roslyn's BuildHost process is spawned via Process.Start("dotnet.exe") using PATH resolution.
        // If a PATH shim (e.g. Conda) shadows dotnet.exe with an invalid executable, workspace loading
        // fails. Fix: find the real dotnet installation and inject it at the front of PATH so all child
        // processes (BuildHost, MSBuildLocator, etc.) find the correct dotnet.exe first.
        var dotnetExe = RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? "dotnet.exe" : "dotnet";

        // Skip if DOTNET_HOST_PATH already points at a real dotnet executable.
        var existingHostPath = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH");
        if (!string.IsNullOrEmpty(existingHostPath) && File.Exists(existingHostPath))
        {
            var hostDir = Path.GetDirectoryName(existingHostPath)!;
            PrependPath(hostDir);
            return;
        }

        var rootCandidates = new[]
        {
            Environment.GetEnvironmentVariable("DOTNET_ROOT"),
            @"C:\Program Files\dotnet",
            @"C:\Program Files (x86)\dotnet",
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "dotnet"),
            @"/usr/local/share/dotnet",
            @"/usr/share/dotnet",
        };

        foreach (var root in rootCandidates.Where(c => !string.IsNullOrWhiteSpace(c)))
        {
            var exe = Path.Combine(root!, dotnetExe);
            if (File.Exists(exe) && Directory.Exists(Path.Combine(root!, "sdk")))
            {
                Environment.SetEnvironmentVariable("DOTNET_ROOT", root);
                Environment.SetEnvironmentVariable("DOTNET_HOST_PATH", exe);
                PrependPath(root!);
                return;
            }
        }
    }

    private static void PrependPath(string directory)
    {
        var sep = Path.PathSeparator;
        var current = Environment.GetEnvironmentVariable("PATH") ?? "";
        if (!current.StartsWith(directory + sep, StringComparison.OrdinalIgnoreCase) &&
            !current.Equals(directory, StringComparison.OrdinalIgnoreCase))
        {
            Environment.SetEnvironmentVariable("PATH", directory + sep + current);
        }
    }

    private static string? FindDotnetSdkPath()
    {
        var roots = new[]
        {
            Environment.GetEnvironmentVariable("DOTNET_ROOT"),
            Path.GetDirectoryName(Environment.GetEnvironmentVariable("DOTNET_HOST_PATH")),
            Path.GetDirectoryName(Environment.ProcessPath),
            @"C:\Program Files\dotnet",
            @"/usr/local/share/dotnet",
            @"/usr/share/dotnet"
        };

        foreach (var root in roots.Where(r => !string.IsNullOrWhiteSpace(r)))
        {
            var sdkDir = Path.Combine(root!, "sdk");
            if (!Directory.Exists(sdkDir)) continue;

            var latest = Directory.GetDirectories(sdkDir)
                .Select(d => (Path: d, Name: Path.GetFileName(d)))
                .Where(d => char.IsDigit(d.Name[0]))
                .OrderByDescending(d => d.Name, StringComparer.OrdinalIgnoreCase)
                .FirstOrDefault();

            if (latest.Path != null) return latest.Path;
        }
        return null;
    }
}
