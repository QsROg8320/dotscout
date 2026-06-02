using DotScout.Domain.Entities;
using DotScout.Domain.Enums;

namespace DotScout.Application.Tests.Common;

public class SymbolDefinitionTests
{
    [Test]
    public async Task SymbolDefinition_DefaultSourceIsNull()
    {
        var def = new SymbolDefinition(
            FullName: "MyNamespace.MyClass",
            Kind: SymbolKind.Class,
            File: null,
            Line: null,
            Context: null,
            IsExternal: true,
            Assembly: "MyAssembly",
            DecompiledSignature: null,
            XmlDoc: null);

        await Assert.That(def.Source).IsNull();
    }

    [Test]
    public async Task SymbolDefinition_CanSetSource()
    {
        var sourceCode = "public class MyClass { }";
        var def = new SymbolDefinition(
            FullName: "MyNamespace.MyClass",
            Kind: SymbolKind.Class,
            File: null,
            Line: null,
            Context: null,
            IsExternal: true,
            Assembly: "MyAssembly",
            DecompiledSignature: null,
            XmlDoc: null,
            Source: sourceCode);

        await Assert.That(def.Source).IsEqualTo(sourceCode);
    }
}
