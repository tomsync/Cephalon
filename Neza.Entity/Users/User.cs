using System;
using System.Collections.Generic;
using System.Text;

namespace Neza.Entity.Users;

public class User
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public string Email { get; private set; } = default!;
    public string DisplayName { get; private set; } = default!;
    public DateTimeOffset CreatedAt { get; private set; } = DateTimeOffset.UtcNow;

    private User() { } // EF
    public User(string email, string displayName)
    {
        Email = email.Trim().ToLowerInvariant();
        DisplayName = displayName.Trim();
    }
}
