using Cephalon.Extensions.Utilities;

namespace Cephalon.Extensions;

/// <summary>
/// Provides extension methods for working with file paths or endpoints.
/// </summary>
public static class PathExtensions
{
    /// <summary>
    /// Checks if the given path is included in the provided list of paths.
    /// </summary>
    /// <param name="path">The path to check.</param>
    /// <param name="includePaths">The list of paths to check against.</param>
    /// <returns>
    /// True if the path is included in the list of paths; otherwise, false.
    /// </returns>
    /// <remarks>
    /// This method supports wildcard patterns:
    /// - "/*." for file extensions (e.g., "/*.png")
    /// - "*keyword*" for contains (e.g., "*abc*def*")
    /// - "*keyword" for ends with (e.g., "*abc")
    /// - "keyword*" for starts with (e.g., "abc*")
    /// - "keyword" for exact match (e.g., "abc")
    /// - "keyword/" for starts with (e.g., "abc/")
    /// - "keyword\" for starts with (e.g., "abc\")
    /// </remarks>
    public static bool IsIncludedPaths(this string path, IEnumerable<string> includePaths)
    {
        if (string.IsNullOrWhiteSpace(path))
            return false;

        return WildcardPatternMatcher.IsAnyMatch(path, includePaths);
    }
}
