using Cephalon.Extensions.Converters;
using System.Text.Json;

namespace Cephalon.Extensions.Extensions;

public static class JsonSerializerOptionsExtensions
{
    public static JsonSerializerOptions AddCephalonDefaults(this JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        options.PropertyNamingPolicy = null;
        options.DictionaryKeyPolicy = null;
        options.PropertyNameCaseInsensitive = true;

        if (!options.Converters.OfType<TrimmingStringJsonConverter>().Any())
        {
            options.Converters.Add(new TrimmingStringJsonConverter());
        }

        return options;
    }
}
