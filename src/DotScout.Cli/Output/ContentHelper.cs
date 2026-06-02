namespace DotScout.Cli.Output;

/// <summary>
/// Processes escape sequences in --content / --content-file arguments so that
/// users can pass literal \n, \t, \r, \\ on the command line and get real characters.
/// This mirrors what JSON or MCP protocols do automatically.
/// </summary>
public static class ContentHelper
{
    public static string UnescapeContent(string content) =>
        content
            .Replace("\\n", "\n")
            .Replace("\\r", "\r")
            .Replace("\\t", "\t")
            .Replace("\\\\", "\\");
}
