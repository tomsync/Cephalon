using System;
using System.Collections.Generic;
using System.Text;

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
    ///
    /// </remarks>
    public static bool IsIncludedPaths(this string path, IEnumerable<string> includePaths)
    {
        if (string.IsNullOrEmpty(path) || includePaths == null || !includePaths.Any())
            return false;

        foreach (var pattern in includePaths)
        {
            if (string.IsNullOrEmpty(pattern))
                continue;

            // Extension เช่น "/*.png"
            if (pattern.StartsWith("/*."))
            {
                var ext = pattern.Substring(1); // ".png"
                if (path.EndsWith(ext, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            // Wildcard หลายตำแหน่ง เช่น "*abc*def*"
            else if (pattern.Count(c => c == '*') > 1)
            {
                var parts = pattern.Split('*', StringSplitOptions.RemoveEmptyEntries);
                int lastIndex = 0;
                bool matched = true;
                foreach (var part in parts)
                {
                    int idx = path.IndexOf(part, lastIndex, StringComparison.OrdinalIgnoreCase);
                    if (idx == -1)
                    {
                        matched = false;
                        break;
                    }
                    lastIndex = idx + part.Length;
                }
                if (matched)
                    return true;
            }
            // *keyword* (contains)
            else if (pattern.StartsWith("*") && pattern.EndsWith("*") && pattern.Length > 2)
            {
                var keyword = pattern.Trim('*');
                if (path.Contains(keyword, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            // *keyword (ends with)
            else if (pattern.StartsWith("*"))
            {
                var keyword = pattern.TrimStart('*');
                if (path.EndsWith(keyword, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            // keyword* (starts with)
            else if (pattern.EndsWith("*"))
            {
                var keyword = pattern.TrimEnd('*');
                if (path.StartsWith(keyword, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            // ตรงเป๊ะ
            else if (string.Equals(path, pattern, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
            // startswith (กรณี pattern ลงท้ายด้วย /)
            else if (pattern.EndsWith("/") || pattern.EndsWith("\\"))
            {
                if (path.StartsWith(pattern, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
        }
        return false;
    }
}