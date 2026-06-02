---
name: dotscout-config
description: >
  Reference for DotScout config commands: config init, config show.
  Manages the dotscout.json file that tells DotScout which project to analyze.
  Covers parameters, examples, and JSON output shapes.
when_to_use: >
  Load when setting up DotScout for the first time in a repository,
  running `dotscout config init` or `dotscout config show`, or when
  DotScout can't find the project (config not found errors).
allowed-tools: PowerShell
---

# DotScout — Config Commands

Assume `dotscout` alias is configured.

**How DotScout finds its config:** Walks up the directory tree from the current working directory looking for `dotscout.json`. Falls back to auto-detecting `.csproj` in the current directory if no config file is found.

**Workspace target:** DotScout supports both `.csproj` and `.sln` files. If a `.sln` is auto-detected or configured, `config show` will have a `solutionFile` field instead of `projectFile`.

---

## config init

Create a `dotscout.json` in the current directory.

**When to use:** First-time setup in a repository. Run once per project root. After this, all `dotscout` commands find the project automatically without extra flags.

If `dotscout.json` already exists the command errors — delete it first.

### Parameters

| Name | Type | Required | Default | Description |
|------|------|----------|---------|-------------|
| `--project` | string | no | null | Path to a `.csproj` file |

### Examples

```powershell
# Point at a specific project
dotscout config init --project AlgoFlow.Web/AlgoFlow.Web.csproj
```

### Output

```json
{
  "data": {
    "configPath": "dotscout.json",
    "projectFile": "AlgoFlow.Web/AlgoFlow.Web.csproj"
  },
  "errors": [],
  "warnings": []
}
```

---

## config show

Show the currently active DotScout configuration.

**When to use:** Debugging — verifying that DotScout is pointing at the right project before running analysis commands.

### Parameters

None.

### Examples

```powershell
dotscout config show
```

### Output

When pointing at a `.csproj`:
```json
{
  "data": {
    "projectRoot": "C:\\repo",
    "resolvedTarget": "C:\\repo\\AlgoFlow.Web\\AlgoFlow.Web.csproj",
    "projectFile": "AlgoFlow.Web/AlgoFlow.Web.csproj",
    "cacheDir": ".dotscout/cache",
    "autoCheckAfterEdit": true,
    "severityThreshold": "Warning"
  }
}
```

When auto-detecting a `.sln` (no `dotscout.json`), `solutionFile` appears instead of `projectFile`:
```json
{
  "data": {
    "projectRoot": "C:\\repo",
    "resolvedTarget": "C:\\repo\\MyApp.sln",
    "solutionFile": "C:\\repo\\MyApp.sln",
    "cacheDir": ".dotscout/cache",
    "autoCheckAfterEdit": true,
    "severityThreshold": "Warning"
  }
}
```
