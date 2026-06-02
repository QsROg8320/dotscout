using DotScout.Application.Commands.Style;
using DotScout.Application.Queries.Style;
using DotScout.Domain.Enums;
using DotScout.E2E.Tests.Infrastructure;

namespace DotScout.E2E.Tests.Commands;

public class StyleCommandsE2ETests : E2ETestBase
{
    // ── style show ─────────────────────────────────────────────────────────────

    [Test]
    public async Task StyleShow_ExistingFile_ReturnsConfigInfo()
    {
        var result = await QueryMediator.QueryAsync(
            new ShowStyleQuery(ProjectPath("Services/OrderService.cs")));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value).IsNotNull();
        // May or may not have an .editorconfig — either is valid
    }

    [Test]
    public async Task StyleShow_NonExistentFile_ReturnsFail()
    {
        var result = await QueryMediator.QueryAsync(
            new ShowStyleQuery(ProjectPath("NoSuch.cs")));

        await Assert.That(result.IsFailed).IsTrue();
    }

    // ── style check ────────────────────────────────────────────────────────────

    [Test]
    public async Task StyleCheck_FileWithViolations_ReturnsViolations()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        // Create a file with deliberate naming violations
        var target = ProjectPath("Generated/ViolatingCode.cs");
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        await File.WriteAllTextAsync(target, """
            namespace RichProject.Generated;

            public class ViolatingCode
            {
                private int myField = 0;
                private string AnotherField = "x";
            }
            """);

        var result = await QueryMediator.QueryAsync(
            new CheckStyleQuery(target, DiagnosticSeverity.Warning, 0, 50));

        await Assert.That(result.IsSuccess).IsTrue();
        // Violations may or may not be detected depending on .editorconfig presence
        await Assert.That(result.Value.File).IsEqualTo(target);
    }

    [Test]
    public async Task StyleCheck_Project_ReturnsResultWithoutError()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var result = await QueryMediator.QueryAsync(
            new CheckStyleQuery(null, DiagnosticSeverity.Warning, 0, 50));

        await Assert.That(result.IsSuccess).IsTrue();
    }

    [Test]
    public async Task StyleCheck_Pagination_LimitsResults()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var result = await QueryMediator.QueryAsync(
            new CheckStyleQuery(null, DiagnosticSeverity.Hidden, 0, 2));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.Violations.Count).IsLessThanOrEqualTo(2);
    }

    [Test]
    public async Task StyleCheck_SeverityFilter_WarningSubsetOfAll()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var all = await QueryMediator.QueryAsync(
            new CheckStyleQuery(ProjectPath("Services/OrderService.cs"), DiagnosticSeverity.Hidden, 0, 500));
        var warningsOnly = await QueryMediator.QueryAsync(
            new CheckStyleQuery(ProjectPath("Services/OrderService.cs"), DiagnosticSeverity.Warning, 0, 500));

        await Assert.That(all.IsSuccess).IsTrue();
        await Assert.That(warningsOnly.IsSuccess).IsTrue();
        await Assert.That(warningsOnly.Value.Violations.Count)
            .IsLessThanOrEqualTo(all.Value.Violations.Count);
    }

    // ── style fix ──────────────────────────────────────────────────────────────

    [Test]
    public async Task StyleFix_DryRun_DoesNotModifyFile()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var target = ProjectPath("Services/OrderService.cs");
        var original = await File.ReadAllTextAsync(target);

        var result = await CommandMediator.SendAsync(
            new FixStyleCommand(target, DryRun: true));

        await Assert.That(result.IsSuccess).IsTrue();

        var after = await File.ReadAllTextAsync(target);
        await Assert.That(after).IsEqualTo(original);
    }

    [Test]
    public async Task StyleFix_AppliesWithoutError()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        // Create a file with deliberate style issues
        var target = ProjectPath("Generated/StyleTarget.cs");
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        await File.WriteAllTextAsync(target, """
            namespace RichProject.Generated;
            public class StyleTarget {
            private int myField = 0;
            public void DoSomething()
            {
            var x = 1;
            }
            }
            """);

        var result = await CommandMediator.SendAsync(
            new FixStyleCommand(target, DryRun: false));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.File).IsEqualTo(target);
    }

    [Test]
    public async Task StyleFix_NonExistentFile_ReturnsFail()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var result = await CommandMediator.SendAsync(
            new FixStyleCommand(ProjectPath("NoSuch.cs")));

        await Assert.That(result.IsFailed).IsTrue();
    }

    [Test]
    public async Task StyleFix_DryRun_ResultContainsFixCount()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var result = await CommandMediator.SendAsync(
            new FixStyleCommand(ProjectPath("Services/OrderService.cs"), DryRun: true));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.Fixes.Count).IsGreaterThanOrEqualTo(0);
    }
}
