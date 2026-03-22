using System.ComponentModel.DataAnnotations;

namespace Mod.Users;

public sealed class CreateUserFormModel
{
    [Required]
    [EmailAddress]
    public string email { get; set; } = string.Empty;

    [Required]
    [StringLength(120)]
    public string display_name { get; set; } = string.Empty;

    [StringLength(1000)]
    public string? bio { get; set; }
}
