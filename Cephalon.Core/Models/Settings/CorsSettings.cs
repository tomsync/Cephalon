namespace Cephalon.Core.Models.Settings;

public sealed class CorsSettings
{
    public const string SectionName = "Cors";
    public const string DefaultPolicyName = "CephalonCors";

    public bool Enabled { get; set; }
    public bool AllowAnyMethod { get; set; } = true;
    public bool AllowAnyHeader { get; set; } = true;
    public bool AllowCredentials { get; set; }
    public int PreflightMaxAgeSeconds { get; set; } = 600;
    public string[] AllowedOrigins { get; set; } = [];
    public string[] AllowedMethods { get; set; } = [];
    public string[] AllowedHeaders { get; set; } = [];
    public string[] ExposedHeaders { get; set; } = [];
}
