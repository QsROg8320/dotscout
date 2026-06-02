---
name: dotscout-inspect
description: >
  Reference for DotScout inspect commands: callers, callees, inheritance,
  implementors, overrides, dead-code, dependency, metrics, project-info,
  solution-structure. Covers all parameters, examples, and JSON output shapes.
  Inspect commands analyze code structure and relationships without modifying files.
when_to_use: >
  Load when about to run any `dotscout inspect *` command, or when you need
  to understand call graphs, inheritance hierarchies, unused code, coupling
  metrics, or project/solution structure.
allowed-tools: PowerShell
---

# DotScout — Inspect Commands

Assume `dotscout` alias is configured and `dotscout.json` exists pointing to a `.csproj` file.

All inspect commands are read-only — they do not modify files.

**All parameters use named flags** — positional arguments are not supported.

---

## inspect callers

Find all methods/properties that call a given method.

**When to use:** Before changing a method's signature — understand who depends on it.

### Parameters

| Name | Type | Required | Default | Description |
|------|------|----------|---------|-------------|
| `--file` | string | yes | — | File containing the method definition |
| `--line` | int | yes | — | Line number of the method |
| `--symbol` | string | yes | — | Method name |
| `--limit` | int | no | 50 | Max callers to return |
| `--offset` | int | no | 0 | Skip first N callers |

### Examples

```powershell
dotscout inspect callers --file src/Domain/OrderService.cs --line 19 --symbol ProcessAsync
dotscout inspect callers --file src/Domain/OrderService.cs --line 19 --symbol ProcessAsync --limit 20 --offset 20
```

### Output

```json
{
  "data": {
    "callers": [
      {
        "file": "src/Application/Commands/PlaceOrder/PlaceOrderHandler.cs",
        "line": 28,
        "containingMethod": "HandleAsync",
        "context": "Application.Commands.PlaceOrder.PlaceOrderHandler"
      },
      {
        "file": "tests/E2E/OrderTests.cs",
        "line": 55,
        "containingMethod": "ProcessOrder_ShouldSave",
        "context": "Tests.E2E.OrderTests"
      }
    ]
  },
  "errors": [],
  "warnings": []
}
```

**Note:** `containingMethod` is the simple method name; `context` is the fully-qualified containing type (not source code text).


---

## inspect callees

Find all methods called by a given method (its direct call-level dependencies).

**When to use:** Understanding what a method delegates to — which services, repositories, or helpers it uses.

### Parameters

| Name | Type | Required | Default | Description |
|------|------|----------|---------|-------------|
| `--file` | string | yes | — | File containing the method |
| `--line` | int | yes | — | Line number of the method |
| `--symbol` | string | yes | — | Method name |
| `--limit` | int | no | 50 | Max callees |
| `--offset` | int | no | 0 | Skip first N |

### Examples

```powershell
dotscout inspect callees --file src/Domain/OrderService.cs --line 19 --symbol ProcessAsync
```

### Output

```json
{
  "data": {
    "callees": [
      {
        "name": "CalculateTotal",
        "fullName": "OrderService.CalculateTotal",
        "kind": "Method",
        "file": "src/Domain/OrderService.cs",
        "line": 58
      },
      {
        "name": "ThrowIfNull",
        "fullName": "ArgumentNullException.ThrowIfNull",
        "kind": "Method",
        "file": "src/Domain/OrderService.cs",
        "line": 1
      }
    ]
  },
  "errors": [],
  "warnings": []
}
```

**Note:** External symbols (BCL, NuGet) have no source location — their `line` will be `1` and `file` will be the caller's file path, not the callee's. Use `fullName` to identify them.


---

## inspect inheritance

Get the full inheritance chain for a type: base classes and implemented interfaces.

**When to use:** Understanding a type's contract and hierarchy before adding a new override or implementing an interface.

### Parameters

| Name | Type | Required | Default | Description |
|------|------|----------|---------|-------------|
| `--type` | string | yes | — | Fully qualified type name (e.g. `OrderService`, `Domain.OrderService`) |

### Examples

```powershell
dotscout inspect inheritance --type OrderService
```

### Output

```json
{
  "data": {
    "typeName": "Domain.OrderService",
    "baseChain": [
      { "name": "BaseService", "fullName": "Domain.BaseService", "file": "src/Domain/BaseService.cs", "line": 5, "isExternal": false }
    ],
    "interfaces": [
      { "name": "IOrderService", "fullName": "Domain.IOrderService", "file": "src/Domain/IOrderService.cs", "line": 3, "isExternal": false },
      { "name": "IDisposable", "fullName": "System.IDisposable", "isExternal": true, "assembly": "System.Runtime" }
    ],
    "derivedTypesInProject": [
      { "name": "PriorityOrderService", "fullName": "Domain.PriorityOrderService", "file": "src/Domain/PriorityOrderService.cs", "line": 8, "isExternal": false }
    ]
  },
  "errors": [],
  "warnings": []
}
```

