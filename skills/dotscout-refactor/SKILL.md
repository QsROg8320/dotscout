---
name: dotscout-refactor
description: >
  Reference for DotScout refactor commands: rename, add-using, remove-using,
  generate, extract-method, move-to-file, convert-body, encapsulate-field.
  Covers all parameters, examples with before/after code, and JSON output shapes.
  Refactor commands use Roslyn semantics — renames propagate across all files,
  moves adjust namespaces, extractions handle variables automatically.
when_to_use: >
  Load when about to run any `dotscout refactor *` command, when renaming
  symbols across the project, generating boilerplate, extracting methods,
  moving types to their own files, or converting body styles.
allowed-tools: PowerShell
---

# DotScout — Refactor Commands

Assume `dotscout` alias is configured and `dotscout.json` exists pointing to a `.csproj` file.

Refactor commands restructure code using Roslyn's semantic understanding. Renames propagate to all references across all project files.

**All parameters use named flags** — positional arguments are not supported.

---

## refactor rename

Rename a symbol everywhere it's referenced across the project.

**When to use:** Renaming a method, class, property, field, or parameter. Safer than find-and-replace — Roslyn only touches actual references to the symbol, not unrelated text that happens to match.

### Parameters

| Name | Type | Required | Default | Description |
|------|------|----------|---------|-------------|
| `--file` | string | yes | — | File containing the symbol definition |
| `--line` | int | yes | — | Line number of the symbol |
| `--symbol` | string | yes | — | Current name |
| `--new-name` | string | yes | — | New name |

### Examples

```powershell
# Rename a method everywhere
dotscout refactor rename --file src/Domain/OrderService.cs --line 19 --symbol ProcessAsync --new-name HandleAsync

# Rename a class
dotscout refactor rename --file src/Domain/OrderService.cs --line 10 --symbol OrderService --new-name OrderProcessor
```

### Output

```json
{
  "data": {
    "symbol": "ProcessAsync",
    "newName": "HandleAsync",
    "filesChanged": 4,
    "totalReplacements": 7
  },
  "errors": [],
  "warnings": []
}
```

---

## refactor add-using

Add a `using` directive to a file if it isn't already present.

**When to use:** After adding code that references a new namespace, to fix `CS0246` (type not found) errors.

### Parameters

| Name | Type | Required | Default | Description |
|------|------|----------|---------|-------------|
| `--file` | string | yes | — | Path to the `.cs` file |
| `--ns` | string | yes | — | Namespace to add (e.g. `System.Text.Json`) |

### Examples

```powershell
dotscout refactor add-using --file src/Domain/OrderService.cs --ns System.Text.Json
dotscout refactor add-using --file src/Domain/OrderService.cs --ns Microsoft.Extensions.Logging
```

### Output

```json
{
  "data": {
    "file": "src/Domain/OrderService.cs",
    "namespace": "System.Text.Json",
    "added": true,
    "alreadyPresent": false,
    "insertedAtLine": 5
  },
  "errors": [],
  "warnings": []
}
```

`added: false, alreadyPresent: true` if the directive was already present. `insertedAtLine` is `null` when already present.

---

## refactor remove-using

Remove a `using` directive from a file.

**When to use:** Cleaning up unused imports after refactoring.

### Parameters

| Name | Type | Required | Default | Description |
|------|------|----------|---------|-------------|
| `--file` | string | yes | — | Path to the `.cs` file |
| `--ns` | string | yes | — | Namespace directive to remove |

### Examples

```powershell
dotscout refactor remove-using --file src/Domain/OrderService.cs --ns System.Linq
```

### Output

```json
{
  "data": {
    "file": "src/Domain/OrderService.cs",
    "namespace": "System.Linq",
    "removed": true,
    "alreadyPresent": false
  },
  "errors": [],
  "warnings": []
}
```

`removed: false, alreadyPresent: true` if the directive was not found in the file.

---

## refactor generate

Generate standard boilerplate code for a type.

**When to use:** Scaffolding common patterns without writing them by hand.

### Parameters

| Name | Type | Required | Default | Description |
|------|------|----------|---------|-------------|
| `--file` | string | yes | — | Path to the `.cs` file |
| `--type` | string | yes | — | Type name to generate code for |
| `--kind` | string | yes | — | What to generate: `ctor`, `tostring`, `equals`, `dispose`, `interface-stubs` |

### Kind values

| `kind` | What is generated |
|--------|------------------|
| `ctor` | Constructor with parameters for all fields/properties |
| `tostring` | `ToString()` override listing all properties |
| `equals` | `Equals()` and `GetHashCode()` using all fields |
| `dispose` | `IDisposable` pattern with `Dispose(bool disposing)` |
| `interface-stubs` | Stub implementations for all unimplemented interface members |

### Examples

```powershell
dotscout refactor generate --file src/Domain/OrderService.cs --type OrderService --kind ctor
dotscout refactor generate --file src/Infrastructure/RoslynWorkspace.cs --type RoslynWorkspace --kind dispose
dotscout refactor generate --file src/Infrastructure/OrderRepository.cs --type OrderRepository --kind interface-stubs
```

### Output

```json
{
  "data": {
    "file": "src/Domain/OrderService.cs",
    "typeName": "OrderService",
    "kind": "ctor",
    "generatedCode": "public OrderService(IOrderRepository repository, ILogger<OrderService> logger)\n{\n    _repository = repository;\n    _logger = logger;\n}",
    "insertedAtLine": 42
  },
  "errors": [],
  "warnings": []
}
```

