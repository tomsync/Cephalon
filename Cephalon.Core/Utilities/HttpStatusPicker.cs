using System;
using System.Linq;

namespace Cephalon.Core.Utilities;

/// <summary>
/// Utility helpers to pick/parse HTTP status codes from arbitrary raw values.
/// Reusable across the project for extracting status codes from objects/dictionaries/strings/etc.
/// </summary>
internal static class HttpStatusPicker
{
    /// <summary>
    /// Try to convert a raw value (int/long/string/etc.) to a valid HTTP status code (100-599).
    /// If the raw integer is longer than 3 digits, prefer the whole value if valid;
    /// otherwise extract the first 3 digits, then fall back to the last 3 digits.
    /// </summary>
    public static bool TryPickHttpStatusFromRaw(object? raw, out int result)
    {
        result = 0;
        if (raw == null) return false;

        if (TryConvertToInt(raw, out var numeric))
        {
            // If already valid HTTP status, use it
            if (numeric >= 100 && numeric <= 599)
            {
                result = numeric;
                return true;
            }

            var s = Math.Abs(numeric).ToString();

            if (s.Length >= 3)
            {
                // Try first 3 digits
                if (int.TryParse(s.Substring(0, 3), out var first3) && first3 >= 100 && first3 <= 599)
                {
                    result = first3;
                    return true;
                }

                // Try last 3 digits (useful if code is suffix)
                if (int.TryParse(s.Substring(s.Length - 3, 3), out var last3) && last3 >= 100 && last3 <= 599)
                {
                    result = last3;
                    return true;
                }
            }
        }
        else if (raw is string rs)
        {
            var trimmed = rs.Trim();
            var digits = new string(trimmed.TakeWhile(char.IsDigit).ToArray());
            if (digits.Length >= 3 && int.TryParse(digits.Substring(0, 3), out var parsed) && parsed >= 100 && parsed <= 599)
            {
                result = parsed;
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Try to convert common numeric-like raw values to int.
    /// </summary>
    public static bool TryConvertToInt(object? raw, out int result)
    {
        result = 0;
        if (raw == null) return false;

        if (raw is int i)
        {
            result = i;
            return true;
        }

        if (raw is long l && l >= int.MinValue && l <= int.MaxValue)
        {
            result = (int)l;
            return true;
        }

        if (raw is short s)
        {
            result = s;
            return true;
        }

        if (raw is string str && int.TryParse(str, out var parsed))
        {
            result = parsed;
            return true;
        }

        try
        {
            if (raw is IConvertible)
            {
                result = Convert.ToInt32(raw);
                return true;
            }
        }
        catch
        {
            // ignore conversion failures
        }

        return false;
    }
}