namespace Cephalon.Core.Models.Settings;

public sealed class ReverseProxySettings
{
    public const string SectionName = "ReverseProxy";

    public bool Enabled { get; set; }
    public bool RequireHeaderSymmetry { get; set; }
    public int? ForwardLimit { get; set; } = 2;
    public string[] KnownProxies { get; set; } = [];
    public string[] KnownNetworks { get; set; } = [];
}
