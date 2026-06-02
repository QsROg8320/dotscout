namespace DotScout.Application.Common;

/// <summary>
/// Resolves file paths relative to the process working directory.
/// Centralises the single call to Path.GetFullPath so all handlers
/// normalise paths the same way.
/// </summary>
public static class PathHelper
{
    /// <summary>
    /// Returns the absolute path for <paramref name="path"/>.
    /// Relative paths are resolved against Directory.GetCurrentDirectory().
    /// Absolute paths are returned unchanged (after normalisation of separators).
    /// </summary>
    public static string Resolve(string path) => Path.GetFullPath(path);
}
