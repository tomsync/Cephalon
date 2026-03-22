using Microsoft.Extensions.Configuration;

namespace Nezaapp.Shared.Models;

public sealed class NezaappAuthenticationOptions
{
    [ConfigurationKeyName("storage_key")]
    public string StorageKey { get; set; } = "nezaapp.auth.session";

    [ConfigurationKeyName("sign_in_path")]
    public string SignInPath { get; set; } = "/sign-in";

    [ConfigurationKeyName("signed_out_path")]
    public string SignedOutPath { get; set; } = "/";

    [ConfigurationKeyName("warning_window_minutes")]
    public int WarningWindowMinutes { get; set; } = 10;

    [ConfigurationKeyName("inactivity_warning_minutes")]
    public int InactivityWarningMinutes { get; set; } = 30;

    [ConfigurationKeyName("inactivity_logout_grace_minutes")]
    public int InactivityLogoutGraceMinutes { get; set; } = 10;

    [ConfigurationKeyName("monitor_interval_seconds")]
    public int MonitorIntervalSeconds { get; set; } = 30;

    [ConfigurationKeyName("activity_refresh_window_seconds")]
    public int ActivityRefreshWindowSeconds { get; set; } = 120;
}
