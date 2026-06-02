using DotScout.Domain.ValueObjects;

namespace DotScout.Domain.Tests.ValueObjects;

public class LineNumberTests
{
    [Test]
    public async Task LineNumber_ValidValue_CreatesSuccessfully()
    {
        var ln = new LineNumber(42);
        await Assert.That(ln.Value).IsEqualTo(42);
    }

    [Test]
    public async Task LineNumber_Zero_Throws()
    {
        await Assert.That(() => new LineNumber(0)).Throws<ArgumentOutOfRangeException>();
    }

    [Test]
    public async Task LineNumber_Negative_Throws()
    {
        await Assert.That(() => new LineNumber(-1)).Throws<ArgumentOutOfRangeException>();
    }

    [Test]
    public async Task LineNumber_ImplicitToInt_ReturnsValue()
    {
        var ln = new LineNumber(5);
        int i = ln;
        await Assert.That(i).IsEqualTo(5);
    }
}
