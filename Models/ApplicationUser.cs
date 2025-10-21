using Microsoft.AspNetCore.Identity;

namespace ASM1.Models
{
    public class ApplicationUser : IdentityUser
    {
        public string? Address { get; set; }
        public string? FullName { get; set; }
    }
}