**Note:** `baseChain` excludes `object` (always implicit). If a class has no custom base and no interfaces, the arrays will be empty — this is correct, not a bug. `derivedTypesInProject` lists known subclasses within the solution.


---

## inspect implementors

Find all types in the project that implement a given interface.

**When to use:** Before changing an interface contract — discover every class that must be updated.

### Parameters

| Name | Type | Required | Default | Description |
|------|------|----------|---------|-------------|
| `--type` | string | yes | — | Fully qualified interface name |
| `--limit` | int | no | 50 | Max results |
| `--offset` | int | no | 0 | Skip first N |

### Examples

```powershell
dotscout inspect implementors --type IOrderService
```

### Output

```json
{
  "data": {
    "interface": "Domain.IOrderService",
    "implementations": [
      {
        "fullName": "OrderService",
        "kind": "Class",
        "file": "src/Domain/OrderService.cs",
        "line": 10
      },
      {
        "fullName": "PriorityOrderService",
        "kind": "Class",
        "file": "src/Domain/PriorityOrderService.cs",
        "line": 5
      }
    ]
  },
  "errors": [],
  "warnings": []
}
```

**Note:** Field is `implementations` (not `implementors`). Each entry has `line` (start line) and `kind`, not `loc`.


---

## inspect overrides

Find all types that override a virtual or abstract member.

**When to use:** Before changing a virtual method — discover all subclasses that override it.

### Parameters

| Name | Type | Required | Default | Description |
|------|------|----------|---------|-------------|
| `--file` | string | yes | — | File containing the virtual/abstract member |
| `--line` | int | yes | — | Line of the member |
| `--symbol` | string | yes | — | Member name |
| `--limit` | int | no | 50 | Max results |
| `--offset` | int | no | 0 | Skip first N |

### Examples

```powershell
dotscout inspect overrides --file src/Domain/OrderService.cs --line 19 --symbol ProcessAsync
```

### Output

```json
{
  "data": {
    "overrides": [
      {
        "file": "src/Domain/PriorityOrderService.cs",
        "line": 12,
        "containingType": "PriorityOrderService",
        "signature": "public override async Task ProcessAsync(Order order, CancellationToken ct = default)"
      }
    ]
  },
  "errors": [],
  "warnings": []
}
```

---

## inspect dead-code

Find symbols that have no references in the project (potentially unused code).

**When to use:** Code cleanup — identifying private or internal symbols that can safely be removed. Public symbols are excluded by default (may be part of a public API).

### Parameters

| Name | Type | Required | Default | Description |
|------|------|----------|---------|-------------|
| `--include-public` | bool flag | no | false | Include public symbols in the scan |
| `--limit` | int | no | 50 | Max results |
| `--offset` | int | no | 0 | Skip first N |

### Examples

```powershell
dotscout inspect dead-code
dotscout inspect dead-code --include-public
```

**Note:** Results include generated symbols from `obj/` folders (Roslyn source generators, PolySharp polyfills). Filter by `file` to exclude `obj/` paths when reviewing results.


### Output

```json
{
  "data": {
    "deadSymbols": [
      {
        "fullName": "OrderService.LegacyCalculate",
        "kind": "method",
        "accessibility": "private",
        "file": "src/Domain/OrderService.cs",
        "loc": "88-95"
      },
      {
        "fullName": "UnusedHelper",
        "kind": "class",
        "accessibility": "internal",
        "file": "src/Infrastructure/UnusedHelper.cs",
        "loc": "1-20"
      }
    ],
    "total": 2
  },
  "errors": [],
  "warnings": []
}
```

---

## inspect dependency

Analyze coupling and instability for a type: what types it depends on and what depends on it.

**When to use:** Architecture reviews — identifying types that have too many dependencies or are depended on by many others.

### Parameters

| Name | Type | Required | Default | Description |
|------|------|----------|---------|-------------|
| `--type` | string | yes | — | Fully qualified type name |

### Examples

```powershell
dotscout inspect dependency --type OrderService
```

### Output

```json
{
  "data": {
    "typeName": "Domain.OrderService",
    "file": "src/Domain/OrderService.cs",
    "afferentCoupling": 3,
    "efferentCoupling": 5,
    "instability": 0.625,
    "uses": [
      { "name": "IOrderRepository", "fullName": "Domain.IOrderRepository", "kind": "Interface", "isExternal": false, "relation": "field" },
      { "name": "Order", "fullName": "Domain.Order", "kind": "Class", "isExternal": false, "relation": "parameter" }
    ],
    "usedBy": [
      { "name": "PlaceOrderHandler", "fullName": "Application.PlaceOrderHandler", "kind": "Class", "isExternal": false, "relation": "field" }
    ]
  },
  "errors": [],
  "warnings": []
}
```

