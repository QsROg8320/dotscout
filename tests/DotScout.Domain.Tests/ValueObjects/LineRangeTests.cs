using DotScout.Domain.ValueObjects;

namespace DotScout.Domain.Tests.ValueObjects;

public class LineRangeTests
{
    [Test]
    public async Task LineRange_ValidRange_CreatesSuccessfully()
    {
        var r = new LineRange(new LineNumber(1), new LineNumber(10));
        await Assert.That(r.From.Value).IsEqualTo(1);
        await Assert.That(r.To.Value).IsEqualTo(10);
    }

    [Test]
    public async Task LineRange_ToLessThanFrom_Throws()
    {
        await Assert.That(() => new LineRange(new LineNumber(10), new LineNumber(5)))
            .Throws<ArgumentException>();
    }

    [Test]
    public async Task LineRange_Contains_ReturnsTrue_WhenInside()
    {
        var r = new LineRange(new LineNumber(5), new LineNumber(15));
        await Assert.That(r.Contains(new LineNumber(10))).IsTrue();
    }

    [Test]
    public async Task LineRange_Contains_ReturnsFalse_WhenOutside()
    {
        var r = new LineRange(new LineNumber(5), new LineNumber(15));
        await Assert.That(r.Contains(new LineNumber(20))).IsFalse();
    }

    [Test]
    public async Task LineRange_Length_IsCorrect()
    {
        var r = new LineRange(new LineNumber(1), new LineNumber(10));
        await Assert.That(r.Length).IsEqualTo(10);
    }
}
