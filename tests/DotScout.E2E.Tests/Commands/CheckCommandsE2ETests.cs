using DotScout.Application.Queries.Check;
using DotScout.Domain.Enums;
using DotScout.E2E.Tests.Infrastructure;

namespace DotScout.E2E.Tests.Commands;

public class CheckCommandsE2ETests : E2ETestBase
{
    [Test]
    public async Task CompileCheck_CleanProject_ReturnsNoErrors()
    {
        if (!IsRoslynWorkspaceAvailable())
            return; // MSBuild workspace assembly not loadable in this environment

        var result = await QueryMediator.QueryAsync(
            new CompileCheckQuery(null, DiagnosticSeverity.Error, 0, 50));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.ErrorCount).IsEqualTo(0);
    }

    [Test]
    public async Task CompileCheck_WithSeverityFilter_ReturnsFilteredResults()
    {
        if (!IsRoslynWorkspaceAvailable())
            return; // MSBuild workspace assembly not loadable in this environment

        var warnings = await QueryMediator.QueryAsync(
            new CompileCheckQuery(null, DiagnosticSeverity.Warning, 0, 50));
        var errors = await QueryMediator.QueryAsync(
            new CompileCheckQuery(null, DiagnosticSeverity.Error, 0, 50));

        await Assert.That(warnings.IsSuccess).IsTrue();
        await Assert.That(errors.IsSuccess).IsTrue();
        // Errors should be a subset of warnings
        await Assert.That(errors.Value.Diagnostics.Count).IsLessThanOrEqualTo(warnings.Value.Diagnostics.Count);
    }

    [Test]
    public async Task CompileCheck_Pagination_Works()
    {
        if (!IsRoslynWorkspaceAvailable())
            return; // MSBuild workspace assembly not loadable in this environment

        var all = await QueryMediator.QueryAsync(
            new CompileCheckQuery(null, DiagnosticSeverity.Hidden, 0, 500));
        var page = await QueryMediator.QueryAsync(
            new CompileCheckQuery(null, DiagnosticSeverity.Hidden, 0, 2));

        await Assert.That(all.IsSuccess).IsTrue();
        await Assert.That(page.IsSuccess).IsTrue();
        await Assert.That(page.Value.Diagnostics.Count).IsLessThanOrEqualTo(2);
    }
}
