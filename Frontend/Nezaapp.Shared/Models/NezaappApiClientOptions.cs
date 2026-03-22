using Microsoft.Extensions.Configuration;

namespace Nezaapp.Shared.Models;

public sealed class NezaappApiClientOptions
{
    [ConfigurationKeyName("neza")]
    public ApiEndpointOptions Neza { get; set; } = new();

    [ConfigurationKeyName("system_b")]
    public ApiEndpointOptions SystemB { get; set; } = new();
}

public sealed class ApiEndpointOptions
{
    [ConfigurationKeyName("base_address")]
    public string BaseAddress { get; set; } = "/";
}
