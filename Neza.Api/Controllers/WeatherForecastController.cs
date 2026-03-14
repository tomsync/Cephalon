using Cephalon.Core.Factory;
using Cephalon.Core.Models;
using Cephalon.Extensions.Factory;
using Cephalon.Extensions.Models;
using Cephalon.Extensions.Services;
using Microsoft.AspNetCore.Mvc;
using System.DirectoryServices.Protocols;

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

        private readonly ILocalizationService _localize;
        public WeatherForecastController(ILocalizationService localization )
        {
            _localize = localization;
        }

        /// <summary>
        /// Retrieves a collection of weather forecast data for the next five days.
        /// </summary>
        /// <returns>An enumerable collection of <see cref="WeatherForecast"/> objects, each representing the forecast for a
        /// single day.</returns>
        [ProducesResponseType(typeof(IEnumerable<WeatherForecast>), StatusCodes.Status200OK)]
        [HttpGet("GetList")]
        public IEnumerable<WeatherForecast> GetList()
        {
            return Enumerable.Range(1, 5).Select(index => new WeatherForecast
            {
                Date = DateOnly.FromDateTime(DateTime.Now.AddDays(index)),
                TemperatureC = Random.Shared.Next(-20, 55),
                Summary = Summaries[Random.Shared.Next(Summaries.Length)]
            })
            .ToArray();
        }


        /// <summary>
        /// Retrieves a weather forecast data for a day.
        /// </summary>
        /// <returns>An data of <see cref="WeatherForecast"/> object, each representing the forecast for a
        /// single day.</returns>
        [ProducesResponseType(typeof(ResultModelMetadata<WeatherForecast, int>), StatusCodes.Status200OK)]
        [HttpGet]
        public ResultModelMetadata<WeatherForecast,int> Get()
        {
            var result = new ResultModelMetadata<WeatherForecast, int>();
            result.data = new WeatherForecast
            {
                Date = DateOnly.FromDateTime(DateTime.Now),
                TemperatureC = Random.Shared.Next(-20, 55),
                Summary = Summaries[Random.Shared.Next(Summaries.Length)]
            };
            //result.Fail(501004,"sdfsdfsdfd");

            result.status_code = 501111;
            //throw new Exception("Custom unauthorized exception thrown for testing purposes.");
            //result.message = _localize.GetDefaultString("WeatherForecast_{0}_Retrieved_{1}_Successfully", "Weather {0}-forecast {1}-retrieved {2}-successfully.", new string[] { "xxx","xxxx" });
            return result;
        }


        [HttpPost]
        public IActionResult Post([FromBody] WeatherForecast forecast)
        {
            // In a real application, you might save the forecast to a database or perform other actions.
            return CreatedAtAction(nameof(Get), new { date = forecast.Date }, forecast);
        }
    }
}
