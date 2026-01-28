using System.ComponentModel.DataAnnotations;

namespace Assignment_AS.ViewModels;

public class VerifyOtp
{
    [Required, EmailAddress]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "OTP is required.")]

    public string Otp { get; set; } = "";

}
