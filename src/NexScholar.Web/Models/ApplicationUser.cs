using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace NexScholar.Web.Models
{
    public class ApplicationUser : IdentityUser
    {
        [Required]
        [StringLength(100)]
        public string FullName { get; set; } = string.Empty;

        [StringLength(150)]
        public string? Institution { get; set; }
    }
}