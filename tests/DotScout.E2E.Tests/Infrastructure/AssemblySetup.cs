using DotScout.Infrastructure;

namespace DotScout.E2E.Tests.Infrastructure;

/// <summary>
/// Ensures MSBuild is registered once before any test in this assembly runs.
/// Must run before any Roslyn workspace types are loaded via JIT.
/// </summary>
public class AssemblySetup
{
    [Before(Assembly)]
    public static void RegisterMsBuild()
    {
        MsBuildRegistration.Register();
    }
}
