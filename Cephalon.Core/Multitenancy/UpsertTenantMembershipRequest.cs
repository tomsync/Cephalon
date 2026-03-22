using Cephalon.Core.Contracts;
using Snowfake.ix;

namespace Cephalon.Core.Multitenancy;

public sealed record UpsertTenantMembershipRequest(
    Sfid tenant_id,
    Sfid? platform_user_id,
    string email,
    string? user_name,
    string display_name,
    string? phone_number,
    string? tenant_user_id = null,
    bool is_owner = false,
    bool is_default_tenant = false,
    TenantMembershipStatus status = TenantMembershipStatus.Active,
    IReadOnlyList<string>? role_names = null);
