---
name: dotscout-symbol
description: >
  Reference for DotScout symbol commands: symbol list, read, find-usages,
  reference-count, goto-definition, goto-implementation, resolve-type, search,
  hover, context, edit. Covers all parameters, examples, and JSON output shapes.
  Symbol commands use Roslyn semantic analysis — they understand types and
  declarations, not just text.
when_to_use: >
  Load when about to run any `dotscout symbol *` command, when you need to
  read or edit a specific method/class/property, find usages, navigate to
  definitions, or understand a symbol's type and metadata.
allowed-tools: PowerShell
---

# DotScout — Symbol Commands

Assume `dotscout` alias is configured and `dotscout.json` exists pointing to a `.csproj` file.

Symbol commands use Roslyn semantic analysis — they understand types, not just text. First call may be slow while the workspace loads; the background server keeps it warm between calls.

**All parameters use named flags** — positional arguments are not supported.

**Common pattern:** many commands require `--file` + `--line` + `--symbol` to pinpoint a specific declaration when the name alone is ambiguous (overloaded methods, same name in different files).

---

## symbol list

List all top-level symbols declared in a file. Optionally include members.

**When to use:** Orientation — understanding what a file contains before diving into individual symbols.

### Parameters

| Name | Type | Required | Default | Description |
|------|------|----------|---------|-------------|
| `--file` | string | yes | — | Path to the `.cs` file |
| `--kind` | string | no | all | Filter: `Class`, `Interface`, `Enum`, `Struct`, `Delegate`, `Record`, `Method`, `Property`, `Field`, `Event` |
| `--include-members` | bool flag | no | false | Also return member symbols for each type |
| `--limit` | int | no | 100 | Max symbols to return |
| `--offset` | int | no | 0 | Skip first N symbols |

### Examples

```powershell
# List all top-level types
dotscout symbol list --file src/Domain/OrderService.cs

# List only methods
dotscout symbol list --file src/Domain/OrderService.cs --kind Method

# List types and all their members
dotscout symbol list --file src/Domain/OrderService.cs --include-members
```

### Output

```json
{
  "data": {
    "file": "src/Domain/OrderService.cs",
    "symbols": [
      {
        "fullName": "OrderService",
        "kind": "class",
        "accessibility": "public",
        "loc": "10-120"
      },
      {
        "fullName": "OrderService.ProcessAsync",
        "kind": "method",
        "accessibility": "public",
        "loc": "19-35"
      }
    ]
  },
  "errors": [],
  "warnings": []
}
```

`loc` is `"startLine-endLine"` or `"startLine"` for single-line symbols.

---

## symbol read

Get the complete source text of a named symbol.

**When to use:** Before editing a symbol — see its current implementation first.

### Parameters

| Name | Type | Required | Default | Description |
|------|------|----------|---------|-------------|
| `--file` | string | yes | — | Path to the `.cs` file |
| `--symbol` | string | yes | — | Symbol name (e.g. `ProcessAsync`, `Order`) |
| `--line` | int | no | null | Line number to disambiguate overloads |

### Examples

```powershell
dotscout symbol read --file src/Domain/OrderService.cs --symbol ProcessAsync
dotscout symbol read --file src/Domain/OrderService.cs --symbol Process --line 42
dotscout symbol read --file src/Domain/OrderService.cs --symbol OrderService
```

### Output

```json
{
  "data": {
    "name": "ProcessAsync",
    "kind": "method",
    "signature": "public virtual async Task ProcessAsync(Order order, CancellationToken ct = default)",
    "loc": "19-35",
    "sourceText": "public virtual async Task ProcessAsync(Order order, CancellationToken ct = default)\n{\n    ArgumentNullException.ThrowIfNull(order);\n    var total = CalculateTotal(order);\n    await _repository.SaveAsync(order, ct);\n}"
  },
  "errors": [],
  "warnings": []
}
```

---

## symbol find-usages

Find all locations in the project that reference a symbol.

**When to use:** Before renaming or deleting — see the blast radius. Also for understanding how a method is called.

### Parameters

