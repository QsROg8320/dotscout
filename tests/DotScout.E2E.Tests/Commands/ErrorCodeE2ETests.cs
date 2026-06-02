using DotScout.Application.Queries.Decompile;
using DotScout.Application.Queries.File;
using DotScout.Application.Queries.Symbol;
using DotScout.E2E.Tests.Infrastructure;

namespace DotScout.E2E.Tests.Commands;

public class ErrorCodeE2ETests : E2ETestBase
{
    [Test]
    public async Task FileRead_NonExistentFile_ReturnsFileNotFound()
    {
        var result = await QueryMediator.QueryAsync(
            new ReadFileQuery(ProjectPath("Nonexistent.cs"), null, null, null, null));

        await Assert.That(result.IsFailed).IsTrue();
        await Assert.That(result.Errors[0].Message.ToLower()).Contains("not found");
    }

    [Test]
    public async Task SymbolRead_NonExistentSymbol_ReturnsSymbolNotFound()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var result = await QueryMediator.QueryAsync(
            new ReadSymbolQuery(ProjectPath("Services/OrderService.cs"), "ZZZNoSuch"));

        await Assert.That(result.IsFailed).IsTrue();
    }

    [Test]
    public async Task DecompileType_UnknownType_ReturnsError()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var result = await QueryMediator.QueryAsync(
            new DecompileTypeQuery("ZZZ.NoSuch.Type999"));

        await Assert.That(result.IsFailed).IsTrue();
        await Assert.That(result.Errors[0].Message).Contains("not found");
    }
}
