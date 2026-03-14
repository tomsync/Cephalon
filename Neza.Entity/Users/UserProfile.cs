using System;
using System.Collections.Generic;
using System.Text;

namespace Neza.Entity.Users;

public class UserProfile
{
    public Guid UserId { get; private set; }
    public string? Bio { get; private set; }

    private UserProfile() { } // EF
    public UserProfile(Guid userId, string? bio)
    {
        UserId = userId;
        Bio = string.IsNullOrWhiteSpace(bio) ? null : bio.Trim();
    }
}