| Name | Type | Required | Default | Description |
|------|------|----------|---------|-------------|
| `--file` | string | yes | — | File containing the symbol definition |
| `--line` | int | yes | — | Line number of the symbol |
| `--symbol` | string | yes | — | Symbol name |
| `--limit` | int | no | 50 | Max usages to return |
| `--offset` | int | no | 0 | Skip first N usages |

### Examples

```powershell
dotscout symbol find-usages --file src/Domain/OrderService.cs --line 19 --symbol ProcessAsync
dotscout symbol find-usages --file src/Domain/OrderService.cs --line 19 --symbol ProcessAsync --limit 20 --offset 20
```

### Output

```json
{
  "data": {
    "usages": [
      {
        "file": "src/Application/Commands/PlaceOrder/PlaceOrderHandler.cs",
        "line": 28,
        "context": "await _orderService.ProcessAsync(order, ct);"
      },
      {
        "file": "tests/E2E/OrderTests.cs",
        "line": 55,
        "context": "await sut.ProcessAsync(order);"
      }
    ]
  },
  "errors": [],
  "warnings": []
}
```

---

## symbol reference-count

Count how many times a symbol is referenced without loading all locations.

**When to use:** Quick check before deleting — is this used at all? Faster than `find-usages` for a simple count.

### Parameters

| Name | Type | Required | Default | Description |
|------|------|----------|---------|-------------|
| `--file` | string | yes | — | File containing the symbol |
| `--line` | int | yes | — | Line number of the symbol |
| `--symbol` | string | yes | — | Symbol name |

### Examples

```powershell
dotscout symbol reference-count --file src/Domain/OrderService.cs --line 19 --symbol ProcessAsync
```

### Output

```json
{
  "data": {
    "symbol": "ProcessAsync",
    "count": 7
  },
  "errors": [],
  "warnings": []
}
```

---

## symbol goto-definition

Find where a symbol is defined, given a usage location.

**When to use:** You see a method called on a line and want to jump to its definition.

### Parameters

| Name | Type | Required | Default | Description |
|------|------|----------|---------|-------------|
| `--file` | string | yes | — | File containing the **usage** (not the definition) |
| `--line` | int | yes | — | Line of the usage |
| `--symbol` | string | yes | — | Symbol name |

### Examples

```powershell
# Where is ProcessAsync defined? It's called at line 28 in PlaceOrderHandler
dotscout symbol goto-definition --file src/Application/Commands/PlaceOrder/PlaceOrderHandler.cs --line 28 --symbol ProcessAsync
```

### Output

```json
{
  "data": {
    "kind": "Method",
    "definedIn": {
      "file": "src/Domain/OrderService.cs",
      "line": 19,
      "context": "public virtual async Task ProcessAsync(Order order, CancellationToken ct = default)"
    }
  },
  "errors": [],
  "warnings": []
}
```

For external (NuGet) symbols: `definedIn` will be absent or contain `isExternal: true`.

---

## symbol goto-implementation

Find concrete implementations of an interface member or abstract method. Equivalent to Ctrl+F12 in Rider/VS.

**When to use:** You have an `IOrderService.ProcessAsync` call and want to know which concrete class runs it.

### Parameters

| Name | Type | Required | Default | Description |
|------|------|----------|---------|-------------|
| `--file` | string | yes | — | File where the interface member is declared |
| `--line` | int | yes | — | Line of the interface member |
| `--symbol` | string | yes | — | Member name |

### Examples

```powershell
dotscout symbol goto-implementation --file src/Domain/IOrderService.cs --line 5 --symbol ProcessAsync
```

### Output

