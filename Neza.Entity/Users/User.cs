using Cephalon.Extensions;
using Cephalon.Extensions.Entities;
using Snowfake.ix;

namespace Neza.Entity.Users;

public class User : AuditableEntity, ITenantOwnedEntity
{
    public Sfid id { get; set; }
    public Sfid tenant_id { get; set; }
    public string user_name { get; set; } = default!;
    public string normalized_user_name { get; set; } = default!;
    public string email { get; set; } = default!;
    public string normalized_email { get; set; } = default!;
    public bool email_confirmed { get; set; }
    public string? password_hash { get; set; }
    public string security_stamp { get; set; } = NewStamp();
    public string concurrency_stamp { get; set; } = NewStamp();
    public string? phone_number { get; set; }
    public bool phone_number_confirmed { get; set; }
    public bool two_factor_enabled { get; set; }
    public DateTimeOffset? lockout_end { get; set; }
    public bool lockout_enabled { get; set; } = true;
    public int access_failed_count { get; set; }
    public string display_name { get; set; } = default!;
    public Sfid? platform_user_id { get; set; }

    private User() { } // EF

    public User(Sfid id, string email, string displayName)
    {
        this.id = id;
        this.email = NormalizeEmail(email);
        user_name = this.email;
        normalized_email = NormalizeKey(this.email);
        normalized_user_name = NormalizeKey(user_name);
        display_name = displayName.Trim();
    }

    public static string NormalizeKey(string? value)
        => string.IsNullOrWhiteSpace(value)
            ? string.Empty
            : value.Trim().ToUpperInvariant();

    private static string NormalizeEmail(string email)
        => email.Trim().ToLower();

    private static string NewStamp()
        => GuidGenerator.NewString("N");
}
