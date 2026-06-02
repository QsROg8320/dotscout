using DotScout.Application.Queries.Decompile;
using DotScout.E2E.Tests.Infrastructure;

namespace DotScout.E2E.Tests.Commands;

public class DecompileCommandsE2ETests : E2ETestBase
{
    // ── decompile type ─────────────────────────────────────────────────────────

    [Test]
    public async Task DecompileType_WellKnownType_ReturnsDefinition()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var result = await QueryMediator.QueryAsync(
            new DecompileTypeQuery("System.Collections.Generic.List`1"));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.FullName).Contains("List");
    }

    [Test]
    public async Task DecompileType_StringType_ReturnsDefinition()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var result = await QueryMediator.QueryAsync(
            new DecompileTypeQuery("System.String"));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.FullName).Contains("String");
    }

    [Test]
    public async Task DecompileType_NonExistentType_ReturnsFail()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var result = await QueryMediator.QueryAsync(
            new DecompileTypeQuery("System.ZZZNoSuchType9999"));

        await Assert.That(result.IsFailed).IsTrue();
        await Assert.That(result.Errors[0].Message).Contains("not found");
    }

    [Test]
    public async Task DecompileType_EmptyTypeName_FailsValidation()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        // ValidationPreHandler throws ValidationException for empty TypeName;
        // earlier code path returned IsFailed — both are acceptable rejection signals.
        bool rejected = false;
        try
        {
            var result = await QueryMediator.QueryAsync(new DecompileTypeQuery(""));
            rejected = result.IsFailed;
        }
        catch (FluentValidation.ValidationException)
        {
            rejected = true;
        }
        await Assert.That(rejected).IsTrue();
    }

    // ── decompile members ──────────────────────────────────────────────────────

    [Test]
    public async Task DecompileMembers_BuiltinType_ReturnsMembers()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var result = await QueryMediator.QueryAsync(
            new DecompileMembersQuery("System.Collections.Generic.List`1"));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.Members).IsNotEmpty();
    }

    [Test]
    public async Task DecompileMembers_WithFilter_FiltersMembers()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var result = await QueryMediator.QueryAsync(
            new DecompileMembersQuery("System.Collections.Generic.List`1", Filter: "Add"));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.Members).IsNotEmpty();
        await Assert.That(result.Value.Members.All(m => m.Name.Contains("Add"))).IsTrue();
    }

    [Test]
    public async Task DecompileMembers_Pagination_Works()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var all = await QueryMediator.QueryAsync(
            new DecompileMembersQuery("System.Collections.Generic.List`1", Limit: 100));
        var limited = await QueryMediator.QueryAsync(
            new DecompileMembersQuery("System.Collections.Generic.List`1", Limit: 2));

        await Assert.That(all.IsSuccess).IsTrue();
        await Assert.That(limited.IsSuccess).IsTrue();
        await Assert.That(limited.Value.Members.Count).IsLessThanOrEqualTo(2);
        if (all.Value.Members.Count > 2)
            await Assert.That(limited.Value.HasMore).IsTrue();
    }

    [Test]
    public async Task DecompileMembers_FilterNoMatches_ReturnsEmpty()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var result = await QueryMediator.QueryAsync(
            new DecompileMembersQuery("System.Collections.Generic.List`1", Filter: "ZZZNoMatch9999"));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.Members).IsEmpty();
    }

    [Test]
    public async Task DecompileMembers_NonExistentType_ReturnsFail()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var result = await QueryMediator.QueryAsync(
            new DecompileMembersQuery("System.ZZZNoSuchType9999"));

        await Assert.That(result.IsFailed).IsTrue();
    }
}
