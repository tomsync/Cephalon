namespace Neza.Api;

/// <summary>
/// Represents a weather forecast for a specific date, including temperature information and an optional summary
/// description. <see cref="WeatherForecast"/> <seealso cref="WeatherForecast"/> instances can be used to convey weather-related data in applications or services.
/// </summary>
/// <remarks>
/// - The <see cref="Date"/> property indicates the date for which the forecast is applicable.
/// - The <see cref="TemperatureC"/> property provides the temperature in degrees Celsius.
/// - The <see cref="TemperatureF"/> property calculates the temperature in degrees Fahrenheit based on the Celsius value.
/// - The <see cref="Summary"/> property can hold a brief description of the weather conditions.
/// - This class can be used in API responses to convey weather forecast data.
/// </remarks>
/// <example>{"json":{}}</example>
/// <seealso cref="Neza.Api.WeatherForecast" />
/// <seealso href="#/model/weatherforecast">Model: WeatherForecast</seealso>
public class WeatherForecast
{
    /// <summary>
    /// Gets or sets the date associated with this instance.
    /// </summary>
    public DateOnly Date { get; set; }

    /// <summary>
    /// Gets or sets the temperature in degrees Celsius.
    /// </summary>
    /// <remarks>
    /// - The temperature is represented as an integer value.
    /// - Valid temperature range is typically between -20 and 55 degrees Celsius.
    /// </remarks>
    /// <example>
    /// 92
    /// </example>
    public int TemperatureC { get; set; } = 35;

    /// <summary>
    /// Gets the temperature in degrees Fahrenheit.
    /// </summary>
    /// <remarks>
    /// ทดสอบการใส่คำอธิบายเป็นภาษาไทย
    /// ใช้สำหรับแปลงอุณหภูมิจากเซลเซียสเป็นฟาเรนไฮต์
    /// </remarks>
    /// <example>33</example>
    public int TemperatureF => 32 + (int)(TemperatureC / 0.5556);

    /// <summary>
    /// Gets or sets the summary description.
    /// </summary>
    public string? Summary { get; set; }
}