```json
{
  "data": {
    "implementations": [
      {
        "file": "src/Domain/OrderService.cs",
        "line": 19,
        "containingType": "OrderService",
        "signature": "public virtual async Task ProcessAsync(Order order, CancellationToken ct = default)"
      },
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

## symbol resolve-type

Get the full resolved type of a variable or expression at a specific line.

**When to use:** You see `var result = GetSomething()` and need to know the actual type, including generics.

### Parameters

| Name | Type | Required | Default | Description |
|------|------|----------|---------|-------------|
| `--file` | string | yes | — | Path to the `.cs` file |
| `--line` | int | yes | — | Line where the variable is used |
| `--variable` | string | yes | — | Variable name to resolve |

### Examples

```powershell
dotscout symbol resolve-type --file src/Application/Queries/ListSymbolsHandler.cs --line 31 --variable result
```

### Output

```json
{
  "data": {
    "variable": "syntaxTree",
    "file": "src/Domain/OrderService.cs",
    "line": 31,
    "type": {
      "shortName": "SyntaxTree",
      "fullName": "Microsoft.CodeAnalysis.SyntaxTree?",
      "kind": "class",
      "isNullable": true,
      "assembly": "Microsoft.CodeAnalysis",
      "isExternal": true
    }
  },
  "errors": [],
  "warnings": []
}
```

For project-local types `isExternal` is omitted and `assembly` is absent.

---

## symbol search

Search symbols by name pattern across the entire project. Supports wildcards and regex.

**When to use:** You know the name (or part of it) but not which file it's in.

### Parameters

| Name | Type | Required | Default | Description |
|------|------|----------|---------|-------------|
| `--pattern` | string | yes | — | Name pattern. Supports `*` and `?` wildcards |
| `--kind` | string | no | all | Filter: `Class`, `Interface`, `Method`, `Property`, `Field`, `Enum`, `Type` |
| `-r`, `--regex` | bool flag | no | false | Treat `--pattern` as regex |
| `--limit` | int | no | 50 | Max results |
| `--offset` | int | no | 0 | Skip first N |
| `--include-packages` | bool flag | no | false | Also search NuGet referenced assemblies |

### Examples

```powershell
dotscout symbol search --pattern "*Order*"
dotscout symbol search --pattern "I*" --kind Interface
dotscout symbol search --pattern "*Async" --kind Method
dotscout symbol search --pattern ".*Handler$" --kind Class --regex
dotscout symbol search --pattern "ILogger" --include-packages
```

**Note:** Without `--kind`, results include `Namespace` symbols in addition to types. Use `--kind Class` (or other kind) to filter to specific symbol kinds only.


### Output

```json
{
  "data": {
    "results": [
      {
        "fullName": "OrderService",
        "kind": "class",
        "file": "src/Domain/OrderService.cs",
        "loc": "10-120"
      },
      {
        "fullName": "IOrderService",
        "kind": "interface",
        "file": "src/Domain/IOrderService.cs",
        "loc": "3-8"
      }
    ]
  },
  "errors": [],
  "warnings": []
}
```

---

## symbol hover

Get full metadata about a symbol: signature, accessibility, parameters, XML docs, return type.

**When to use:** Deep inspection — like hovering in an IDE. Returns more than `symbol read` (includes docs and parameter details).

### Parameters

| Name | Type | Required | Default | Description |
|------|------|----------|---------|-------------|
| `--file` | string | yes | — | File path |
| `--line` | int | yes | — | Line of the symbol |
| `--symbol` | string | yes | — | Symbol name |

### Examples

```powershell
dotscout symbol hover --file src/Domain/OrderService.cs --line 19 --symbol ProcessAsync
```

### Output

```json
{
  "data": {
    "fullName": "OrderService.ProcessAsync",
    "kind": "method",
    "signature": "public virtual async Task ProcessAsync(Order order, CancellationToken ct = default)",
    "accessibility": "public",
    "isAsync": true,
    "isVirtual": true,
    "returnType": "Task",
    "parameters": [
      { "name": "order", "type": "Order" },
      { "name": "ct", "type": "CancellationToken", "hasDefault": true }
    ],
    "xmlDoc": {
      "summary": "Processes the order asynchronously.",
      "params": [
        { "name": "order", "description": "The order to process." }
      ],
      "returns": "A task representing the async operation."
    },
    "file": "src/Domain/OrderService.cs",
    "line": 19
  },
  "errors": [],
  "warnings": []
}
```

Boolean fields (`isAsync`, `isVirtual`, `isExternal`, `hasDefault`) are omitted when `false`.

---

## symbol context

Get a symbol's source code plus the signatures of all types it directly references — in one call.

**When to use:** Getting full context for editing without multiple round-trips. You see the implementation AND the contracts of every type it uses.

### Parameters

| Name | Type | Required | Default | Description |
|------|------|----------|---------|-------------|
| `--file` | string | yes | — | File path |
| `--line` | int | yes | — | Line of the symbol |
| `--symbol` | string | yes | — | Symbol name |

### Examples

```powershell
dotscout symbol context --file src/Domain/OrderService.cs --line 19 --symbol ProcessAsync
```

### Output

```json
{
  "data": {
    "symbol": "ProcessAsync",
    "kind": "Method",
    "signature": "public virtual async Task ProcessAsync(Order order, CancellationToken ct = default)",
    "sourceText": "public virtual async Task ProcessAsync(Order order, CancellationToken ct = default)\n{\n    var total = CalculateTotal(order);\n    await _repository.SaveAsync(order, ct);\n}",
    "startLine": 19,
    "endLine": 35,
    "dependencies": [
      {
        "name": "Order",
        "fullName": "Domain.Order",
        "kind": "Class",
        "signature": "public sealed record Order(Guid Id, string CustomerId, decimal Total)",
        "file": "src/Domain/Order.cs",
        "line": 3,
        "isExternal": false
      },
      {
        "name": "SaveAsync",
        "fullName": "IOrderRepository.SaveAsync",
        "kind": "Method",
        "signature": "Task SaveAsync(Order order, CancellationToken ct)",
        "isExternal": false
      }
    ]
  },
  "errors": [],
  "warnings": []
}
```

---

## symbol edit

Replace the implementation of a method or property with new code. Keeps existing attributes and XML-doc by default.

**When to use:** Applying a fix to a specific method without touching the rest of the file. Roslyn parses, checks compile, then writes atomically.

### Parameters

| Name | Type | Required | Default | Description |
|------|------|----------|---------|-------------|
| `--file` | string | yes | — | Path to the `.cs` file |
| `--symbol` | string | yes | — | Name of the method or property to replace |
| `--content` | string | no | null | New implementation inline |
| `--content-file` | string | no | null | Path to file with new code; use `-` for stdin |
| `--line` | int | no | null | Line hint to pick one overload |
| `--dry-run` | bool flag | no | false | Print diff without writing to disk |
| `--no-check` | bool flag | no | false | Skip post-edit compile check |
| `--replace-trivia` | bool flag | no | false | Also replace attributes and XML-doc (default: preserve them) |

Exactly one of `--content` or `--content-file` must be provided.

### Examples

```powershell
# Replace method inline
dotscout symbol edit --file src/Domain/OrderService.cs --symbol ProcessAsync `
  --content "public virtual async Task ProcessAsync(Order order, CancellationToken ct = default)
{
    ArgumentNullException.ThrowIfNull(order);
    order.Validate();
    await _repository.SaveAsync(order, ct);
}"

# Dry run first
dotscout symbol edit --file src/Domain/OrderService.cs --symbol ProcessAsync `
  --content-file C:\tmp\new_impl.cs --dry-run

