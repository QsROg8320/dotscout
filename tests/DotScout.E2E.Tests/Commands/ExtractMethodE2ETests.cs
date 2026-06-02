using DotScout.Application.Commands.Refactor;
using DotScout.E2E.Tests.Infrastructure;

namespace DotScout.E2E.Tests.Commands;

public class ExtractMethodE2ETests : E2ETestBase
{
    // OrderService.ProcessAsync body:
    //   line 21: ArgumentNullException.ThrowIfNull(order);
    //   line 23: if (order.Items.Count == 0)
    //   line 24:     return new OrderResult(order.Id, false, "Order has no items");
    //   line 26: var total = CalculateTotal(order);

    [Test]
    public async Task ExtractMethod_DryRun_DoesNotModifyFile()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var file = ProjectPath("Services/OrderService.cs");
        var original = await File.ReadAllTextAsync(file);

        var result = await CommandMediator.SendAsync(
            new ExtractMethodCommand(file, 23, 24, "ValidateItems", DryRun: true));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.DryRun).IsTrue();
        await Assert.That(result.Value.EditApplied).IsFalse();

        var after = await File.ReadAllTextAsync(file);
        await Assert.That(after).IsEqualTo(original);
    }

    [Test]
    public async Task ExtractMethod_ValidBlock_InsertsNewMethod()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var file = ProjectPath("Services/OrderService.cs");

        var result = await CommandMediator.SendAsync(
            new ExtractMethodCommand(file, 21, 21, "ValidateOrder"));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.EditApplied).IsTrue();
        await Assert.That(result.Value.ExtractedMethod).IsNotNull();
        await Assert.That(result.Value.ExtractedMethod!.Name).IsEqualTo("ValidateOrder");

        var content = await File.ReadAllTextAsync(file);
        await Assert.That(content).Contains("ValidateOrder");
    }

    [Test]
    public async Task ExtractMethod_DryRun_ReturnsDiffAndExtractedMethod()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var file = ProjectPath("Services/OrderService.cs");

        var result = await CommandMediator.SendAsync(
            new ExtractMethodCommand(file, 21, 21, "CheckOrder", DryRun: true));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.ExtractedMethod).IsNotNull();
        await Assert.That(result.Value.CallSiteReplacement).IsNotNull();
        await Assert.That(result.Value.CallSiteReplacement!.After).Contains("CheckOrder(");
    }

    [Test]
    public async Task ExtractMethod_InvalidRange_ReturnsFailOrThrows()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var file = ProjectPath("Services/OrderService.cs");
        // Lines 1-3 are using/namespace - not inside a method
        bool ok = false;
        try
        {
            var result = await CommandMediator.SendAsync(
                new ExtractMethodCommand(file, 1, 3, "BadExtract"));
            ok = result.IsFailed;
        }
        catch
        {
            ok = true;
        }
        await Assert.That(ok).IsTrue();
    }

    [Test]
    public async Task ExtractMethod_NonExistentFile_ReturnsFail()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var result = await CommandMediator.SendAsync(
            new ExtractMethodCommand(ProjectPath("NoSuch.cs"), 1, 5, "Foo"));

        await Assert.That(result.IsFailed).IsTrue();
    }

    [Test]
    public async Task ExtractMethod_WithReturnValue_IncludesReturnStatement()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var file = ProjectPath("Services/OrderService.cs");
        // Line 26: var total = CalculateTotal(order);
        // "total" is declared here and used after line 26
        var result = await CommandMediator.SendAsync(
            new ExtractMethodCommand(file, 26, 26, "ComputeOrderTotal", DryRun: true));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.ExtractedMethod).IsNotNull();
        // Return type should be decimal (total is decimal)
        await Assert.That(result.Value.ExtractedMethod!.Signature).Contains("decimal");
    }
}
