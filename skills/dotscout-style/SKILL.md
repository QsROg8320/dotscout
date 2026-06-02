---
name: dotscout-style
description: >
  Reference for DotScout style commands: style check, style fix, style show.
  Analyzes and fixes code style violations using Roslyn analyzers and
  .editorconfig rules. Covers all parameters, examples, and JSON output shapes.
when_to_use: >
  Load when about to run any `dotscout style *` command, after writing new
  code to check style compliance, when auto-fixing formatting, or when
  debugging which .editorconfig rules apply to a file.
allowed-tools: PowerShell
---

# DotScout — Style Commands

Assume `dotscout` alias is configured and `dotscout.json` exists pointing to a `.csproj` file.

Style commands are separate from `check compile` — style violations compile fine but violate team conventions defined in `.editorconfig` and Roslyn analyzers.

**All parameters use named flags** — positional arguments are not supported.

---

## style check

Check a file or the whole project for style violations.

**When to use:** After writing new code, before committing — verify no style violations exist.

### Parameters

| Name | Type | Required | Default | Description |
|------|------|----------|---------|-------------|
| `--file` | string | no | null | Check a single file; omit to check the whole project |
| `--severity` | enum | no | `Warning` | Minimum severity: `Error`, `Warning`, `Info`, `Hidden` |
| `--limit` | int | no | 50 | Max violations to return |
| `--offset` | int | no | 0 | Skip first N violations |

### Examples

```powershell
# Check whole project
dotscout style check

# Check a single file
dotscout style check --file src/Domain/OrderService.cs

# Only error-level violations
dotscout style check --severity Error

# All including hints
dotscout style check --severity Info
```

### Output

```json
{
  "data": {
    "violations": [
      {
        "code": "IDE0059",
        "message": "Unnecessary assignment of a value to 'result'",
        "file": "src/Domain/OrderService.cs",
        "line": 31,
        "column": 13,
        "severity": "warning"
      },
      {
        "code": "CA1822",
        "message": "Member 'CalculateTotal' does not access instance data and can be marked as static",
        "file": "src/Domain/OrderService.cs",
        "line": 58,
        "column": 5,
        "severity": "info"
      }
    ],
    "errorCount": 0,
    "warningCount": 1
  },
  "errors": [],
  "warnings": []
}
```

---

## style fix

Apply automatic style fixes to a file (Roslyn formatting + fixable analyzer suggestions).

**When to use:** After writing or editing a file — auto-fix whitespace, brace style, unused variables, and other mechanically fixable violations. Use `--dry-run` first to preview.

### Parameters

| Name | Type | Required | Default | Description |
|------|------|----------|---------|-------------|
| `--file` | string | yes | — | Path to the `.cs` file to fix |
| `--dry-run` | bool flag | no | false | Show diff without writing changes |

### Examples

```powershell
# Fix a file
dotscout style fix --file src/Domain/OrderService.cs

# Preview what would change
dotscout style fix --file src/Domain/OrderService.cs --dry-run
```

### Output (dry run)

```json
{
  "data": {
    "file": "src/Domain/OrderService.cs",
    "dryRun": true,
    "diff": "@@ -30,7 +30,6 @@\n     var result = GetResult();\n-    var unused = 42;\n     return result;\n"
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
    "changed": true,
    "fixesApplied": 2
  },
  "errors": [],
  "warnings": []
}
```

---

## style show

Show which `.editorconfig` style rules are active for a file.

**When to use:** Debugging why a specific style rule is or isn't being enforced. Understanding effective EditorConfig settings for a path.

### Parameters

| Name | Type | Required | Default | Description |
|------|------|----------|---------|-------------|
| `--file` | string | yes | — | File path to resolve EditorConfig rules for |

### Examples

```powershell
dotscout style show --file src/Domain/OrderService.cs
```

### Output

```json
{
  "data": {
    "file": "src/Domain/OrderService.cs",
    "editorConfigFile": ".editorconfig",
    "rules": [
      { "key": "indent_style", "value": "space" },
      { "key": "indent_size", "value": "4" },
      { "key": "end_of_line", "value": "crlf" },
      { "key": "dotnet_style_qualification_for_field", "value": "false:warning" },
      { "key": "csharp_new_line_before_open_brace", "value": "all" }
    ]
  },
  "errors": [],
  "warnings": []
}
```