# Read from stdin
Get-Content new_impl.cs | dotscout symbol edit --file src/Domain/OrderService.cs --symbol ProcessAsync --content-file -
```

### Output (dry run)

```json
{
  "data": {
    "file": "src/Domain/OrderService.cs",
    "symbol": "ProcessAsync",
    "editApplied": false,
    "replacedFrom": 19,
    "replacedTo": 35,
    "newFrom": 19,
    "newTo": 40,
    "diff": "@@ -19,5 +19,6 @@\n {\n+    ArgumentNullException.ThrowIfNull(order);\n+    order.Validate();\n     await _repository.SaveAsync(order, ct);\n }"
  },
  "errors": [],
  "warnings": []
}
```

### Output (applied)

```json
{
  "data": {
    "file": "src/Domain/OrderService.cs",
    "symbol": "ProcessAsync",
    "editApplied": true,
    "replacedFrom": 19,
    "replacedTo": 35,
    "newFrom": 19,
    "newTo": 40,
    "diff": "...",
    "compileErrors": [],
    "compileWarnings": []
  },
  "errors": [],
  "warnings": []
}
```

If a symbol name is ambiguous (overloads), response contains `candidates` list with line ranges — use `--line` to disambiguate. If post-edit compilation fails, `editApplied` is `false` and `compileErrors` contains the diagnostics.
