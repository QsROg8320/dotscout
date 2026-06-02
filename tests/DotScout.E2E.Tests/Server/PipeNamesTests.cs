using DotScout.Cli.Server;

namespace DotScout.E2E.Tests.Server;

public class PipeNamesTests
{
    [Test]
    public async Task Get_SameInput_ReturnsSameName()
    {
        var path = @"C:\repos\myapp\myapp.sln";

        var name1 = PipeNames.Get(path);
        var name2 = PipeNames.Get(path);

        await Assert.That(name1).IsEqualTo(name2);
    }

    [Test]
    public async Task Get_DifferentPaths_ReturnDifferentNames()
    {
        var name1 = PipeNames.Get(@"C:\repos\projectA\projectA.sln");
        var name2 = PipeNames.Get(@"C:\repos\projectB\projectB.sln");

        await Assert.That(name1).IsNotEqualTo(name2);
    }

    [Test]
    public async Task Get_StartsWithDotscoutPrefix()
    {
        var name = PipeNames.Get(@"C:\repos\myapp\myapp.sln");

        await Assert.That(name.StartsWith("dotscout-")).IsTrue();
    }

    [Test]
    public async Task Get_HasExpectedLength()
    {
        var name = PipeNames.Get(@"C:\repos\myapp\myapp.sln");

        // "dotscout-" (9) + 8 hex chars = 17
        await Assert.That(name.Length).IsEqualTo(17);
    }
}
