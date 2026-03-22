using Microsoft.Extensions.Configuration;

namespace Cephalon.Core.Setup;

public static class ApiVersionConfigurationExtensions
{
    private const string ApiVersionsSection = "ApiVersions";
    private const string LegacyApiVersionsSection = "apiVerions";

    public static int[] GetConfiguredApiVersions(this IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var versions = configuration.GetSection(ApiVersionsSection).Get<int[]>()
            ?? configuration.GetSection(LegacyApiVersionsSection).Get<int[]>();

        if (versions is null || versions.Length == 0)
            return [1];

        return versions
            .Where(version => version > 0)
            .Distinct()
            .OrderBy(version => version)
            .ToArray();
    }
}
