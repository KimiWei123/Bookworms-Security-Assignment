using Microsoft.AspNetCore.Identity;
using System.ComponentModel.DataAnnotations;

namespace Assignment_AS.Models
{
    public class ApplicationUser :IdentityUser
    {
        [Required, MaxLength(50)]
        public string FirstName { get; set; }

        [Required, MaxLength(50)]
        public string LastName { get; set; } = "";

        // Store ENCRYPTED in DB (requirement)
        [Required]
        public string CreditCardEncrypted { get; set; } = "";

        [Required, MaxLength(20)]
        public string MobileNo { get; set; } = "";

        [Required, MaxLength(200)]
        public string BillingAddress { get; set; } = "";

        // allow all special chars -> don't over-restrict, just length
        [Required, MaxLength(300)]
        public string ShippingAddress { get; set; } = "";

        // Saved file path/name for JPG upload
        public string? PhotoPath { get; set; }
    }
}
