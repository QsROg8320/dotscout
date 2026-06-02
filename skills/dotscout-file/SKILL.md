---
name: dotscout-file
description: >
  Reference for DotScout file commands: file read, file list, file search,
  file format, file create, file write. Covers all parameters, examples, and
  JSON output shapes. Use when navigating, reading, or writing C# files via
  the dotscout CLI.
when_to_use: >
  Load when about to run any `dotscout file *` command or when you need to
  know which file command to use (read vs search vs list), what parameters
  it accepts, or what the output looks like.
allowed-tools: PowerShell
---

# DotScout — File Commands

Assume `dotscout` alias is configured and `dotscout.json` exists in the project root.

**All parameters use named flags** — positional arguments are not supported.

---

## file read

Read a C# file with line numbers. Supports windowed reading by range or page.

**When to use:** Before editing a file, reading a specific method's body, or showing a section to another tool.

### Parameters

| Name | Type | Required | Default | Description |
|------|------|----------|---------|-------------|
| `--file` | string | yes | — | Path to the `.cs` file, relative to project root |
| `--from` | int | no | null | First line to return (1-based, inclusive) |
| `--to` | int | no | null | Last line to return (1-based, inclusive) |
| `--page` | int | no | null | Page number (1-based). Alternative to `--from`/`--to` |
| `--page-size` | int | no | 50 | Lines per page when using `--page` |

### Examples

```powershell
# Read whole file
dotscout file read --file src/Domain/Order.cs

# Read lines 10–30 only
dotscout file read --file src/Domain/Order.cs --from 10 --to 30

# Read second page (lines 51–100)
dotscout file read --file src/Domain/Order.cs --page 2

# Read page 3 with 20 lines per page (lines 41–60)
dotscout file read --file src/Domain/Order.cs --page 3 --page-size 20
```

### Output

```json
{
  "data": {
    "file": "C:\\repo\\src\\Domain\\Order.cs",
    "totalLines": 45,
    "fromLine": 10,
    "toLine": 30,
    "lines": [
      "10: using System;",
      "11: ",
      "12: namespace Domain;",
      "13: ",
      "14: public sealed record Order(Guid Id, string CustomerId, decimal Total);"
    ]
  }
}
```

Note: response uses `fromLine`/`toLine` (not `from`/`to`), and `file` is the absolute path.

---

## file list

List C# source files under a directory, filtered by glob pattern.

**When to use:** Discovering what files exist before reading or editing, building a file inventory.

### Parameters

| Name | Type | Required | Default | Description |
|------|------|----------|---------|-------------|
| `--dir` | string | no | current dir | Root directory to list |
| `--pattern` | string | no | `**/*.cs` | Glob filter (e.g. `**/*Service*.cs`) |
| `--limit` | int | no | 100 | Max files to return |
| `--offset` | int | no | 0 | Skip first N files (pagination) |

### Examples

```powershell
# List all C# files
dotscout file list

# List only files in the Domain layer
dotscout file list --dir src/Domain

# Find all files containing "Service" in name
dotscout file list --pattern "**/*Service*.cs"

# Page 2 of results
dotscout file list --limit 50 --offset 50
```

### Output

```json
{
  "data": {
    "rootDir": "src/Domain",
    "files": [
      {
        "path": "src/Domain/Order.cs",
        "lastModified": "2026-02-24T13:56:18.975+00:00"
      },
      {
        "path": "src/Domain/OrderLine.cs",
        "lastModified": "2026-02-23T06:58:36.046+00:00"
      }
    ],
    "hasMore": false
  }
}
```

Note: `files` is an array of objects with `path` + `lastModified`, not plain strings. `hasMore: true` means there are more results — use `--offset` to paginate.

---

## file search

Search for a text pattern or regex across C# files.

**When to use:** Finding all files that reference a string literal, configuration key, or code pattern. Faster than `symbol find-usages` for plain text.

### Parameters

