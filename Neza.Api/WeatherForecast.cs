namespace Neza.Api;

/// <summary>
/// Represents a weather forecast for a specific date, including temperature information and an optional summary
/// description.
/// </summary>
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
