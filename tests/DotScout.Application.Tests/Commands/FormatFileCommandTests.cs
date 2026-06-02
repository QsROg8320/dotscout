using DotScout.Application.Commands.File;

namespace DotScout.Application.Tests.Commands;

public class FormatFileCommandTests
{
    [Test]
    public async Task FormatFileResult_WithChanges_HasDescription()
    {
        var result = new FormatFileResult("file.cs", 3,
            $"Applied 3 formatting changes");
        await Assert.That(result.Description).IsNotNull();
        await Assert.That(result.Description).Contains("3");
    }

    [Test]
    public async Task FormatFileResult_NoChanges_HasDescription()
    {
        var result = new FormatFileResult("file.cs", 0,
            "File is already properly formatted");
        await Assert.That(result.Description).IsNotNull();
        await Assert.That(result.Description).Contains("already");
    }

    [Test]
    public async Task FormatFileResult_DefaultDescriptionIsNull()
    {
        var result = new FormatFileResult("file.cs", 0);
        await Assert.That(result.Description).IsNull();
    }
}
