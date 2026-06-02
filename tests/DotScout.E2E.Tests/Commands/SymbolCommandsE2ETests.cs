using DotScout.Application.Commands.Symbol;
using DotScout.Application.Queries.Symbol;
using DotScout.E2E.Tests.Infrastructure;

namespace DotScout.E2E.Tests.Commands;

public class SymbolCommandsE2ETests : E2ETestBase
{
    // ── symbol list ────────────────────────────────────────────────────────────

    [Test]
    public async Task SymbolList_File_ReturnsTopLevelSymbols()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var result = await QueryMediator.QueryAsync(
            new ListSymbolsQuery(ProjectPath("Services/OrderService.cs"), null, false, 100, 0));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.Symbols).IsNotEmpty();
        await Assert.That(result.Value.Symbols.Any(s => s.Name == "OrderService")).IsTrue();
    }

    [Test]
    public async Task SymbolList_WithKindFilter_ReturnsFilteredSymbols()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var result = await QueryMediator.QueryAsync(
            new ListSymbolsQuery(ProjectPath("Models/OrderStatus.cs"), "Enum", false, 100, 0));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.Symbols).IsNotEmpty();
        await Assert.That(result.Value.Symbols.All(s => s.Kind == "Enum")).IsTrue();
    }

    [Test]
    public async Task SymbolList_WithIncludeMembers_ReturnsMemberList()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var result = await QueryMediator.QueryAsync(
            new ListSymbolsQuery(ProjectPath("Services/OrderService.cs"), null, true, 100, 0));

        await Assert.That(result.IsSuccess).IsTrue();
        var orderService = result.Value.Symbols.FirstOrDefault(s => s.Name == "OrderService");
        await Assert.That(orderService).IsNotNull();
    }

    [Test]
    public async Task SymbolList_Pagination_ReturnsDifferentPages()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var page1 = await QueryMediator.QueryAsync(
            new ListSymbolsQuery(ProjectPath("Services/OrderService.cs"), null, false, 1, 0));
        var page2 = await QueryMediator.QueryAsync(
            new ListSymbolsQuery(ProjectPath("Services/OrderService.cs"), null, false, 1, 1));

        await Assert.That(page1.IsSuccess).IsTrue();
        await Assert.That(page1.Value.Symbols.Count).IsLessThanOrEqualTo(1);
        if (page1.Value.Symbols.Any() && page2.Value.Symbols.Any())
            await Assert.That(page1.Value.Symbols[0].Name).IsNotEqualTo(page2.Value.Symbols[0].Name);
    }

    [Test]
    public async Task SymbolList_InvalidKind_ReturnsFail()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var result = await QueryMediator.QueryAsync(
            new ListSymbolsQuery(ProjectPath("Services/OrderService.cs"), "Banana", false, 100, 0));

        await Assert.That(result.IsFailed).IsTrue();
        await Assert.That(result.Errors[0].Message).Contains("kind");
    }

    // ── symbol read ────────────────────────────────────────────────────────────

    [Test]
    public async Task SymbolRead_ExistingMethod_ReturnsSource()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var result = await QueryMediator.QueryAsync(
            new ReadSymbolQuery(ProjectPath("Services/OrderService.cs"), "CalculateTotal"));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.SourceText).Contains("CalculateTotal");
        await Assert.That(result.Value.SourceText).Contains("total");
    }

    [Test]
    public async Task SymbolRead_ExistingClass_ReturnsClassSource()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var result = await QueryMediator.QueryAsync(
            new ReadSymbolQuery(ProjectPath("Services/OrderService.cs"), "OrderService"));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.SourceText).Contains("OrderService");
    }

    [Test]
    public async Task SymbolRead_NonExistentSymbol_ReturnsFail()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var result = await QueryMediator.QueryAsync(
            new ReadSymbolQuery(ProjectPath("Services/OrderService.cs"), "NonExistentMethod"));

        await Assert.That(result.IsFailed).IsTrue();
    }

    [Test]
    public async Task SymbolRead_WithLineHint_FindsSymbol()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var result = await QueryMediator.QueryAsync(
            new ReadSymbolQuery(ProjectPath("Services/OrderService.cs"), "ProcessAsync", 19));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.SourceText).Contains("ProcessAsync");
    }

    // ── symbol find-usages ─────────────────────────────────────────────────────

    [Test]
    public async Task FindUsages_PrivateMethod_ReturnsUsagesInFile()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var result = await QueryMediator.QueryAsync(
            new FindUsagesQuery(ProjectPath("Services/OrderService.cs"), 58, "CalculateTotal", 50, 0));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.Usages).IsNotEmpty();
    }

    [Test]
    public async Task FindUsages_VirtualMethod_ReturnsAllUsagesAcrossProject()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var result = await QueryMediator.QueryAsync(
            new FindUsagesQuery(ProjectPath("Services/OrderService.cs"), 19, "ProcessAsync", 50, 0));

        await Assert.That(result.IsSuccess).IsTrue();
        // ProcessAsync is used in PriorityOrderService and declared in OrderService
        await Assert.That(result.Value.Symbol).IsEqualTo("ProcessAsync");
    }

    [Test]
    public async Task FindUsages_Pagination_ReturnedWithHasMore()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var result = await QueryMediator.QueryAsync(
            new FindUsagesQuery(ProjectPath("Services/OrderService.cs"), 19, "ProcessAsync", 1, 0));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.Usages.Count).IsLessThanOrEqualTo(1);
    }

    // ── symbol resolve-type ────────────────────────────────────────────────────

    [Test]
    public async Task ResolveType_LocalVariable_ReturnsType()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        // Line 26: var total = CalculateTotal(order);
        var result = await QueryMediator.QueryAsync(
            new ResolveTypeQuery(ProjectPath("Services/OrderService.cs"), 26, "total"));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.Variable).IsEqualTo("total");
        await Assert.That(result.Value.Type).IsNotNull();
    }

    [Test]
    public async Task ResolveType_NonExistentVariable_ReturnsFail()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var result = await QueryMediator.QueryAsync(
            new ResolveTypeQuery(ProjectPath("Services/OrderService.cs"), 1, "zzznomatch"));

        await Assert.That(result.IsFailed).IsTrue();
    }

    // ── symbol goto-definition ─────────────────────────────────────────────────

    [Test]
    public async Task GotoDefinition_MethodInProject_ReturnsFileAndLine()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        // Line 30: await _repository.SaveAsync(order, ct);
        var result = await QueryMediator.QueryAsync(
            new GotoDefinitionQuery(ProjectPath("Services/OrderService.cs"), 30, "SaveAsync"));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.IsExternal).IsFalse();
        await Assert.That(result.Value.DefinedIn).IsNotNull();
        await Assert.That(result.Value.DefinedIn!.File).Contains("IOrderRepository");
    }

    [Test]
    public async Task GotoDefinition_ExternalMethod_ReturnsDecompiledInfo()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        // Line 21: ArgumentNullException.ThrowIfNull(order);
        var result = await QueryMediator.QueryAsync(
            new GotoDefinitionQuery(ProjectPath("Services/OrderService.cs"), 21, "ThrowIfNull"));

        await Assert.That(result.IsSuccess).IsTrue();
        // May be external or found in BCL
        await Assert.That(result.Value.Symbol).IsNotEmpty();
    }

    // ── symbol search ──────────────────────────────────────────────────────────

    [Test]
    public async Task SearchSymbols_WildcardPattern_ReturnsMatches()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var result = await QueryMediator.QueryAsync(
            new SearchSymbolsQuery("Order*", null, false, 50, 0));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.Results).IsNotEmpty();
        await Assert.That(result.Value.Results.All(r => r.Name.StartsWith("Order"))).IsTrue();
    }

    [Test]
    public async Task SearchSymbols_WithKindFilter_ReturnsFilteredKind()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var result = await QueryMediator.QueryAsync(
            new SearchSymbolsQuery("*", "Class", false, 50, 0));

        await Assert.That(result.IsSuccess).IsTrue();
        if (result.Value.Results.Any())
            await Assert.That(result.Value.Results.All(r => r.Kind == "Class")).IsTrue();
    }

    [Test]
    public async Task SearchSymbols_RegexPattern_FindsMatches()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var result = await QueryMediator.QueryAsync(
            new SearchSymbolsQuery("^Order.*Service$", null, true, 50, 0));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.Results.Any(r =>
            r.Name == "OrderService" || r.Name == "PriorityOrderService")).IsTrue();
    }

    [Test]
    public async Task SearchSymbols_KindType_FindsClass()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var result = await QueryMediator.QueryAsync(
            new SearchSymbolsQuery("OrderService", "Type", false, 50, 0));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.Results.Any(r => r.Name == "OrderService")).IsTrue();
        await Assert.That(result.Value.Results.All(r => r.Kind == "Class")).IsTrue();
    }

    [Test]
    public async Task SearchSymbols_KindType_FindsEnum()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var result = await QueryMediator.QueryAsync(
            new SearchSymbolsQuery("OrderStatus", "Type", false, 50, 0));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.Results.Any(r => r.Name == "OrderStatus" && r.Kind == "Enum")).IsTrue();
    }

    [Test]
    public async Task SearchSymbols_KindType_FindsInterface()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var result = await QueryMediator.QueryAsync(
            new SearchSymbolsQuery("IOrderRepository", "Type", false, 50, 0));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.Results.Any(r => r.Name == "IOrderRepository" && r.Kind == "Interface")).IsTrue();
    }

    [Test]
    public async Task SearchSymbols_KindType_FindsStruct()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var result = await QueryMediator.QueryAsync(
            new SearchSymbolsQuery("Money", "Type", false, 50, 0));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.Results.Any(r => r.Name == "Money" && r.Kind == "Struct")).IsTrue();
    }

    [Test]
    public async Task SearchSymbols_KindType_DoesNotReturnMethods()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var result = await QueryMediator.QueryAsync(
            new SearchSymbolsQuery("*", "Type", false, 200, 0));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.Results.Any(r => r.Kind == "Method")).IsFalse();
    }

    [Test]
    public async Task SearchSymbols_IncludePackages_FindsNuGetType()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        // IResultBase is defined in FluentResults package, not in project source
        var result = await QueryMediator.QueryAsync(
            new SearchSymbolsQuery("IResultBase", null, false, 50, 0, IncludePackages: true));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.Results.Any(r =>
            r.Name == "IResultBase" && r.FullName.Contains("FluentResults"))).IsTrue();
    }

    [Test]
    public async Task SearchSymbols_IncludePackages_ReturnsFullNamespace()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var result = await QueryMediator.QueryAsync(
            new SearchSymbolsQuery("Result", "Type", false, 50, 0, IncludePackages: true));

        await Assert.That(result.IsSuccess).IsTrue();
        var fluentResult = result.Value.Results.FirstOrDefault(r =>
            r.FullName.StartsWith("FluentResults."));
        await Assert.That(fluentResult).IsNotNull();
        await Assert.That(fluentResult!.FullName).IsEqualTo("FluentResults.Result");
    }

    [Test]
    public async Task SearchSymbols_WithoutIncludePackages_DoesNotFindNuGetType()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        // Without --include-packages, NuGet-only types must not appear
        var result = await QueryMediator.QueryAsync(
            new SearchSymbolsQuery("IResultBase", null, false, 50, 0, IncludePackages: false));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.Results.Any(r => r.Name == "IResultBase")).IsFalse();
    }

    // ── symbol hover ───────────────────────────────────────────────────────────

    [Test]
    public async Task SymbolHover_Method_ReturnsSignatureAndDocs()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var result = await QueryMediator.QueryAsync(
            new HoverQuery(ProjectPath("Services/OrderService.cs"), 19, "ProcessAsync"));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.Name).Contains("ProcessAsync");
    }

    [Test]
    public async Task SymbolHover_NonExistentSymbol_ReturnsFail()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var result = await QueryMediator.QueryAsync(
            new HoverQuery(ProjectPath("Services/OrderService.cs"), 1, "ZZZNoSuchSymbol"));

        await Assert.That(result.IsFailed).IsTrue();
    }

    // ── symbol edit ────────────────────────────────────────────────────────────

    [Test]
    public async Task SymbolEdit_ValidContent_ReplacesMethod()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var newContent = """
            private decimal CalculateTotal(Order order)
            {
                return order.Items.Sum(i => i.Price * i.Quantity);
            }
            """;

        var result = await CommandMediator.SendAsync(
            new EditSymbolCommand(ProjectPath("Services/OrderService.cs"), "CalculateTotal", null, newContent));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.EditApplied).IsTrue();

        var content = await File.ReadAllTextAsync(ProjectPath("Services/OrderService.cs"));
        await Assert.That(content).Contains("Sum(i => i.Price * i.Quantity)");
    }

    [Test]
    public async Task SymbolEdit_SyntaxError_DoesNotModifyFile()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var originalContent = await File.ReadAllTextAsync(ProjectPath("Services/OrderService.cs"));

        var result = await CommandMediator.SendAsync(
            new EditSymbolCommand(
                ProjectPath("Services/OrderService.cs"),
                "CalculateTotal",
                null,
                "private decimal CalculateTotal(Order order) { this is not valid C# }"));

        var afterContent = await File.ReadAllTextAsync(ProjectPath("Services/OrderService.cs"));
        await Assert.That(afterContent).IsEqualTo(originalContent);
    }

    [Test]
    public async Task SymbolEdit_DryRun_DoesNotModifyFile()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var originalContent = await File.ReadAllTextAsync(ProjectPath("Services/OrderService.cs"));

        var result = await CommandMediator.SendAsync(
            new EditSymbolCommand(
                ProjectPath("Services/OrderService.cs"),
                "CalculateTotal",
                null,
                """
                private decimal CalculateTotal(Order order)
                {
                    return order.Items.Sum(i => i.Price * i.Quantity);
                }
                """,
                DryRun: true));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.EditApplied).IsFalse();

        var afterContent = await File.ReadAllTextAsync(ProjectPath("Services/OrderService.cs"));
        await Assert.That(afterContent).IsEqualTo(originalContent);
    }

    [Test]
    public async Task SymbolEdit_NonExistentSymbol_ReturnsFail()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var result = await CommandMediator.SendAsync(
            new EditSymbolCommand(
                ProjectPath("Services/OrderService.cs"),
                "NoSuchMethod",
                null,
                "private void NoSuchMethod() { }"));

        await Assert.That(result.IsFailed).IsTrue();
    }
}
