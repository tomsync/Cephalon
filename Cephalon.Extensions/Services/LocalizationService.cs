using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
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
    /// Retrieves the string value associated with the specified key, or returns a default value if the key is not
    /// found.
    /// </summary>
    /// <param name="key">The key to locate the string value. Cannot be null or empty.</param>
    /// <param name="defaultString">The value to return if the specified key does not exist. Can be null.</param>
    /// <returns>The string value associated with the specified key, or the value of <paramref name="defaultString"/> if the key
    /// is not found.</returns>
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
    private readonly List<(IStringLocalizer Localizer, int Priority)> _localizers = new();
    private readonly object _lock = new();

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
        lock (_lock)
        {
            _localizers.Add((localizer, priority));
            // Sort by priority descending (highest priority first)
            _localizers.Sort((a, b) => b.Priority.CompareTo(a.Priority));
        }
    }

    public string GetString(string key)
    {
        // Check registered localizers by priority order
        lock (_lock)
        {
            foreach (var (localizer, _) in _localizers)
            {
                var val = localizer[key];
                if (!val.ResourceNotFound)
                {
                    return val.Value;
                }
            }
        }

        // Fallback to default localizer
        var defaultVal = Localizer[key];
        if (defaultVal.ResourceNotFound)
        {
            return key;
        }
        return defaultVal.Value;
    }

    public string GetString(string key, params object[] arguments)
    {
        // Check registered localizers by priority order
        lock (_lock)
        {
            foreach (var (localizer, _) in _localizers)
            {
                var val = localizer[key, arguments];
                if (!val.ResourceNotFound)
                {
                    return val.Value;
                }
            }
        }

        // Fallback to default localizer
        var defaultVal = Localizer[key, arguments];
        if (defaultVal.ResourceNotFound)
        {
            return key;
        }
        return defaultVal.Value;
    }

    public string GetDefaultString(string key, string? defaultString = null)
    {
        // Check registered localizers by priority order
        lock (_lock)
        {
            foreach (var (localizer, _) in _localizers)
            {
                var val = localizer[key];
                if (!val.ResourceNotFound)
                {
                    return val.Value;
                }
            }
        }

        // Fallback to default localizer
        var defaultVal = Localizer[key];
        if (defaultVal.ResourceNotFound)
        {
            return defaultString ?? key;
        }
        return defaultVal.Value;
    }

    public string GetDefaultString(string key, string? defaultString, params object[] arguments)
    {
        // Check registered localizers by priority order
        lock (_lock)
        {
            foreach (var (localizer, _) in _localizers)
            {
                var val = localizer[key, arguments];
                if (!val.ResourceNotFound)
                {
                    return val.Value;
                }
            }
        }

        // Fallback to default localizer
        var defaultVal = Localizer[key, arguments];
        if (defaultVal.ResourceNotFound)
        {
            var fallback = defaultString ?? key;
            if (arguments != null && arguments.Length > 0)
            {
                try
                {
                    return string.Format(fallback, arguments);
                }
                catch (FormatException)
                {
                    return FormatPartial(fallback, arguments);
                }
            }
            return fallback;
        }
        return defaultVal.Value;
    }

    private static string FormatPartial(string format, object[] arguments)
    {
        for (int i = 0; i < arguments.Length; i++)
        {
            format = format.Replace($"{{{i}}}", arguments[i]?.ToString() ?? string.Empty);
        }
        return format;
    }

    public IStringLocalizer GetLocalizer(Type resourceSource)
    {
        return _factory.Create(resourceSource);
    }
}


/*
 ///----------------------- 1: Factory แบบใช้ IStringLocalizerFactory สร้าง localizer อัตโนมัติ
public class WeatherForecastController : ControllerBase
{
    private readonly IStringLocalizerFactory _localizerFactory;
    private readonly IStringLocalizer _localizer;

    public WeatherForecastController(IStringLocalizerFactory localizerFactory)
    {
        _localizerFactory = localizerFactory;
        // สร้าง localizer จาก Controller type อัตโนมัติ
        _localizer = localizerFactory.Create(GetType());
    }

    [HttpGet]
    public IActionResult Get()
    {
        var message = _localizer["Success"];
        // หรือใช้ resource อื่น
        var errorMsg = _localizerFactory.Create(typeof(ResourceKeys))["Response.Error.Message"];
        return Ok(message);
    }
}

///----------------------- 2: Factory แบบใช้ ILocalizationService ที่สร้าง wrapper ไว้

public class WeatherForecastController : ControllerBase
{
    private readonly IStringLocalizer<ResourceKeys> _localizer;

    public WeatherForecastController(IStringLocalizer<ResourceKeys> localizer)
    {
        _localizer = localizer;
    }

    [HttpGet]
    public IActionResult Get()
    {
        var message = _localizer[ResourceKeys.Response.SuccessMessage];
        return Ok(message);
    }
}

///----------------------- 3: Factory แบบใช้ ILocalizationService ที่สร้าง wrapper ไว้
public class MyController : ControllerBase
{
    private readonly ILocalizationService _localization;

    public MyController(ILocalizationService localization)
    {
        _localization = localization;
    }

    [HttpGet]
    public IActionResult Get()
    {
        // ใช้ Localizer property แบบ non-generic
        var message = _localization.Localizer["Response.Success.Message"];
        return Ok(message);
    }
}
*/