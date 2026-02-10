using System.ComponentModel.DataAnnotations;

namespace Assignment_AS.ViewModels;

public class ChangePasswordViewModel
{
 [Required, EmailAddress]
 public string Email { get; set; } = "";

 // OTP6 digits
 [Required]
 [StringLength(6, MinimumLength =6)]
 public string Otp { get; set; } = "";

 [Required, MinLength(12)]
 public string NewPassword { get; set; } = "";

 [Required, Compare("NewPassword")]
 public string ConfirmPassword { get; set; } = "";
}
