using DotScout.Domain.Enums;

namespace DotScout.Application.Tests.Common;

public class SymbolKindTests
{
    [Test]
    public async Task SymbolKind_HasLocalVariable()
    {
        await Assert.That(Enum.IsDefined(typeof(SymbolKind), SymbolKind.LocalVariable)).IsTrue();
    }

    [Test]
    public async Task SymbolKind_HasParameter()
    {
        await Assert.That(Enum.IsDefined(typeof(SymbolKind), SymbolKind.Parameter)).IsTrue();
    }

    [Test]
    public async Task SymbolKind_HasType()
    {
        await Assert.That(Enum.IsDefined(typeof(SymbolKind), SymbolKind.Type)).IsTrue();
    }

    [Test]
    public async Task SymbolKind_Type_ParsesCaseInsensitive()
    {
        await Assert.That(Enum.TryParse<SymbolKind>("type", true, out var result)).IsTrue();
        await Assert.That(result).IsEqualTo(SymbolKind.Type);
    }
}
