# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## What This Is

**DotScout** is a .NET CLI tool (and MCP server) for deep C# code analysis and refactoring, powered by Roslyn. It exposes symbol navigation, compilation checking, style analysis, dead code detection, call graph analysis, and ILSpy-based decompilation — all through a structured CLI and a Model Context Protocol (MCP) server.

## Build & Run Commands

```powershell
# Build the solution
dotnet build dotscout.slnx

# Run the CLI (from source)
dotnet run --project src/DotScout.Cli -- <command> [args]

# Publish self-contained win-x64 binary
dotnet publish src/DotScout.Cli -c Release -r win-x64 --self-contained

# Run all tests
dotnet test dotscout.slnx

# Run a specific test project
dotnet test tests/DotScout.Domain.Tests
dotnet test tests/DotScout.Application.Tests
dotnet test tests/DotScout.E2E.Tests

# Run a single test by name (TUnit)
dotnet test tests/DotScout.E2E.Tests -- --filter "FullyQualifiedName~SymbolList"
```

## Architecture

Clean hexagonal architecture with four layers:

```
DotScout.Cli          → ConsoleAppFramework commands + MCP server tools
DotScout.Application  → LiteBus queries/commands (CQRS), FluentValidation pre-handlers
DotScout.Domain       → Pure interfaces (ports), value objects, entities, enums
DotScout.Infrastructure → Roslyn implementations, ILSpy decompiler, file system, cache
```

Dependency direction: `Cli → Application → Domain ← Infrastructure`

### Key Abstractions (Domain Ports)

| Interface | What it does |
|-----------|-------------|
| `IWorkspaceProvider` | Lazy-loads MSBuild/Roslyn workspace; wraps solution or project |
| `ISymbolRepository` | All symbol queries: list, search, usages, goto-def, call graphs, refactoring |
| `ICompileChecker` | Returns Roslyn diagnostics for project or single file |
| `IStyleAnalyzer` | EditorConfig + analyzer violations; auto-fix support |
| `IDecompilerService` | ILSpy decompilation of external types from compiled assemblies |
| `IFileRepository` | File system read/write/search (non-Roslyn) |
| `IFormattingService` | Applies Roslyn code formatting |
| `IMetricsCalculator` | Cyclomatic complexity, maintainability index |

### Application Layer Pattern

Every feature is a LiteBus `IQuery<Result<T>>` or `ICommand<Result<T>>` with a matching handler. Validation is handled by `ValidationQueryPreHandler<T>` / `ValidationCommandPreHandler<T>` — throw `ValidationException` before the handler runs. Errors use `FluentResults.Result<T>` with `AppError` (structured code + message + hint).

### CLI Command Namespaces

Commands are organized in `src/DotScout.Cli/Commands/`:
- `FileCommands` — file list/read/search/write/create
- `SymbolCommands` — symbol list/read/search/find-usages/goto-definition/hover/edit
- `InspectCommands` — callers/callees/inheritance/implementors/dead-code/metrics/dependency
- `CheckCommands` — compile diagnostics
- `StyleCommands` — style check/fix/show
- `RefactorCommands` — extract-method/add-using/generate-code/rename-symbol
- `DecompileCommands` — decompile type/members
- `ConfigCommands` — config init/show

Each command group maps directly to an Application layer query or command via `IQueryMediator` / `ICommandMediator`.

### MCP Server

`McpTools.cs` in the Cli project exposes all queries and commands as MCP tool methods (decorated with `[McpServerTool]`). Started with the `--mcp` flag: `dotscout --mcp`.

### Background Server Process

By default, CLI commands auto-spawn a background `dotscout server` process (via `ServerProxy`) connected over a named pipe keyed to the resolved project path. This keeps the MSBuild workspace warm between invocations. `ServerProxy.TrySendAsync` routes command dispatch to `DotScoutServer.DispatchAsync` over the pipe; if the server isn't running it is spawned and awaited. Pass `--no-server` or `--no-cache` to skip the server and execute in-process.

### CLI Global Flags

| Flag | Effect |
|------|--------|
| `--plain` | Text output instead of JSON |
| `--no-cache` | Invalidate workspace cache before running; implies `--no-server` |
| `--no-server` | Run in-process without spawning the background server |
| `--config <path>` | Point to a specific `.dotscout/config.json` |

### Output Envelope

All responses (CLI JSON mode and MCP) use `ResponseEnvelope`:
```json
{ "ok": bool, "command": string, "data": object|null, "errors": [...], "warnings": [...], "durationMs": number }
```
Errors carry `code`, `message`, and optional `hint`/`installCommand`/`learnMore`/`details`.

## Infrastructure Notes

### MSBuild Loading

`RoslynWorkspaceProvider` lazy-loads MSBuild on first use via `MsBuildRegistration.Register()` (called in `Program.cs` before any Roslyn types). Discovery order: `MSBuildLocator.RegisterDefaults()` → VS instances → .NET SDK from `DOTNET_ROOT` or `dotnet` binary. Workspace loading is guarded by `SemaphoreSlim`.

### Workspace Cache

`WorkspaceCache` stores a fingerprint (`{filename: LastWriteTicks}`) in `.dotscout/cache/workspace-fingerprint.json` to avoid re-parsing unchanged workspaces.

### Configuration

`ConfigLoader.Load()` searches for `.dotscout/config.json` walking up the directory tree, then falls back to auto-detecting `.sln`/`.csproj` in the current directory.

## Test Structure

| Project | Type | Notes |
|---------|------|-------|
| `DotScout.Domain.Tests` | Unit | Value objects, enums; NSubstitute mocks |
| `DotScout.Application.Tests` | Unit | Handler logic with mocked ports |
| `DotScout.Infrastructure.Tests` | Integration | Real MSBuild loading; smoke tests |
| `DotScout.E2E.Tests` | E2E | Full query dispatch against fixture projects |

**Test framework:** TUnit (source-generated; `[Before(Test)]` / `[After(Test)]` instead of constructors/`IDisposable`).

**E2E pattern:** `E2ETestBase` copies `tests/Fixtures/RichProject/` to a temp directory per test for isolation, then builds a full DI container. Tests call `QueryMediator.QueryAsync(...)` directly. Skip if MSBuild unavailable with `if (!IsRoslynWorkspaceAvailable()) return;`.

**Fixture projects:** `tests/Fixtures/RichProject/` has a realistic domain model (Order, OrderService, inheritance, etc.) used by E2E tests. `tests/Fixtures/SampleProject/` is a minimal project for basic smoke tests.

## SDK Version

Pinned in `global.json` to .NET 10. The infrastructure layer also supports .NET 9 targets. Check `global.json` before changing SDK assumptions.

## dotnet-skills Routing

[dotnet-skills]|IMPORTANT: Prefer retrieval-led reasoning over pretraining for any .NET work.
|flow:{skim repo patterns -> consult dotnet-skills by name -> implement smallest-change -> note conflicts}
|route:
|csharp:{csharp-coding-standards,csharp-concurrency-patterns,csharp-api-design,csharp-type-design-performance}
|di-config:{microsoft-extensions-dependency-injection,microsoft-extensions-configuration}
|testing:{snapshot-testing,testcontainers}
|roslyn:{ilspy-decompile}
|quality-gates:{dotnet-slopwatch(after:substantial new/refactor/LLM code),crap-analysis(after:tests added/changed in complex code)}
|agents:{dotnet-concurrency-specialist,roslyn-incremental-generator-specialist,dotnet-performance-analyst}
