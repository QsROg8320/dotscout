using DotScout.Domain.ValueObjects;

namespace DotScout.Domain.Tests.ValueObjects;

public class FilePathTests
{
    [Test]
    public async Task FilePath_AbsolutePath_PreservesValue()
    {
        var abs = Path.GetFullPath("src/MyClass.cs");
        var fp = new FilePath(abs);
        await Assert.That(fp.Value).IsEqualTo(abs);
    }

    [Test]
    public async Task FilePath_RelativePath_ResolvesToAbsolute()
    {
        var rel = "src/MyClass.cs";
        var fp = new FilePath(rel);
        // FilePath normalises relative → absolute via Path.GetFullPath
        await Assert.That(Path.IsPathRooted(fp.Value)).IsTrue();
        await Assert.That(fp.Value).IsEqualTo(Path.GetFullPath(rel));
    }

    [Test]
    public async Task FilePath_EmptyString_Throws()
    {
        await Assert.That(() => new FilePath("")).Throws<ArgumentException>();
    }

    [Test]
    public async Task FilePath_WhitespaceOnly_Throws()
    {
        await Assert.That(() => new FilePath("   ")).Throws<ArgumentException>();
    }

    [Test]
    public async Task FilePath_ImplicitFromString_ResolvesToAbsolute()
    {
        FilePath fp = "test.cs";
        await Assert.That(Path.IsPathRooted(fp.Value)).IsTrue();
        await Assert.That(fp.Value).IsEqualTo(Path.GetFullPath("test.cs"));
    }

    [Test]
    public async Task FilePath_ImplicitToString_ReturnsValue()
    {
        var abs = Path.GetFullPath("test.cs");
        FilePath fp = new FilePath(abs);
        string s = fp;
        await Assert.That(s).IsEqualTo(abs);
    }
}
