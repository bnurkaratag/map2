using Microsoft.AspNetCore.Identity;

namespace map2.Models
{
    public class ApplicationUser : IdentityUser
    {
        public string FirstName { get; set; } = "";
        public string LastName { get; set; } = "";
        public bool IsActive { get; set; } = true;
        public DateTime? DeactivateAt { get; set; }
        public string? DeactiviatedByUserId { get; set; }

    }
}
