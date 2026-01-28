using System.ComponentModel.DataAnnotations;

namespace Assignment_AS.ViewModels;

public class RegisterAcc
{
    [Required, MaxLength(50)]
    public string FirstName { get; set; } = "";

    [Required, MaxLength(50)]
    public string LastName { get; set; } = "";

    [Required]
    public string CreditCardNo { get; set; } = "";

    [Required, MaxLength(20)]
    [RegularExpression(@"^\d{8,20}$", ErrorMessage = "Mobile No must be digits only (8–20 digits).")]
    public string MobileNo { get; set; } = "";

    [Required, MaxLength(200)]
    public string BillingAddress { get; set; } = "";

    // allow special chars: don't restrict, just length
    [Required, MaxLength(300)]
    public string ShippingAddress { get; set; } = "";

    [Required, EmailAddress]
    public string Email { get; set; } = "";

    [Required, DataType(DataType.Password)]
    public string Password { get; set; } = "";

    [Required, DataType(DataType.Password)]
    [Compare(nameof(Password), ErrorMessage = "Password and confirmation password does not match.")]
    public string ConfirmPassword { get; set; } = "";

    [Required]
    public IFormFile Photo { get; set; } = default!;
}
