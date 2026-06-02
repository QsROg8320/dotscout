using TUnit.Assertions.Extensions;

namespace DotScout.Infrastructure.Tests.Smoke;

public class SmokeTest
{
    [Test]
    public async Task Infrastructure_SmokeTest_Passes()
    {
        var value = 1 + 1;
        await Assert.That(value).IsEqualTo(2);
    }
}
