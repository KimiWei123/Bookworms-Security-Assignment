using Assignment_AS.Models;
using Assignment_AS.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Assignment_AS.Pages;

public class IndexModel : PageModel
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly CryptoService _crypto;

    public string? FullName { get; set; }
    public string? MaskedCard { get; set; }
    public string? PhotoPath { get; set; }

    // ✅ NEW (needed by your Personal Info UI)
    public string? MobileNo { get; set; }
    public string? BillingAddress { get; set; }
    public string? ShippingAddress { get; set; }

    public IndexModel(UserManager<ApplicationUser> userManager, CryptoService crypto)
    {
        _userManager = userManager;
        _crypto = crypto;
    }

    public async Task OnGetAsync()
    {
        if (User.Identity?.IsAuthenticated != true)
            return;

        var user = await _userManager.GetUserAsync(User);
        if (user == null)
            return;

        FullName = $"{user.FirstName} {user.LastName}".Trim();

        MobileNo = user.MobileNo;
        BillingAddress = user.BillingAddress;
        ShippingAddress = user.ShippingAddress;
        PhotoPath = user.PhotoPath;

        // ✅ Mask credit card safely (avoid decrypt crash)
        if (!string.IsNullOrWhiteSpace(user.CreditCardEncrypted) &&
            user.CreditCardEncrypted != "N/A")
        {
            try
            {
                var cc = _crypto.Decrypt(user.CreditCardEncrypted);
                MaskedCard = _crypto.Mask(cc);
            }
            catch
            {
                // If decrypt fails for any reason, do not crash homepage
                MaskedCard = "Unavailable";
            }
        }
        else
        {
            MaskedCard = "N/A";
        }

        // Optional: nice display if empty values
        MobileNo ??= "-";
        BillingAddress ??= "-";
        ShippingAddress ??= "-";
        PhotoPath ??= "";
    }
}
