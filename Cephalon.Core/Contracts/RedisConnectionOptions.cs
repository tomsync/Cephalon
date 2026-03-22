using StackExchange.Redis;

namespace Cephalon.Core.Contracts;

public sealed class RedisConnectionOptions
{
    public const string SectionName = "RedisConnection";

    public string? ConnectionString { get; set; }
    public string[] Endpoints { get; set; } = Array.Empty<string>();
    public bool Ssl { get; set; } = false;
    public string? User { get; set; }
    public string? Password { get; set; }
    public int ConnectTimeoutMs { get; set; } = 5000;
    public int SyncTimeoutMs { get; set; } = 5000;
    public int ConnectRetry { get; set; } = 3;
    public bool AbortOnConnectFail { get; set; } = false;
    public string KeyPrefix { get; set; } = "";
    public string? ServiceName { get; set; }
    public bool AllowAdmin { get; set; } = false;
    public int DefaultDatabase { get; set; } = -1;
    public string? ClientName { get; set; }

    public bool IsConfigured()
        => !string.IsNullOrWhiteSpace(ConnectionString) || Endpoints.Length > 0;

    public ConfigurationOptions ToConfigurationOptions()
    {
        var configuration = string.IsNullOrWhiteSpace(ConnectionString)
            ? new ConfigurationOptions()
            : ConfigurationOptions.Parse(ConnectionString);

        foreach (var endpoint in Endpoints.Where(x => !string.IsNullOrWhiteSpace(x)))
        {
            configuration.EndPoints.Add(endpoint);
        }

        configuration.Ssl = Ssl || configuration.Ssl;
        configuration.User ??= User;
        configuration.Password ??= Password;
        configuration.ConnectTimeout = ConnectTimeoutMs;
        configuration.SyncTimeout = SyncTimeoutMs;
        configuration.ConnectRetry = ConnectRetry;
        configuration.AbortOnConnectFail = AbortOnConnectFail;
        configuration.AllowAdmin = AllowAdmin;

        if (DefaultDatabase >= 0)
            configuration.DefaultDatabase = DefaultDatabase;

        if (!string.IsNullOrWhiteSpace(ServiceName))
            configuration.ServiceName = ServiceName;

        if (!string.IsNullOrWhiteSpace(ClientName))
            configuration.ClientName = ClientName;

        return configuration;
    }
}
