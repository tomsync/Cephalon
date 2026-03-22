using Microsoft.Extensions.Localization;

namespace Cephalon.Extensions.Services;

/// <summary>
/// Provides localization services for retrieving localized strings.
/// </summary>
public interface ILocalizationService
{
    /// <summary>
    /// Gets the default <see cref="IStringLocalizer"/> instance.
    /// </summary>
    IStringLocalizer Localizer { get; }

    /// <summary>
    /// Gets a localized string for the specified key.
    /// </summary>
    /// <param name="key">The resource key.</param>
    /// <returns>The localized string.</returns>
    string GetString(string key);

    /// <summary>
    /// Gets a formatted localized string for the specified key and arguments.
    /// </summary>
    /// <param name="key">The resource key.</param>
    /// <param name="arguments">Arguments to format the string.</param>
    /// <returns>The formatted localized string.</returns>
    string GetString(string key, params object[] arguments);

    /// <summary>
    /// Retrieves the string value associated with the specified key, or returns a default value if the key is not found.
    /// </summary>
    /// <param name="key">The key to locate the string value. Cannot be null or empty.</param>
    /// <param name="defaultString">The value to return if the specified key does not exist. Can be null.</param>
    /// <returns>The string value associated with the specified key, or the value of <paramref name="defaultString"/> if the key is not found.</returns>
    string GetDefaultString(string key, string? defaultString);

    /// <summary>
    /// Gets a formatted localized string with default fallback.
    /// </summary>
    /// <param name="key">The resource key.</param>
    /// <param name="defaultString">Default value if resource not found.</param>
    /// <param name="arguments">Arguments to format the string.</param>
    /// <returns>The formatted localized string.</returns>
    string GetDefaultString(string key, string? defaultString, params object[] arguments);

    /// <summary>
    /// Gets an <see cref="IStringLocalizer"/> for the specified resource source.
    /// </summary>
    /// <param name="resourceSource">The resource source type.</param>
    /// <returns>An <see cref="IStringLocalizer"/> instance.</returns>
    IStringLocalizer GetLocalizer(Type resourceSource);

    /// <summary>
    /// Registers an IStringLocalizer instance with a priority for localization override.
    /// Higher priority localizers are checked first. Top-level projects should have higher priority.
    /// </summary>
    /// <param name="localizer">The localizer instance to register.</param>
    /// <param name="priority">Priority level (higher values = higher priority). Default is 0.</param>
    void RegisterLocalizer(IStringLocalizer localizer, int priority = 0);
}

public class LocalizationService : ILocalizationService
{
    private readonly IStringLocalizerFactory _factory;
    private readonly Lazy<IStringLocalizer> _defaultLocalizer;
    private readonly object _lock = new();
    private RegisteredLocalizer[] _localizers = [];

    public LocalizationService(IStringLocalizerFactory factory)
    {
        _factory = factory;
        _defaultLocalizer = new Lazy<IStringLocalizer>(() => _factory.Create(typeof(Resources.ResourceKeys)));
    }

    /// <summary>
    /// Gets the default localizer (non-generic).
    /// </summary>
    public IStringLocalizer Localizer => _defaultLocalizer.Value;

    /// <summary>
    /// Registers a localizer with specified priority.
    /// Higher priority localizers are checked first when resolving resource keys.
    /// </summary>
    public void RegisterLocalizer(IStringLocalizer localizer, int priority = 0)
    {
        ArgumentNullException.ThrowIfNull(localizer);

        lock (_lock)
        {
            var localizers = new RegisteredLocalizer[_localizers.Length + 1];
            Array.Copy(_localizers, localizers, _localizers.Length);
            localizers[^1] = new RegisteredLocalizer(localizer, priority);
            Array.Sort(localizers, static (left, right) => right.Priority.CompareTo(left.Priority));
            _localizers = localizers;
        }
    }

    public string GetString(string key)
        => ResolveString(key, key);

    public string GetString(string key, params object[] arguments)
        => ResolveString(key, key, arguments);

    public string GetDefaultString(string key, string? defaultString)
        => ResolveString(key, defaultString ?? key);

    public string GetDefaultString(string key, string? defaultString, params object[] arguments)
        => ResolveString(key, defaultString ?? key, arguments);

    public IStringLocalizer GetLocalizer(Type resourceSource)
    {
        ArgumentNullException.ThrowIfNull(resourceSource);
        return _factory.Create(resourceSource);
    }

    private string ResolveString(string key, string fallback, params object[]? arguments)
    {
        ArgumentException.ThrowIfNullOrEmpty(key);

        var localizers = _localizers;
        foreach (var registration in localizers)
        {
            var value = GetLocalizedValue(registration.Localizer, key, arguments);
            if (!value.ResourceNotFound)
            {
                return value.Value;
            }
        }

        var defaultValue = GetLocalizedValue(Localizer, key, arguments);
        if (!defaultValue.ResourceNotFound)
        {
            return defaultValue.Value;
        }

        return FormatFallback(fallback, arguments);
    }

    private static LocalizedString GetLocalizedValue(IStringLocalizer localizer, string key, object[]? arguments)
        => arguments is { Length: > 0 }
            ? localizer[key, arguments]
            : localizer[key];

    private static string FormatFallback(string fallback, object[]? arguments)
    {
        if (arguments is not { Length: > 0 })
        {
            return fallback;
        }

        try
        {
            return string.Format(fallback, arguments);
        }
        catch (FormatException)
        {
            return FormatPartial(fallback, arguments);
        }
    }

    private static string FormatPartial(string format, object[] arguments)
    {
        for (var i = 0; i < arguments.Length; i++)
        {
            format = format.Replace($"{{{i}}}", arguments[i]?.ToString() ?? string.Empty);
        }

        return format;
    }

    private readonly record struct RegisteredLocalizer(IStringLocalizer Localizer, int Priority);
}
