using DotScout.Application.Common;
using DotScout.Domain.Entities;
using DotScout.Domain.Ports;
using DotScout.Domain.ValueObjects;
using FluentResults;
using FluentValidation;
using LiteBus.Commands.Abstractions;

namespace DotScout.Application.Commands.Refactor;

public sealed record RenameSymbolCommand(
    string File,
    int Line,
    string Symbol,
    string NewName) : ICommand<Result<RenameResult>>;

public sealed record RenameResult(
    string OldName,
    string NewName,
    IReadOnlyList<RenameOccurrence> AffectedFiles,
    int TotalReplacements);

public sealed record RenameOccurrence(string File, IReadOnlyList<RenameReplacement> Replacements);
public sealed record RenameReplacement(int Line, string Context);

public sealed class RenameSymbolCommandValidator : AbstractValidator<RenameSymbolCommand>
{
    public RenameSymbolCommandValidator()
    {
        RuleFor(x => x.File).NotEmpty();
        RuleFor(x => x.Symbol).NotEmpty();
        RuleFor(x => x.NewName).NotEmpty()
            .Matches(@"^[a-zA-Z_][a-zA-Z0-9_]*$")
            .WithMessage("NewName must be a valid C# identifier");
        RuleFor(x => x.Line).GreaterThan(0);
    }
}

public sealed class RenameSymbolCommandHandler
    : ICommandHandler<RenameSymbolCommand, Result<RenameResult>>
{
    private readonly ISymbolRepository _symbols;
    private readonly IWorkspaceProvider _workspace;

    public RenameSymbolCommandHandler(ISymbolRepository symbols, IWorkspaceProvider workspace)
    {
        _symbols = symbols;
        _workspace = workspace;
    }

    public async Task<Result<RenameResult>> HandleAsync(RenameSymbolCommand command, CancellationToken ct)
    {
        await _workspace.EnsureLoadedAsync(ct);

        // Find all usages first
        var usages = await _symbols.FindUsagesAsync(
            new FilePath(command.File), command.Line,
            new SymbolName(command.Symbol),
            new Pagination(0, 500), ct);

        if (!usages.Any())
            return Result.Fail(new AppError("SYMBOL_NOT_FOUND",
                $"Symbol '{command.Symbol}' not found at line {command.Line}"));

        // FindUsagesAsync returns call-sites (references), not the declaration itself.
        // Add the declaration location so the symbol definition is also renamed.
        var declarationUsage = new DotScout.Domain.Entities.SymbolUsage(
            Symbol: new SymbolName(command.Symbol),
            File: new FilePath(command.File),
            Line: new LineNumber(command.Line),
            Context: string.Empty);
        var allTargets = usages.Append(declarationUsage).ToList();

        // Group by file and apply renames
        var byFile = allTargets.GroupBy(u => u.File.Value).ToList();
        var affected = new List<RenameOccurrence>();
        int total = 0;

        foreach (var group in byFile)
        {
            if (!System.IO.File.Exists(group.Key)) continue;

            var lines = (await System.IO.File.ReadAllLinesAsync(group.Key, ct)).ToList();
            var replacements = new List<RenameReplacement>();

            // Sort by line descending so replacements don't shift positions
            foreach (var usage in group.OrderByDescending(u => u.Line.Value))
            {
                int idx = usage.Line.Value - 1;
                if (idx < 0 || idx >= lines.Count) continue;
                var original = lines[idx];
                lines[idx] = ReplaceWholeWord(original, command.Symbol, command.NewName);
                replacements.Add(new RenameReplacement(usage.Line.Value, lines[idx].Trim()));
                total++;
            }

            await System.IO.File.WriteAllLinesAsync(group.Key, lines, ct);
            affected.Add(new RenameOccurrence(group.Key, replacements));
        }

        await _workspace.InvalidateAsync(ct);
        return Result.Ok(new RenameResult(command.Symbol, command.NewName, affected, total));
    }

    private static string ReplaceWholeWord(string line, string oldName, string newName)
    {
        var regex = new System.Text.RegularExpressions.Regex(
            $@"\b{System.Text.RegularExpressions.Regex.Escape(oldName)}\b");
        return regex.Replace(line, newName);
    }
}
