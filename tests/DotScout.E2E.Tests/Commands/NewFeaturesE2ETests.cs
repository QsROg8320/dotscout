using DotScout.Application.Commands.Refactor;
using DotScout.Application.Queries.Inspect;
using DotScout.Application.Queries.Symbol;
using DotScout.E2E.Tests.Infrastructure;

namespace DotScout.E2E.Tests.Commands;

public class NewFeaturesE2ETests : E2ETestBase
{
    // ── Bug fix: symbol list --includeMembers populates Members ───────────────

    [Test]
    public async Task SymbolList_WithIncludeMembers_MembersNotEmpty()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var result = await QueryMediator.QueryAsync(
            new ListSymbolsQuery(ProjectPath("Services/OrderService.cs"), null, true, 100, 0));

        await Assert.That(result.IsSuccess).IsTrue();
        var orderService = result.Value.Symbols.FirstOrDefault(s => s.Name == "OrderService");
        await Assert.That(orderService).IsNotNull();
        await Assert.That(orderService!.Members).IsNotEmpty();
    }

    [Test]
    public async Task SymbolList_WithIncludeMembers_MembersHaveSignatures()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var result = await QueryMediator.QueryAsync(
            new ListSymbolsQuery(ProjectPath("Services/OrderService.cs"), null, true, 100, 0));

        await Assert.That(result.IsSuccess).IsTrue();
        var orderService = result.Value.Symbols.FirstOrDefault(s => s.Name == "OrderService");
        await Assert.That(orderService).IsNotNull();

        var processMethod = orderService!.Members.FirstOrDefault(m => m.Name == "ProcessAsync");
        await Assert.That(processMethod).IsNotNull();
        // Signature should contain parameter info, not just the name
        await Assert.That(processMethod!.Signature).Contains("(");
    }

    [Test]
    public async Task SymbolList_WithIncludeMembers_MembersHaveLineNumbers()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var result = await QueryMediator.QueryAsync(
            new ListSymbolsQuery(ProjectPath("Services/OrderService.cs"), null, true, 100, 0));

        await Assert.That(result.IsSuccess).IsTrue();
        var orderService = result.Value.Symbols.FirstOrDefault(s => s.Name == "OrderService");
        await Assert.That(orderService).IsNotNull();

        foreach (var member in orderService!.Members)
        {
            await Assert.That(member.StartLine).IsGreaterThan(0);
            await Assert.That(member.EndLine).IsGreaterThanOrEqualTo(member.StartLine);
        }
    }

    // ── Bug fix: symbol search returns signatures ──────────────────────────────

    [Test]
    public async Task SymbolSearch_ReturnsNonNullSignature()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var result = await QueryMediator.QueryAsync(
            new SearchSymbolsQuery("ProcessAsync", null, false, 50, 0));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.Results).IsNotEmpty();

        var match = result.Value.Results.FirstOrDefault(r => r.Name == "ProcessAsync");
        await Assert.That(match).IsNotNull();
        await Assert.That(match!.Signature).IsNotNull();
        await Assert.That(match.Signature).Contains("ProcessAsync");
    }

    // ── Bug fix: symbol read returns real signature ────────────────────────────

    [Test]
    public async Task SymbolRead_ReturnsRealSignature_NotJustName()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var result = await QueryMediator.QueryAsync(
            new ReadSymbolQuery(ProjectPath("Services/OrderService.cs"), "ProcessAsync", 19));

        await Assert.That(result.IsSuccess).IsTrue();
        // Signature should be a real method signature with parameters, not just "ProcessAsync"
        await Assert.That(result.Value.Signature).IsNotEqualTo("ProcessAsync");
        await Assert.That(result.Value.Signature).Contains("(");
    }

    [Test]
    public async Task SymbolRead_ReturnsKind()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var result = await QueryMediator.QueryAsync(
            new ReadSymbolQuery(ProjectPath("Services/OrderService.cs"), "OrderService"));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.Kind).IsEqualTo("Class");
    }

    [Test]
    public async Task SymbolRead_ReturnsLineRange()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var result = await QueryMediator.QueryAsync(
            new ReadSymbolQuery(ProjectPath("Services/OrderService.cs"), "ProcessAsync", 19));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.StartLine).IsNotNull();
        await Assert.That(result.Value.StartLine).IsEqualTo(19);
        await Assert.That(result.Value.EndLine!.Value).IsGreaterThan(19);
    }

    // ── inspect project-info ──────────────────────────────────────────────────

    [Test]
    public async Task ProjectInfo_ReturnsTargetFramework()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var result = await QueryMediator.QueryAsync(new ProjectInfoQuery());

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.TargetFramework).IsNotNullOrEmpty();
    }

    [Test]
    public async Task ProjectInfo_ReturnsProjectFile()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var result = await QueryMediator.QueryAsync(new ProjectInfoQuery());

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.ProjectFile).IsNotNullOrEmpty();
        await Assert.That(File.Exists(result.Value.ProjectFile)).IsTrue();
    }

    // ── inspect solution-structure ────────────────────────────────────────────

    [Test]
    public async Task SolutionStructure_ReturnsProjects()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var result = await QueryMediator.QueryAsync(new SolutionStructureQuery());

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.Projects).IsNotEmpty();
    }

    [Test]
    public async Task SolutionStructure_ProjectHasFiles()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var result = await QueryMediator.QueryAsync(new SolutionStructureQuery());

        await Assert.That(result.IsSuccess).IsTrue();
        var project = result.Value.Projects[0];
        await Assert.That(project.FileCount).IsGreaterThan(0);
        await Assert.That(project.Files).IsNotEmpty();
    }

    // ── symbol context ────────────────────────────────────────────────────────

    [Test]
    public async Task SymbolContext_ReturnsSourceAndSignature()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var result = await QueryMediator.QueryAsync(
            new SymbolContextQuery(ProjectPath("Services/OrderService.cs"), 19, "ProcessAsync"));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.SourceText).Contains("ProcessAsync");
        await Assert.That(result.Value.Signature).Contains("ProcessAsync");
        await Assert.That(result.Value.Kind).IsEqualTo("Method");
    }

    [Test]
    public async Task SymbolContext_ReturnsDependencies()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var result = await QueryMediator.QueryAsync(
            new SymbolContextQuery(ProjectPath("Services/OrderService.cs"), 19, "ProcessAsync"));

        await Assert.That(result.IsSuccess).IsTrue();
        // ProcessAsync uses Order, OrderResult, etc.
        await Assert.That(result.Value.Dependencies).IsNotEmpty();
    }

    [Test]
    public async Task SymbolContext_DependenciesHaveSignatures()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var result = await QueryMediator.QueryAsync(
            new SymbolContextQuery(ProjectPath("Services/OrderService.cs"), 19, "ProcessAsync"));

        await Assert.That(result.IsSuccess).IsTrue();
        foreach (var dep in result.Value.Dependencies)
        {
            await Assert.That(dep.Signature).IsNotNullOrEmpty();
            await Assert.That(dep.FullName).IsNotNullOrEmpty();
        }
    }

    // ── symbol goto-implementation ────────────────────────────────────────────

    [Test]
    public async Task GotoImplementation_InterfaceMethod_ReturnsImplementation()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        // IOrderService.ProcessAsync is implemented by OrderService
        var result = await QueryMediator.QueryAsync(
            new GotoImplementationQuery(ProjectPath("Services/IOrderService.cs"), 9, "ProcessAsync"));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.Implementations).IsNotEmpty();
        // Should include OrderService.ProcessAsync and PriorityOrderService.ProcessAsync
        await Assert.That(result.Value.Implementations.Any(i => i.FullName.Contains("OrderService"))).IsTrue();
    }

    [Test]
    public async Task GotoImplementation_ReturnsFileAndLine()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var result = await QueryMediator.QueryAsync(
            new GotoImplementationQuery(ProjectPath("Services/IOrderService.cs"), 9, "ProcessAsync"));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.Implementations).IsNotEmpty();

        var first = result.Value.Implementations[0];
        await Assert.That(first.File).IsNotNullOrEmpty();
        await Assert.That(first.Line).IsGreaterThan(0);
    }

    // ── symbol reference-count ────────────────────────────────────────────────

    [Test]
    public async Task ReferenceCount_PublicMethod_ReturnsPositiveCount()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var result = await QueryMediator.QueryAsync(
            new ReferenceCountQuery(ProjectPath("Services/OrderService.cs"), 19, "ProcessAsync"));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.Count).IsGreaterThan(0);
        await Assert.That(result.Value.Symbol).IsEqualTo("ProcessAsync");
    }

    // ── refactor move-to-file ────────────────────────────────────────────────

    [Test]
    public async Task MoveToFile_DryRun_DoesNotWriteFiles()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var destPath = ProjectPath("TestHelpers/AnotherType.cs");
        var result = await CommandMediator.SendAsync(
            new MoveToFileCommand(
                ProjectPath("TestHelpers/RefactorTestTypes.cs"),
                "AnotherType",
                NewFilePath: destPath,
                DryRun: true));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.Applied).IsFalse();
        await Assert.That(File.Exists(destPath)).IsFalse();
    }

    [Test]
    public async Task MoveToFile_CreatesNewFileWithType()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var destPath = ProjectPath("TestHelpers/AnotherType.cs");
        var result = await CommandMediator.SendAsync(
            new MoveToFileCommand(
                ProjectPath("TestHelpers/RefactorTestTypes.cs"),
                "AnotherType",
                NewFilePath: destPath));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.Applied).IsTrue();
        await Assert.That(File.Exists(destPath)).IsTrue();

        var newContent = await File.ReadAllTextAsync(destPath);
        await Assert.That(newContent).Contains("AnotherType");
        await Assert.That(newContent).Contains("namespace");
    }

    [Test]
    public async Task MoveToFile_RemovesTypeFromOriginal()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var srcPath = ProjectPath("TestHelpers/RefactorTestTypes.cs");
        var destPath = ProjectPath("TestHelpers/MultiTypeFile.cs");

        await CommandMediator.SendAsync(
            new MoveToFileCommand(srcPath, "MultiTypeFile", NewFilePath: destPath));

        var originalContent = await File.ReadAllTextAsync(srcPath);
        await Assert.That(originalContent).DoesNotContain("class MultiTypeFile");
    }

    // ── refactor convert-body ────────────────────────────────────────────────

    [Test]
    public async Task ConvertBody_ExpressionToBlock_Succeeds()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        // Counter.GetCount() is an expression body: => count
        var srcPath = ProjectPath("TestHelpers/RefactorTestTypes.cs");
        var result = await CommandMediator.SendAsync(
            new ConvertBodyCommand(srcPath, 9, "GetCount"));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.EditApplied).IsTrue();

        var content = await File.ReadAllTextAsync(srcPath);
        // Should now have a block body
        await Assert.That(content).Contains("return count");
    }

    [Test]
    public async Task ConvertBody_BlockToExpression_Succeeds()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        // Counter.GetLabel() has a block body with single return
        var srcPath = ProjectPath("TestHelpers/RefactorTestTypes.cs");
        var result = await CommandMediator.SendAsync(
            new ConvertBodyCommand(srcPath, 11, "GetLabel"));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.EditApplied).IsTrue();

        var content = await File.ReadAllTextAsync(srcPath);
        await Assert.That(content).Contains("=>");
    }

    // ── refactor encapsulate-field ────────────────────────────────────────────

    [Test]
    public async Task EncapsulateField_CreatesProperty()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        // Counter has: public int count = 0;  (line 6)
        var srcPath = ProjectPath("TestHelpers/RefactorTestTypes.cs");
        var result = await CommandMediator.SendAsync(
            new EncapsulateFieldCommand(srcPath, 6, "count"));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.EditApplied).IsTrue();

        var content = await File.ReadAllTextAsync(srcPath);
        // Should have a property named Count (capitalized)
        await Assert.That(content).Contains("Count");
        await Assert.That(content).Contains("get;");
    }
}
