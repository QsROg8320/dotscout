using DotScout.Domain.Ports;
using DotScout.Infrastructure.FileSystem;
using DotScout.Infrastructure.ILSpy;
using DotScout.Infrastructure.Roslyn;
using Microsoft.Extensions.DependencyInjection;

namespace DotScout.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services, string? cacheDir = null)
    {
        var resolvedCacheDir = cacheDir ?? ".dotscout/cache";

        services.AddSingleton(_ => new WorkspaceCache(resolvedCacheDir));
        services.AddSingleton<RoslynWorkspaceProvider>();
        services.AddSingleton<IWorkspaceProvider>(sp => sp.GetRequiredService<RoslynWorkspaceProvider>());
        services.AddSingleton<ISymbolRepository, RoslynSymbolRepository>();
        services.AddSingleton<ICompileChecker, RoslynCompileChecker>();
        services.AddSingleton<IStyleAnalyzer, RoslynStyleAnalyzer>();
        services.AddSingleton<IMetricsCalculator, RoslynMetricsCalculator>();
        services.AddSingleton<IDecompilerService, ILSpyDecompilerService>();
        services.AddSingleton<IFileRepository, FileSystemRepository>();
        services.AddSingleton<IFormattingService, RoslynFormattingService>();

        return services;
    }
}
