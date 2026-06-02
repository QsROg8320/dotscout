using DotScout.Application.Commands.File;
using DotScout.Application.Commands.Refactor;
using DotScout.E2E.Tests.Infrastructure;

namespace DotScout.E2E.Tests.Commands;

public class RefactorCommandsE2ETests : E2ETestBase
{
    // ── refactor add-using ─────────────────────────────────────────────────────

    [Test]
    public async Task AddUsing_NewNamespace_InsertsAtCorrectPosition()
    {
        var target = ProjectPath("Models/Order.cs");
        var original = await File.ReadAllTextAsync(target);

        var result = await CommandMediator.SendAsync(
            new AddUsingCommand(target, "System.Text.Json"));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.AlreadyPresent).IsFalse();
        await Assert.That(result.Value.InsertedAtLine).IsNotNull();

        var content = await File.ReadAllTextAsync(target);
        await Assert.That(content).Contains("using System.Text.Json;");

        // Restore
        await File.WriteAllTextAsync(target, original);
    }

    [Test]
    public async Task AddUsing_AlreadyPresent_ReturnsFlagTrue()
    {
        var target = ProjectPath("Services/OrderService.cs");

        // First add
        await CommandMediator.SendAsync(new AddUsingCommand(target, "System.Threading.Extra"));
        // Second add (same namespace)
        var result = await CommandMediator.SendAsync(
            new AddUsingCommand(target, "System.Threading.Extra"));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.AlreadyPresent).IsTrue();
    }

    [Test]
    public async Task AddUsing_NonExistentFile_ReturnsFail()
    {
        var result = await CommandMediator.SendAsync(
            new AddUsingCommand(ProjectPath("NoSuchFile.cs"), "System.Text"));

        await Assert.That(result.IsFailed).IsTrue();
    }

    [Test]
    public async Task AddUsing_PreservesExistingContent()
    {
        var target = ProjectPath("Models/Order.cs");
        var original = await File.ReadAllTextAsync(target);

        await CommandMediator.SendAsync(new AddUsingCommand(target, "System.Xml"));
        var content = await File.ReadAllTextAsync(target);

        // All original usings still present
        foreach (var line in original.Split('\n').Where(l => l.TrimStart().StartsWith("using ")))
            await Assert.That(content).Contains(line.Trim());

        await File.WriteAllTextAsync(target, original);
    }

    // ── refactor remove-using ──────────────────────────────────────────────────

    [Test]
    public async Task RemoveUsing_ExistingNamespace_RemovesIt()
    {
        var target = ProjectPath("Services/OrderService.cs");

        // Add first so we can remove
        await CommandMediator.SendAsync(new AddUsingCommand(target, "System.Xml.Linq"));
        var beforeContent = await File.ReadAllTextAsync(target);
        await Assert.That(beforeContent).Contains("using System.Xml.Linq;");

        var result = await CommandMediator.SendAsync(
            new RemoveUsingCommand(target, "System.Xml.Linq"));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.AlreadyPresent).IsFalse(); // AlreadyPresent = was absent = false for remove

        var afterContent = await File.ReadAllTextAsync(target);
        await Assert.That(afterContent).DoesNotContain("using System.Xml.Linq;");
    }

    [Test]
    public async Task RemoveUsing_NotPresent_ReturnsAlreadyPresentTrue()
    {
        var target = ProjectPath("Models/Order.cs");

        var result = await CommandMediator.SendAsync(
            new RemoveUsingCommand(target, "System.ZZZNeverAdded"));

        await Assert.That(result.IsSuccess).IsTrue();
        // AlreadyPresent on remove means "it was absent" which maps to true (nothing removed)
        await Assert.That(result.Value.AlreadyPresent).IsTrue();
    }

    [Test]
    public async Task RemoveUsing_NonExistentFile_ReturnsFail()
    {
        var result = await CommandMediator.SendAsync(
            new RemoveUsingCommand(ProjectPath("NoSuch.cs"), "System.Text"));

        await Assert.That(result.IsFailed).IsTrue();
    }

    // ── refactor generate ──────────────────────────────────────────────────────

    [Test]
    public async Task GenerateCode_Ctor_GeneratesConstructor()
    {
        var target = ProjectPath("Models/Order.cs");
        var original = await File.ReadAllTextAsync(target);

        var result = await CommandMediator.SendAsync(
            new GenerateCodeCommand(target, "Order", "ctor"));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.GeneratedCode).Contains("Order(");

        await File.WriteAllTextAsync(target, original);
    }

    [Test]
    public async Task GenerateCode_ToString_GeneratesOverride()
    {
        var target = ProjectPath("Models/Order.cs");
        var original = await File.ReadAllTextAsync(target);

        var result = await CommandMediator.SendAsync(
            new GenerateCodeCommand(target, "Order", "tostring"));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.GeneratedCode).Contains("ToString");

        var content = await File.ReadAllTextAsync(target);
        await Assert.That(content).Contains("ToString");

        await File.WriteAllTextAsync(target, original);
    }

    [Test]
    public async Task GenerateCode_Equals_GeneratesEquality()
    {
        var target = ProjectPath("Models/Order.cs");
        var original = await File.ReadAllTextAsync(target);

        var result = await CommandMediator.SendAsync(
            new GenerateCodeCommand(target, "Order", "equals"));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.GeneratedCode).Contains("Equals");
        await Assert.That(result.Value.GeneratedCode).Contains("GetHashCode");

        await File.WriteAllTextAsync(target, original);
    }

    [Test]
    public async Task GenerateCode_Dispose_GeneratesDispose()
    {
        var target = ProjectPath("Models/Order.cs");
        var original = await File.ReadAllTextAsync(target);

        var result = await CommandMediator.SendAsync(
            new GenerateCodeCommand(target, "Order", "dispose"));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.GeneratedCode).Contains("Dispose");

        await File.WriteAllTextAsync(target, original);
    }

    [Test]
    public async Task GenerateCode_InvalidKind_FailsValidation()
    {
        // ValidationPreHandler throws ValidationException; the handler also returns IsFailed for
        // unknown kinds — either way the invalid input is rejected.
        bool rejected = false;
        try
        {
            var result = await CommandMediator.SendAsync(
                new GenerateCodeCommand(ProjectPath("Models/Order.cs"), "Order", "invalid-kind"));
            rejected = result.IsFailed;
        }
        catch (FluentValidation.ValidationException)
        {
            rejected = true;
        }
        await Assert.That(rejected).IsTrue();
    }

    [Test]
    public async Task GenerateCode_NonExistentType_ReturnsFail()
    {
        var result = await CommandMediator.SendAsync(
            new GenerateCodeCommand(ProjectPath("Models/Order.cs"), "NoSuchClass", "ctor"));

        await Assert.That(result.IsFailed).IsTrue();
    }

    [Test]
    public async Task GenerateCode_NonExistentFile_ReturnsFail()
    {
        var result = await CommandMediator.SendAsync(
            new GenerateCodeCommand(ProjectPath("NoSuch.cs"), "Foo", "ctor"));

        await Assert.That(result.IsFailed).IsTrue();
    }

    // ── refactor rename ────────────────────────────────────────────────────────

    [Test]
    public async Task RenameSymbol_PrivateMethod_RenamesInFile()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        // CalculateTotal is a private method at line 58
        var result = await CommandMediator.SendAsync(
            new RenameSymbolCommand(
                ProjectPath("Services/OrderService.cs"),
                58,
                "CalculateTotal",
                "ComputeTotal"));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.OldName).IsEqualTo("CalculateTotal");
        await Assert.That(result.Value.NewName).IsEqualTo("ComputeTotal");
        await Assert.That(result.Value.TotalReplacements).IsGreaterThan(0);

        var content = await File.ReadAllTextAsync(ProjectPath("Services/OrderService.cs"));
        await Assert.That(content).Contains("ComputeTotal");
        await Assert.That(content).DoesNotContain("CalculateTotal");
    }

    [Test]
    public async Task RenameSymbol_InvalidIdentifier_FailsValidation()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        // ValidationPreHandler throws ValidationException; the handler itself would also return
        // IsFailed if reached. Either outcome proves invalid input is rejected.
        bool rejected = false;
        try
        {
            var result = await CommandMediator.SendAsync(
                new RenameSymbolCommand(
                    ProjectPath("Services/OrderService.cs"),
                    58,
                    "CalculateTotal",
                    "123invalid-name"));
            rejected = result.IsFailed;
        }
        catch (FluentValidation.ValidationException)
        {
            rejected = true;
        }

        await Assert.That(rejected).IsTrue();
    }

    [Test]
    public async Task RenameSymbol_AffectsMultipleLocations()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        // CalculateTotal is called on line 26 of OrderService and defined on line 58
        var result = await CommandMediator.SendAsync(
            new RenameSymbolCommand(
                ProjectPath("Services/OrderService.cs"),
                58,
                "CalculateTotal",
                "ComputeOrderTotal"));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.TotalReplacements).IsGreaterThanOrEqualTo(2);
    }

    // ── file format ────────────────────────────────────────────────────────────

    [Test]
    public async Task FileFormat_WellFormedFile_Succeeds()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var result = await CommandMediator.SendAsync(
            new FormatFileCommand(ProjectPath("Services/OrderService.cs")));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.File).Contains("OrderService");
    }

    [Test]
    public async Task FileFormat_NonExistentFile_ReturnsFail()
    {
        var result = await CommandMediator.SendAsync(
            new FormatFileCommand(ProjectPath("NoSuch.cs")));

        await Assert.That(result.IsFailed).IsTrue();
    }
}
