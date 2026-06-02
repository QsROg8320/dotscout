---
name: dotscout-decompile
description: >
  Reference for DotScout decompile commands: decompile type, decompile members.
  Uses ILSpy to recover C# source from compiled .NET assemblies (NuGet packages,
  BCL). Covers all parameters, examples, and JSON output shapes.
when_to_use: >
  Load when about to run `dotscout decompile type` or `dotscout decompile members`,
  when you need to understand the internal implementation of a framework or
  NuGet method, or when inspecting an external type that has no source in the project.
allowed-tools: PowerShell
---

# DotScout — Decompile Commands

Assume `dotscout` alias is configured and `dotscout.json` exists pointing to a `.csproj` file.

Decompile commands use ILSpy to recover C# source from compiled assemblies. Works on NuGet packages and BCL types — types that have no `.cs` source in the project.

**All parameters use named flags** — positional arguments are not supported.

---

## decompile type

Decompile a complete external type (class, struct, interface, enum) to readable C#.

**When to use:** Understanding the internal implementation of a framework method, inspecting how a NuGet package works, or reading generated IL when source is unavailable.

### Parameters

| Name | Type | Required | Default | Description |
|------|------|----------|---------|-------------|
| `--type` | string | yes | — | Fully qualified type name. For generic types use backtick notation: `` List`1 `` |
| `--assembly` | string | no | null | Path to a specific `.dll`. If omitted, searches all project references |

### Examples

```powershell
# Decompile List<T> from BCL (backtick notation for generic arity)
dotscout decompile type --type 'System.Collections.Generic.List`1'

# Decompile from a NuGet package
dotscout decompile type --type FluentResults.Result

# Decompile from a specific assembly path
dotscout decompile type --type Newtonsoft.Json.JsonConvert `
  --assembly "$env:USERPROFILE\.nuget\packages\newtonsoft.json\13.0.1\lib\net6.0\Newtonsoft.Json.dll"
```

### Output

```json
{
  "data": {
    "fullName": "System.Text.Json.JsonSerializer",
    "kind": "class",
    "context": "JsonSerializer",
    "isExternal": true,
    "assembly": "System.Text.Json",
    "decompiledSignature": "public static class JsonSerializer\n{\n    public static string Serialize<TValue>(TValue value, JsonSerializerOptions? options = null);\n    // ...\n}"
  },
  "errors": [],
  "warnings": []
}
```

**Note:** The type must be reachable from the project's references. If the type is in a NuGet package not directly referenced by the active project, use `--assembly` with the full path to the `.dll`. Use `inspect project-info` to find referenced package paths.

---

## decompile members

List the public members of an external type (method signatures, properties, fields).

**When to use:** Exploring an unfamiliar API — see what a type exposes without decompiling its full source.

### Parameters

| Name | Type | Required | Default | Description |
|------|------|----------|---------|-------------|
| `--type` | string | yes | — | Fully qualified type name |
| `--filter` | string | no | null | Regex to filter member names (e.g. `^Get`, `Async$`) |
| `--assembly` | string | no | null | Path to specific `.dll` |
| `--limit` | int | no | 100 | Max members to return |
| `--offset` | int | no | 0 | Skip first N members |

### Examples

```powershell
# All public members of ILogger
dotscout decompile members --type Microsoft.Extensions.Logging.ILogger

# Members whose name starts with "Log"
dotscout decompile members --type Microsoft.Extensions.Logging.ILogger --filter "^Log"

# All async methods on HttpClient
dotscout decompile members --type System.Net.Http.HttpClient --filter "Async$"
```

### Output

```json
{
  "data": {
    "typeName": "System.Net.Http.HttpClient",
    "members": [
      {
        "fullName": "System.Net.Http.HttpClient.GetStringAsync",
        "kind": "method",
        "signature": "public Task GetStringAsync(String requestUri)",
        "accessibility": "Public",
        "returnType": "Task",
        "parameters": [
          { "name": "requestUri", "type": "String", "hasDefault": false }
        ],
        "isExternal": true,
        "assembly": "System.Net.Http"
      }
    ],
    "hasMore": true
  },
  "errors": [],
  "warnings": []
}
```

**Note:** Top-level field is `typeName` (not `type`). Each member includes `fullName`, `accessibility`, `returnType`, `parameters`, `isExternal`, and `assembly`. Use `--limit`/`--offset` for pagination; check `hasMore` to detect more results.
