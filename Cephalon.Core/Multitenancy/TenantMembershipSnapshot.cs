using Cephalon.Core.Contracts;
using Snowfake.ix;

namespace Cephalon.Core.Multitenancy;

public sealed record TenantMembershipSnapshot(
    Sfid membership_id,
    Sfid tenant_id,
    string? tenant_slug,
    string? tenant_display_name,
    Sfid platform_user_id,
    string primary_email,
    string? user_name,
    string display_name,
    string? phone_number,
    string? tenant_user_id,
    TenantMembershipStatus status,
    bool is_owner,
    bool is_default_tenant,
    IReadOnlyList<string> role_names);
