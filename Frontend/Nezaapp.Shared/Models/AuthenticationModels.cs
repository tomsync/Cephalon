using Neza.Contracts.Identity;

namespace Nezaapp.Shared.Models;

public sealed record StoredIdentitySessionModel(
    IdentitySessionResponse session,
    bool remember_me,
    DateTimeOffset stored_at);

public sealed record NezaappAuthenticationResult(
    bool Succeeded,
    string? Message,
    int? StatusCode = null,
    bool RequiresTwoFactor = false);
