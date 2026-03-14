using FluentValidation;

namespace Cephalon.Extensions.Models;

public record class Error
{
    private string _key = string.Empty;

    public string key
    {
        get => _key;
        set => _key = NormalizeKey(value);
    }

    private static string NormalizeKey(string? value)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;

        if (value.Length >= 2 && value[0] == '$' && value[1] == '.')
            return value.AsSpan(2).ToString();

        return value;
    }

    public string message { get; set; } = string.Empty;
    public Severity severity { get; set; } = default;
}