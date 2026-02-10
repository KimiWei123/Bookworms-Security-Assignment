using System.ComponentModel.DataAnnotations;

namespace Assignment_AS.ViewModels;

public class ResetPasswordViewModel
{
 [Required, EmailAddress]
 public string Email { get; set; } = "";

 [Required]
 public string? Token { get; set; }

 [Required, MinLength(12)]
 public string NewPassword { get; set; } = "";

 [Required, Compare("NewPassword")]
 public string ConfirmPassword { get; set; } = "";
}
