using DotScout.Application.Common;

namespace DotScout.Application.Tests.Common;

public class DiagnosticsHelperTests
{
    [Test]
    public async Task MsBuildNotFound_HasCorrectCode()
    {
        var error = DiagnosticsHelper.MsBuildNotFound();
        await Assert.That(error.Code).IsEqualTo("MSBUILD_NOT_FOUND");
        await Assert.That(error.InstallCommand).IsNotNull();
        await Assert.That(error.Hint).IsNotNull();
    }

    [Test]
    public async Task PackagesNotRestored_IncludesDiagnostics()
    {
        var diags = new[] { "error 1", "error 2" };
        var error = DiagnosticsHelper.PackagesNotRestored(diags);
        await Assert.That(error.Code).IsEqualTo("PACKAGES_NOT_RESTORED");
        await Assert.That(error.InstallCommand).IsNotNull();
        await Assert.That(error.Details).IsNotNull();
    }

    [Test]
    public async Task AmbiguousProject_IncludesCandidates()
    {
        var candidates = new[] { "a.csproj", "b.csproj" };
        var error = DiagnosticsHelper.AmbiguousProject(candidates);
        await Assert.That(error.Code).IsEqualTo("AMBIGUOUS_PROJECT");
        await Assert.That(error.Details).IsNotNull();
    }

    [Test]
    public async Task ProjectNotFound_HasCorrectCode()
    {
        var error = DiagnosticsHelper.ProjectNotFound();
        await Assert.That(error.Code).IsEqualTo("PROJECT_NOT_FOUND");
        await Assert.That(error.Message).IsNotEmpty();
    }

    [Test]
    public async Task ILSpyNotFound_HasCorrectCode()
    {
        var error = DiagnosticsHelper.ILSpyNotFound();
        await Assert.That(error.Code).IsEqualTo("ILSPY_NOT_FOUND");
        await Assert.That(error.InstallCommand).IsNotNull();
    }

    [Test]
    public async Task EditorConfigNotFound_ReturnsWarning()
    {
        var warning = DiagnosticsHelper.EditorConfigNotFound();
        await Assert.That(warning.Code).IsEqualTo("EDITORCONFIG_NOT_FOUND");
        await Assert.That(warning.InstallCommand).IsNotNull();
    }

    [Test]
    public async Task AnalyzersNotFound_ReturnsWarning()
    {
        var warning = DiagnosticsHelper.AnalyzersNotFound();
        await Assert.That(warning.Code).IsEqualTo("ANALYZERS_NOT_FOUND");
        await Assert.That(warning.Hint).IsNotNull();
    }

    [Test]
    public async Task SdkVersionMismatch_IncludesVersionInfo()
    {
        var error = DiagnosticsHelper.SdkVersionMismatch("9.0.300", "8.0.400");
        await Assert.That(error.Code).IsEqualTo("SDK_VERSION_MISMATCH");
        await Assert.That(error.Message).Contains("9.0.300");
        await Assert.That(error.Message).Contains("8.0.400");
        await Assert.That(error.Details).IsNotNull();
    }

    [Test]
    public async Task AllErrors_HaveNonEmptyMessage()
    {
        var errors = new[]
        {
            DiagnosticsHelper.MsBuildNotFound(),
            DiagnosticsHelper.PackagesNotRestored([]),
            DiagnosticsHelper.ILSpyNotFound(),
            DiagnosticsHelper.AmbiguousProject([]),
            DiagnosticsHelper.ProjectNotFound(),
            DiagnosticsHelper.WorkspaceLoadFailed("test")
        };
        foreach (var e in errors)
            await Assert.That(e.Message).IsNotEmpty();
    }
}
