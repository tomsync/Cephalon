using Microsoft.AspNetCore.Mvc;

namespace Neza.Api.Controllers
{
    [ApiController]
    [Route("[controller]")]
    public class WeatherForecastController : ControllerBase
    {
        private static readonly string[] Summaries =
        [
            "Freezing", "Bracing", "Chilly", "Cool", "Mild", "Warm", "Balmy", "Hot", "Sweltering", "Scorching"
        ];

        ///// <summary>
        ///// Retrieves a collection of weather forecast data for the next five days.
        ///// </summary>
        ///// <returns>An enumerable collection of <see cref="WeatherForecast"/> objects, each representing the forecast for a
        ///// single day.</returns>
        //[HttpGet("GetList")]
        //public IEnumerable<WeatherForecast> GetList()
        //{
        //    return Enumerable.Range(1, 5).Select(index => new WeatherForecast
        //    {
        //        Date = DateOnly.FromDateTime(DateTime.Now.AddDays(index)),
        //        TemperatureC = Random.Shared.Next(-20, 55),
        //        Summary = Summaries[Random.Shared.Next(Summaries.Length)]
        //    })
        //    .ToArray();
        //}


        /// <summary>
        /// Retrieves a weather forecast data for a day.
        /// </summary>
        /// <returns>An data of <see cref="WeatherForecast"/> object, each representing the forecast for a
        /// single day.</returns>
        [HttpGet]
        public WeatherForecast Get()
        {
            return new WeatherForecast
            {
                Date = DateOnly.FromDateTime(DateTime.Now),
                TemperatureC = Random.Shared.Next(-20, 55),
                Summary = Summaries[Random.Shared.Next(Summaries.Length)]
            };
        }


        [HttpPost]
        public IActionResult Post([FromBody] WeatherForecast forecast)
        {
            // In a real application, you might save the forecast to a database or perform other actions.
            return CreatedAtAction(nameof(Get), new { date = forecast.Date }, forecast);
        }
    }
}
