using DotScout.Application.Common;
using FluentResults;
using FluentValidation;
using LiteBus.Commands.Abstractions;

namespace DotScout.Application.Commands.Refactor;

public sealed record GenerateCodeCommand(
    string File,
    string Type,
    string Kind)   // ctor | tostring | equals | dispose | interface-stubs
    : ICommand<Result<GenerateCodeResult>>;

public sealed record GenerateCodeResult(string File, string TypeName, string Kind, string GeneratedCode, int InsertedAtLine);

public sealed class GenerateCodeCommandValidator : AbstractValidator<GenerateCodeCommand>
{
    private static readonly string[] ValidKinds = ["ctor", "tostring", "equals", "dispose", "interface-stubs"];
    public GenerateCodeCommandValidator()
    {
        RuleFor(x => x.File).NotEmpty();
        RuleFor(x => x.Type).NotEmpty();
        RuleFor(x => x.Kind).Must(k => ValidKinds.Contains(k.ToLower()))
            .WithMessage($"Kind must be one of: {string.Join(", ", ValidKinds)}");
    }
}

public sealed class GenerateCodeCommandHandler : ICommandHandler<GenerateCodeCommand, Result<GenerateCodeResult>>
{
    public async Task<Result<GenerateCodeResult>> HandleAsync(GenerateCodeCommand command, CancellationToken ct)
    {
        var filePath = PathHelper.Resolve(command.File);

        if (!System.IO.File.Exists(filePath))
            return Result.Fail(new AppError("FILE_NOT_FOUND", $"File not found: {filePath}"));

        var lines = (await System.IO.File.ReadAllLinesAsync(filePath, ct)).ToList();

        int insertAt = FindInsertionPoint(lines, command.Type);
        if (insertAt < 0)
            return Result.Fail(new AppError("TYPE_NOT_FOUND",
                $"Type '{command.Type}' not found in {filePath}"));

        string generated = GenerateSnippet(command.Kind, command.Type, lines);
        if (string.IsNullOrEmpty(generated))
            return Result.Fail(new AppError("INVALID_KIND",
                $"Unknown kind '{command.Kind}'. Must be one of: ctor, tostring, equals, dispose, interface-stubs"));

        var generatedLines = generated.Split('\n').Select(l => "    " + l).ToList();

        lines.InsertRange(insertAt, generatedLines);
        await System.IO.File.WriteAllLinesAsync(filePath, lines, ct);

        return Result.Ok(new GenerateCodeResult(filePath, command.Type, command.Kind, generated, insertAt + 1));
    }

    private static int FindInsertionPoint(List<string> lines, string typeName)
    {
        int classLine = -1;
        for (int i = 0; i < lines.Count; i++)
        {
            if (lines[i].Contains($"class {typeName}") ||
                lines[i].Contains($"struct {typeName}") ||
                lines[i].Contains($"record {typeName}"))
            {
                classLine = i;
                break;
            }
        }
        if (classLine < 0) return -1;

        int depth = 0;
        for (int i = classLine; i < lines.Count; i++)
        {
            depth += lines[i].Count(c => c == '{') - lines[i].Count(c => c == '}');
            if (depth == 0 && i > classLine) return i; // insert before closing brace
        }
        return lines.Count - 1;
    }

    private static string GenerateSnippet(string kind, string typeName, List<string> lines) => kind.ToLower() switch
    {
        "ctor" => GenerateCtor(typeName, lines),
        "tostring" => GenerateToString(typeName, lines),
        "equals" => $"public override bool Equals(object? obj) => obj is {typeName} other && Equals(other);\npublic bool Equals({typeName} other) => true; // TODO: implement\npublic override int GetHashCode() => HashCode.Combine(); // TODO: implement\n",
        "dispose" => $"private bool _disposed;\npublic void Dispose()\n{{\n    if (_disposed) return;\n    _disposed = true;\n    // TODO: dispose resources\n}}\n",
        "interface-stubs" => "// TODO: implement interface members\n",
        _ => ""
    };

    private static string GenerateToString(string typeName, List<string> lines)
    {
        var members = ExtractPublicMembers(typeName, lines);
        if (members.Count == 0)
            return $"public override string ToString() => $\"{typeName}()\";\n";
        var parts = string.Join(", ", members.Select(m => $"{m}={{{m}}}"));
        return $"public override string ToString() => $\"{typeName}({parts})\";\n";
    }

    private static List<string> ExtractPublicMembers(string typeName, List<string> lines)
    {
        // Find the type declaration line
        int typeStart = -1;
        bool isRecord = false;
        for (int i = 0; i < lines.Count; i++)
        {
            var trimmed = lines[i].Trim();
            if ((trimmed.Contains($"class {typeName}") ||
                 trimmed.Contains($"struct {typeName}") ||
                 trimmed.Contains($"record {typeName}")))
            {
                typeStart = i;
                isRecord = trimmed.Contains("record ");
                break;
            }
        }
        if (typeStart < 0) return [];

        // For records with primary constructor parameters, extract them
        if (isRecord)
        {
            var recordLine = lines[typeStart];
            var parenOpen = recordLine.IndexOf('(');
            var parenClose = recordLine.LastIndexOf(')');
            if (parenOpen >= 0 && parenClose > parenOpen)
            {
                var paramStr = recordLine[(parenOpen + 1)..parenClose];
                var names = paramStr.Split(',')
                    .Select(p => p.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries).LastOrDefault()?.TrimStart('_') ?? "")
                    .Where(n => !string.IsNullOrEmpty(n))
                    .ToList();
                if (names.Count > 0) return names;
            }
        }

        // Find public properties inside the type body
        int depth = 0;
        bool inBody = false;
        var props = new List<string>();
        for (int i = typeStart; i < lines.Count; i++)
        {
            var line = lines[i];
            depth += line.Count(c => c == '{') - line.Count(c => c == '}');
            if (!inBody && depth > 0) { inBody = true; continue; }
            if (!inBody) continue;
            if (depth <= 0) break;
            if (depth == 1)
            {
                var trimmed = line.Trim();
                // Match: public Type Name { get; ... }  or  public Type Name { get; set; }
                if (trimmed.StartsWith("public ") && !trimmed.StartsWith("public static") &&
                    !trimmed.StartsWith("public override") && trimmed.Contains("{ get"))
                {
                    var parts = trimmed.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                    // parts: public, <type>, <name>, {, get;, ...
                    if (parts.Length >= 3)
                        props.Add(parts[2].TrimEnd(';'));
                }
            }
        }
        return props;
    }

    private static string GenerateCtor(string typeName, List<string> lines)
    {
        var fields = lines
            .Where(l => l.Trim().StartsWith("private ") && !l.Contains("static") && !l.Contains("readonly"))
            .Select(l =>
            {
                var parts = l.Trim().TrimEnd(';').Split(' ', StringSplitOptions.RemoveEmptyEntries);
                return parts.Length >= 3 ? (Type: parts[1], Name: parts[2].TrimStart('_')) : (Type: "", Name: "");
            })
            .Where(f => !string.IsNullOrEmpty(f.Type))
            .ToList();

        if (!fields.Any())
            return $"public {typeName}() {{ }}\n";

        var parms = string.Join(", ", fields.Select(f => $"{f.Type} {f.Name}"));
        var assigns = string.Join("\n    ", fields.Select(f => $"_{f.Name} = {f.Name};"));
        return $"public {typeName}({parms})\n{{\n    {assigns}\n}}\n";
    }
}
