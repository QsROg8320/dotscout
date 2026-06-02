using DotScout.Infrastructure.Roslyn;

namespace DotScout.Infrastructure.Tests.Roslyn;

public class WorkspaceLoadExceptionTests
{
    [Test]
    public async Task WorkspaceLoadException_DefaultMessage_ContainsFailedToLoad()
    {
        var ex = new WorkspaceLoadException("PACKAGES_NOT_RESTORED", ["error1", "error2"]);
        await Assert.That(ex.ErrorCode).IsEqualTo("PACKAGES_NOT_RESTORED");
        await Assert.That(ex.Message).Contains("Workspace failed to load");
    }

    [Test]
    public async Task WorkspaceLoadException_IsNotFound_HasSpecialMessage()
    {
        var ex = new WorkspaceLoadException(
            "PROJECT_NOT_FOUND",
            ["No .sln or .csproj file found."],
            isNotFound: true);
        await Assert.That(ex.ErrorCode).IsEqualTo("PROJECT_NOT_FOUND");
        await Assert.That(ex.Message).Contains("No .sln or .csproj file found");
    }

    [Test]
    public async Task WorkspaceLoadException_HasDiagnostics()
    {
        var diagnostics = new[] { "diag1", "diag2" };
        var ex = new WorkspaceLoadException("PACKAGES_NOT_RESTORED", diagnostics);
        await Assert.That(ex.WorkspaceDiagnostics.Count).IsEqualTo(2);
    }
}
