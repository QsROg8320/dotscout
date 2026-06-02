using DotScout.Application.Queries.Inspect;
using DotScout.E2E.Tests.Infrastructure;

namespace DotScout.E2E.Tests.Commands;

public class InspectCommandsE2ETests : E2ETestBase
{
    // ── inspect callers ────────────────────────────────────────────────────────

    [Test]
    public async Task Callers_VirtualMethod_ReturnsCaller()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        // OrderService.ProcessAsync (line 19) is called from PriorityOrderService
        var result = await QueryMediator.QueryAsync(
            new CallersQuery(ProjectPath("Services/OrderService.cs"), 19, "ProcessAsync", 50, 0));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.Symbol).IsEqualTo("ProcessAsync");
        // Should find at least the call in PriorityOrderService
        await Assert.That(result.Value.Callers).IsNotEmpty();
    }

    [Test]
    public async Task Callers_Pagination_Works()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var result = await QueryMediator.QueryAsync(
            new CallersQuery(ProjectPath("Services/OrderService.cs"), 19, "ProcessAsync", 1, 0));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.Callers.Count).IsLessThanOrEqualTo(1);
    }

    // ── inspect callees ────────────────────────────────────────────────────────

    [Test]
    public async Task Callees_Method_ReturnsCallees()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        // ProcessAsync calls CalculateTotal, _repository.SaveAsync, _logger.Log
        var result = await QueryMediator.QueryAsync(
            new CalleesQuery(ProjectPath("Services/OrderService.cs"), 19, "ProcessAsync", 50, 0));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.Callees).IsNotEmpty();
        await Assert.That(result.Value.Symbol).IsEqualTo("ProcessAsync");
    }

    [Test]
    public async Task Callees_ContainsKnownCallee()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var result = await QueryMediator.QueryAsync(
            new CalleesQuery(ProjectPath("Services/OrderService.cs"), 19, "ProcessAsync", 50, 0));

        await Assert.That(result.IsSuccess).IsTrue();
        // CalculateTotal is called from ProcessAsync
        await Assert.That(result.Value.Callees.Any(c => c.Name.Contains("CalculateTotal"))).IsTrue();
    }

    // ── inspect inheritance ────────────────────────────────────────────────────

    [Test]
    public async Task Inheritance_DerivedClass_ReturnsBaseChain()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var result = await QueryMediator.QueryAsync(
            new InheritanceQuery("RichProject.Services.PriorityOrderService"));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.TypeName).IsNotNull();
        // PriorityOrderService inherits from OrderService
        await Assert.That(result.Value.BaseChain.Any(b => b.Name.Contains("OrderService"))).IsTrue();
    }

    [Test]
    public async Task Inheritance_BaseClass_ShowsInterfaces()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var result = await QueryMediator.QueryAsync(
            new InheritanceQuery("RichProject.Services.OrderService"));

        await Assert.That(result.IsSuccess).IsTrue();
        // OrderService implements IOrderService
        await Assert.That(result.Value.Interfaces.Any(i => i.Name.Contains("IOrderService"))).IsTrue();
    }

    // ── inspect implementors ───────────────────────────────────────────────────

    [Test]
    public async Task Implementors_Interface_ReturnsBothImplementors()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var result = await QueryMediator.QueryAsync(
            new ImplementorsQuery("RichProject.Services.IOrderService", 50, 0));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.Implementations.Count).IsGreaterThanOrEqualTo(2);
        var names = result.Value.Implementations.Select(i => i.Name).ToList();
        await Assert.That(names).Contains("OrderService");
        await Assert.That(names).Contains("PriorityOrderService");
    }

    [Test]
    public async Task Implementors_Pagination_Works()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var result = await QueryMediator.QueryAsync(
            new ImplementorsQuery("RichProject.Services.IOrderService", 1, 0));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.Implementations.Count).IsLessThanOrEqualTo(1);
    }

    // ── inspect overrides ──────────────────────────────────────────────────────

    [Test]
    public async Task Overrides_VirtualMethod_ReturnsOverrider()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        // ProcessAsync (line 19) in OrderService is virtual → PriorityOrderService overrides it
        var result = await QueryMediator.QueryAsync(
            new OverridesQuery(ProjectPath("Services/OrderService.cs"), 19, "ProcessAsync", 50, 0));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.Symbol).IsEqualTo("ProcessAsync");
        await Assert.That(result.Value.Overrides).IsNotEmpty();
        await Assert.That(result.Value.Overrides.Any(o => o.Name.Contains("ProcessAsync"))).IsTrue();
    }

    [Test]
    public async Task Overrides_NonVirtualMethod_ReturnsEmpty()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        // CalculateTotal (line 58) is private/non-virtual — no overrides
        var result = await QueryMediator.QueryAsync(
            new OverridesQuery(ProjectPath("Services/OrderService.cs"), 58, "CalculateTotal", 50, 0));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.Overrides).IsEmpty();
    }

    // ── inspect dead-code ──────────────────────────────────────────────────────

    [Test]
    public async Task DeadCode_AnalysisRunsWithoutError()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var result = await QueryMediator.QueryAsync(
            new DeadCodeQuery(IncludePublic: false, Limit: 50, Offset: 0));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.ScannedSymbols).IsGreaterThanOrEqualTo(0);
    }

    [Test]
    public async Task DeadCode_WithIncludePublic_ScansMoreSymbols()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var privateOnly = await QueryMediator.QueryAsync(
            new DeadCodeQuery(IncludePublic: false, Limit: 500, Offset: 0));
        var withPublic = await QueryMediator.QueryAsync(
            new DeadCodeQuery(IncludePublic: true, Limit: 500, Offset: 0));

        await Assert.That(privateOnly.IsSuccess).IsTrue();
        await Assert.That(withPublic.IsSuccess).IsTrue();
        await Assert.That(withPublic.Value.ScannedSymbols)
            .IsGreaterThanOrEqualTo(privateOnly.Value.ScannedSymbols);
    }

    // ── inspect metrics ────────────────────────────────────────────────────────

    [Test]
    public async Task Metrics_Method_ReturnsSingleMetrics()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var result = await QueryMediator.QueryAsync(
            new MetricsQuery(ProjectPath("Services/OrderService.cs"), "ProcessAsync"));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.SingleMetrics).IsNotNull();
        await Assert.That(result.Value.SingleMetrics!.CyclomaticComplexity).IsGreaterThanOrEqualTo(1);
    }

    [Test]
    public async Task Metrics_File_ReturnsAllMembersMetrics()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var result = await QueryMediator.QueryAsync(
            new MetricsQuery(ProjectPath("Services/OrderService.cs")));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.AllMetrics).IsNotNull();
        await Assert.That(result.Value.AllMetrics!).IsNotEmpty();
    }

    [Test]
    public async Task Metrics_NonExistentSymbol_ReturnsFail()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var result = await QueryMediator.QueryAsync(
            new MetricsQuery(ProjectPath("Services/OrderService.cs"), "NoSuchMethod"));

        await Assert.That(result.IsFailed).IsTrue();
    }

    // ── inspect dependency ─────────────────────────────────────────────────────

    [Test]
    public async Task Dependency_Class_ReturnsUsesAndUsedBy()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var result = await QueryMediator.QueryAsync(
            new DependencyQuery("RichProject.Services.OrderService"));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.TypeName).IsNotNull();
        // OrderService uses IOrderRepository
        await Assert.That(result.Value.Uses.Any(u => u.Name.Contains("IOrderRepository"))).IsTrue();
    }

    [Test]
    public async Task Dependency_InstabilityBetweenZeroAndOne()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var result = await QueryMediator.QueryAsync(
            new DependencyQuery("RichProject.Services.OrderService"));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.Instability).IsGreaterThanOrEqualTo(0.0);
        await Assert.That(result.Value.Instability).IsLessThanOrEqualTo(1.0);
    }
}