**Note:** Fields are `uses`/`usedBy` (not `dependsOn`/`dependedOnBy`). Each entry is a `DependencyRef` object with `name`, `fullName`, `kind`, `isExternal`, `relation` (`"field"`, `"return-type"`, or `"parameter"`).

`instability = efferentCoupling / (afferentCoupling + efferentCoupling)`. Value 0 = maximally stable, 1 = maximally unstable.

---

## inspect metrics

Calculate code quality metrics: cyclomatic complexity, lines of code, maintainability index.

**When to use:** Identifying complex methods that need refactoring, or verifying a new implementation isn't too complex.

### Parameters

| Name | Type | Required | Default | Description |
|------|------|----------|---------|-------------|
| `--file` | string | yes | — | Path to the `.cs` file |
| `--symbol` | string | no | null | Symbol name for single-symbol metrics; omit to get all symbols in the file |
| `--limit` | int | no | 100 | Max symbols when listing file-wide metrics |
| `--offset` | int | no | 0 | Skip first N |

### Examples

```powershell
# Metrics for all symbols in a file
dotscout inspect metrics --file src/Domain/OrderService.cs

# Metrics for one method
dotscout inspect metrics --file src/Domain/OrderService.cs --symbol ProcessAsync
```

### Output (single symbol)

```json
{
  "data": {
    "file": "src/Domain/OrderService.cs",
    "symbol": "ProcessAsync",
    "singleMetrics": {
      "name": "ProcessAsync",
      "kind": "method",
      "loc": "19",
      "linesOfCode": 17,
      "cyclomaticComplexity": 3,
      "maintainabilityIndex": 85,
      "rating": "Good"
    }
  },
  "errors": [],
  "warnings": []
}
```

### Output (all symbols)

```json
{
  "data": {
    "file": "src/Domain/OrderService.cs",
    "allMetrics": [
      {
        "name": "ProcessAsync",
        "kind": "method",
        "loc": "19",
        "linesOfCode": 17,
        "cyclomaticComplexity": 3,
        "maintainabilityIndex": 85,
        "rating": "Good"
      },
      {
        "name": "ValidateOrder",
        "kind": "method",
        "loc": "75",
        "linesOfCode": 22,
        "cyclomaticComplexity": 8,
        "maintainabilityIndex": 45,
        "rating": "Poor"
      }
    ]
  },
  "errors": [],
  "warnings": []
}
```

**Rating scale** is based on **cyclomatic complexity** (not MI): `Good` (≤ 5), `Moderate` (6–10), `Poor` (> 10). The `maintainabilityIndex` field is informational only and does not determine the rating.

---

## inspect project-info

Show project metadata: target framework, language version, NuGet packages, project references.

**When to use:** Understanding what a project targets before adding dependencies.

### Parameters

| Name | Type | Required | Default | Description |
|------|------|----------|---------|-------------|
| `--project` | string | no | null | Path to `.csproj`; defaults to the configured project |

### Examples

```powershell
dotscout inspect project-info
dotscout inspect project-info --project src/MyApp/MyApp.csproj
```

### Output

```json
{
  "data": {
    "name": "MyApp",
    "path": "src/MyApp/MyApp.csproj",
    "targetFramework": "net10.0",
    "languageVersion": "latest",
    "packages": [
      { "name": "FluentResults", "version": "3.15.2" },
      { "name": "FluentValidation", "version": "11.9.0" }
    ],
    "projectReferences": []
  },
  "errors": [],
  "warnings": []
}
```

---

## inspect solution-structure

Show the solution structure: all projects and their source files.

**When to use:** Getting a bird's-eye view of a solution before navigating into specific projects.

### Parameters

None.

### Examples

```powershell
dotscout inspect solution-structure
```

**Note:** File lists include files from `obj/` build output and NuGet cache. Use `file` values to filter to only hand-written `.cs` files if needed.


### Output

```json
{
  "data": {
    "solution": "MyApp.sln",
    "projects": [
      {
        "name": "MyApp.Domain",
        "path": "src/MyApp.Domain/MyApp.Domain.csproj",
        "files": [
          "src/MyApp.Domain/Entities/Order.cs",
          "src/MyApp.Domain/Interfaces/IOrderRepository.cs"
        ]
      },
      {
        "name": "MyApp.Application",
        "path": "src/MyApp.Application/MyApp.Application.csproj",
        "files": [
          "src/MyApp.Application/Queries/ListSymbols/ListSymbolsHandler.cs"
        ]
      }
    ]
  },
  "errors": [],
  "warnings": []
}
```