| Name | Type | Required | Default | Description |
|------|------|----------|---------|-------------|
| `--pattern` | string | yes | — | Text or regex pattern to match |
| `--dir` | string | no | current dir | Root directory to search |
| `-r`, `--regex` | bool flag | no | false | Treat `--pattern` as a regular expression |
| `--file-glob` | string | no | `**/*.cs` | Restrict to matching file paths |
| `--limit` | int | no | 50 | Max matches to return |
| `--offset` | int | no | 0 | Skip first N matches |

### Examples

```powershell
# Find all occurrences of "OrderService"
dotscout file search --pattern "OrderService"

# Regex: find all throw statements
dotscout file search --pattern "throw new \w+Exception" --regex

# Search only in test files
dotscout file search --pattern "Assert.Equal" --file-glob "tests/**/*.cs"
```

### Output

```json
{
  "data": {
    "matches": [
      {
        "file": "src/Application/Errors/AppError.cs",
        "line": 12,
        "column": 19,
        "context": "    public const string SymbolNotFound = \"SYMBOL_NOT_FOUND\";"
      },
      {
        "file": "src/Application/Queries/ReadSymbolHandler.cs",
        "line": 34,
        "column": 8,
        "context": "        return Result.Fail(AppError.SymbolNotFound);"
      }
    ]
  }
}
```

Note: each match has `file`, `line`, `column`, and `context` (the matching line text).

---

## file format

Apply Roslyn code formatting to a C# file in-place (respects `.editorconfig`).

**When to use:** After writing or editing a file to ensure consistent whitespace, brace placement, and indentation.

### Parameters

| Name | Type | Required | Default | Description |
|------|------|----------|---------|-------------|
| `--file` | string | yes | — | Path to the `.cs` file to format |

### Examples

```powershell
dotscout file format --file src/Domain/OrderService.cs
```

### Output

```json
{
  "data": {
    "file": "src/Domain/OrderService.cs",
    "changed": true
  },
  "errors": [],
  "warnings": []
}
```

---

## file create

Create a new `.cs` file from a typed template (class, interface, enum, record, struct).

**When to use:** Scaffolding a new type with correct namespace and boilerplate before filling in logic.

### Parameters

| Name | Type | Required | Default | Description |
|------|------|----------|---------|-------------|
| `--file` | string | yes | — | Path for the new file |
| `--kind` | string | yes | — | Type kind: `class`, `interface`, `enum`, `record`, `struct` |
| `--name` | string | yes | — | Name of the type |
| `--namespace` | string | no | `MyApp` | Namespace to use |

### Examples

```powershell
dotscout file create --file src/Domain/Customer.cs --kind class --name Customer --namespace Domain
dotscout file create --file src/Domain/ICustomerRepository.cs --kind interface --name ICustomerRepository --namespace Domain
dotscout file create --file src/Domain/Money.cs --kind record --name Money --namespace Domain
```

### Output

```json
{
  "data": {
    "file": "src/Domain/Customer.cs",
    "generatedContent": "namespace Domain;\n\npublic sealed class Customer\n{\n}\n"
  }
}
```

Note: the response key is `generatedContent` (not `content`). The file is written to disk.

---

## file write

Overwrite a file's entire content. Use with care — no diff preview.

**When to use:** Writing a completely new implementation. For surgical edits, prefer `symbol edit` instead.

### Parameters

| Name | Type | Required | Default | Description |
|------|------|----------|---------|-------------|
| `--file` | string | yes | — | Path to the file |
| `--content` | string | yes | — | Full new content of the file |

### Examples

```powershell
dotscout file write --file src/Domain/Constants.cs --content "namespace Domain;`n`npublic static class Constants`n{`n    public const int MaxRetries = 3;`n}`n"
```

### Output

```json
{
  "data": {
    "file": "src/Domain/Constants.cs",
    "bytesWritten": 94
  },
  "errors": [],
  "warnings": []
}
```
