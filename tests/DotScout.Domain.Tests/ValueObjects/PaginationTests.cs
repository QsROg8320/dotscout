using DotScout.Domain.ValueObjects;

namespace DotScout.Domain.Tests.ValueObjects;

public class PaginationTests
{
    [Test]
    public async Task Pagination_Default_HasCorrectValues()
    {
        var p = Pagination.Default;
        await Assert.That(p.Offset).IsEqualTo(0);
        await Assert.That(p.Limit).IsEqualTo(50);
    }

    [Test]
    public async Task Pagination_NextOffset_IsOffsetPlusLimit()
    {
        var p = new Pagination(0, 50);
        await Assert.That(p.NextOffset).IsEqualTo(50);
    }

    [Test]
    public async Task Pagination_NegativeOffset_Throws()
    {
        await Assert.That(() => new Pagination(-1, 50)).Throws<ArgumentOutOfRangeException>();
    }

    [Test]
    public async Task Pagination_ZeroLimit_Throws()
    {
        await Assert.That(() => new Pagination(0, 0)).Throws<ArgumentOutOfRangeException>();
    }
}