**Note:** `generatedCode` (not `generated`). The command **immediately writes to the file** — there is no `--dry-run` flag. Preview the target method's current state with `symbol read` before running.

---

## refactor extract-method

Extract a block of code lines into a new private method, replacing the block with a call.

**When to use:** Breaking up long methods. Local variables used inside the block become parameters automatically.

### Parameters

| Name | Type | Required | Default | Description |
|------|------|----------|---------|-------------|
| `--file` | string | yes | — | Path to the `.cs` file |
| `--from` | int | yes | — | First line of the block (1-based, inclusive) |
| `--to` | int | yes | — | Last line of the block (1-based, inclusive) |
| `--name` | string | yes | — | Name for the extracted method |
| `--dry-run` | bool flag | no | false | Show diff without writing |

### Examples

```powershell
# Extract lines 25–35
dotscout refactor extract-method --file src/Domain/OrderService.cs --from 25 --to 35 --name ValidateOrderItems

# Preview first
dotscout refactor extract-method --file src/Domain/OrderService.cs --from 25 --to 35 --name ValidateOrderItems --dry-run
```

**Before (lines 25–35):**
```csharp
foreach (var item in order.Items)          // line 25
{
    if (item.Quantity <= 0)
        throw new ArgumentException("Quantity must be positive");
    if (item.Price < 0)
        throw new ArgumentException("Price cannot be negative");
}                                           // line 35
```

**After:**
```csharp
ValidateOrderItems(order);

// ...

private static void ValidateOrderItems(Order order)
{
    foreach (var item in order.Items)
    {
        if (item.Quantity <= 0)
            throw new ArgumentException("Quantity must be positive");
        if (item.Price < 0)
            throw new ArgumentException("Price cannot be negative");
    }
}
```

### Output

```json
{
  "data": {
    "file": "src/Domain/OrderService.cs",
    "extractedMethod": "ValidateOrderItems",
    "applied": true
  },
  "errors": [],
  "warnings": []
}
```

---

## refactor move-to-file

Move a type declaration to its own `.cs` file named after the type.

**When to use:** Enforcing "one type per file" convention when a file has multiple type declarations.

### Parameters

| Name | Type | Required | Default | Description |
|------|------|----------|---------|-------------|
| `--file` | string | yes | — | Source file containing the type |
| `--symbol` | string | yes | — | Type name to move |
| `--line` | int | no | null | Line hint to disambiguate if multiple types share the name |
| `--dest` | string | no | null | Destination file path; defaults to `<TypeName>.cs` in the same directory |
| `--dry-run` | bool flag | no | false | Preview without writing |

### Examples

```powershell
# Move OrderLine out of Order.cs
dotscout refactor move-to-file --file src/Domain/Order.cs --symbol OrderLine

# Move to specific path
dotscout refactor move-to-file --file src/Domain/Order.cs --symbol OrderLine --dest src/Domain/OrderLine.cs

# Preview
dotscout refactor move-to-file --file src/Domain/Order.cs --symbol OrderLine --dry-run
```

### Output

```json
{
  "data": {
    "type": "OrderLine",
    "sourceFile": "src/Domain/Order.cs",
    "destinationFile": "src/Domain/OrderLine.cs",
    "applied": true
  },
  "errors": [],
  "warnings": []
}
```

---

## refactor convert-body

Toggle a method or property between expression body (`=> expr`) and block body (`{ return expr; }`).

**When to use:** Enforcing consistent style, or expanding a one-liner into a block body before adding error handling.

### Parameters

| Name | Type | Required | Default | Description |
|------|------|----------|---------|-------------|
| `--file` | string | yes | — | Path to the `.cs` file |
| `--line` | int | yes | — | Line number of the method or property |
| `--symbol` | string | yes | — | Symbol name |

### Examples

```powershell
dotscout refactor convert-body --file src/Domain/OrderService.cs --line 58 --symbol CalculateTotal
```

**Before (expression body):**
```csharp
// line 58
private decimal CalculateTotal(Order order) =>
    order.Items.Sum(i => i.Price * i.Quantity);
```

**After (block body):**
```csharp
private decimal CalculateTotal(Order order)
{
    return order.Items.Sum(i => i.Price * i.Quantity);
}
```

### Output

```json
{
  "data": {
    "symbol": "CalculateTotal",
    "file": "src/Domain/OrderService.cs",
    "convertedTo": "blockBody",
    "applied": true
  },
  "errors": [],
  "warnings": []
}
```

`convertedTo` is `"expressionBody"` or `"blockBody"` depending on direction.

---

## refactor encapsulate-field

Replace a public field with a private backing field and a public property.

**When to use:** Enforcing encapsulation when a class exposes raw fields.

### Parameters

| Name | Type | Required | Default | Description |
|------|------|----------|---------|-------------|
| `--file` | string | yes | — | Path to the `.cs` file |
| `--line` | int | yes | — | Line number of the field |
| `--symbol` | string | yes | — | Field name |

### Examples

```powershell
dotscout refactor encapsulate-field --file src/Domain/Order.cs --line 8 --symbol Status
```

**Before:**
```csharp
public string Status;    // line 8
```

**After:**
```csharp
private string _status;
public string Status
{
    get => _status;
    set => _status = value;
}
```

### Output

```json
{
  "data": {
    "field": "Status",
    "property": "Status",
    "backingField": "_status",
    "file": "src/Domain/Order.cs",
    "applied": true
  },
  "errors": [],
  "warnings": []
}
```
