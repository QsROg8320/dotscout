---
name: dotscout-check
description: >
  Reference for DotScout check compile command. Runs Roslyn semantic analysis
  on a file or the whole project and returns errors, warnings, and diagnostics.
  Covers all parameters, severity levels, error code meanings, and JSON output shape.
when_to_use: >
  Load when about to run `dotscout check compile`, after editing code to verify
  it still compiles, before committing to check for warnings, or when
  interpreting Roslyn diagnostic codes (CS*, IDE*, CA*).
allowed-tools: PowerShell
---

# DotScout — Check Commands

Assume `dotscout` alias is configured and `dotscout.json` exists pointing to a `.csproj` file.

---

## check compile

Run Roslyn's semantic analysis on a file or the whole project and return diagnostics.

**When to use:**
- After `symbol edit` or `file write` — confirm no compile errors were introduced.
- Before a PR — check for warnings project-wide.
- After refactoring — verify the project still compiles cleanly.

**Difference from `dotnet build`:** Uses an in-memory Roslyn workspace; much faster. Does not run MSBuild tasks or produce output assemblies — only reports compilation diagnostics.

### Parameters

| Name | Type | Required | Default | Description |
|------|------|----------|---------|-------------|
| `--file` | string | no | null | Check a single file only. Omit to check the whole project |
| `--severity` | enum | no | `Warning` | Minimum severity to report: `Error`, `Warning`, `Info`, `Hidden` |
| `--limit` | int | no | 50 | Max diagnostics to return |
| `--offset` | int | no | 0 | Skip first N diagnostics |

### Examples

```powershell
# Check whole project (warnings + errors)
dotscout check compile

# Only errors
dotscout check compile --severity Error

# Check a single file
dotscout check compile --file AlgoFlow.Web/Services/CodeParserService.cs

# All diagnostics including hints
dotscout check compile --severity Info

# Paginate (page 2)
dotscout check compile --severity Error --limit 20 --offset 20
```

### Output (errors found)

```json
{
  "data": {
    "diagnostics": [
      {
        "code": "CS0103",
        "message": "The name 'unknownVar' does not exist in the current context",
        "file": "AlgoFlow.Web/Services/CodeParserService.cs",
        "line": 42,
        "column": 13,
        "severity": "error"
      },
      {
        "code": "CS0168",
        "message": "The variable 'ex' is declared but never used",
        "file": "AlgoFlow.Web/Services/CodeParserService.cs",
        "line": 67,
        "column": 20,
        "severity": "warning"
      }
    ],
    "errorCount": 1,
    "warningCount": 1
  },
  "errors": [],
  "warnings": []
}
```

### Output (clean)

```json
{
  "data": {
    "diagnostics": [],
    "errorCount": 0,
    "warningCount": 0
  },
  "errors": [],
  "warnings": []
}
```

### Severity values

| `severity` | Meaning |
|------------|---------|
| `"error"` | Compile error — code will not build |
| `"warning"` | Warning — compiles but may have issues |
| `"info"` | Informational hint |
| `"hidden"` | IDE-only suggestion |

### Common Roslyn diagnostic codes

| Code | Meaning |
|------|---------|
| `CS0103` | Name does not exist in scope (undefined variable or type) |
| `CS0246` | Type or namespace not found — missing `using` or package reference |
| `CS0168` | Variable declared but never used |
| `CS0029` | Cannot implicitly convert type A to type B |
| `CS8600` | Converting null literal to non-nullable reference type |
| `CS8625` | Cannot convert null literal to non-nullable reference type |
| `CS8618` | Non-nullable field must contain a non-null value when exiting constructor |
| `IDE0059` | Unnecessary assignment of a value |
| `CA1822` | Member does not access instance data — can be static |
