using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace portal.Models;

public class ApplicationUser : IdentityUser
{
    [Required]
    [MaxLength(150)]
    public string FullName { get; set; } = string.Empty;
}
