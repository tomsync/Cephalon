namespace Nezaapp.Shared.Authorization;

public static class NezaappAuthPolicies
{
    public const string AuthenticatedUser = "nezaapp.authenticated-user";
    public const string Admin = "nezaapp.admin";
    public const string TenantBoundUser = "nezaapp.tenant-bound-user";
}
