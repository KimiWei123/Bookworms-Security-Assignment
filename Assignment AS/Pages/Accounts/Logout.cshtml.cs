using Assignment_AS.Models;
using Assignment_AS.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Assignment_AS.Pages.Accounts;

public class LogoutModel : PageModel
{
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly AuditService _audit;

    public LogoutModel(SignInManager<ApplicationUser> signInManager,
        UserManager<ApplicationUser> userManager,
        AuditService audit)
    {
        _signInManager = signInManager;
        _userManager = userManager;
        _audit = audit;
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var user = await _userManager.GetUserAsync(User);
        await _audit.LogAsync("Logout", user?.Id, user?.Email);

        await _signInManager.SignOutAsync();
        return RedirectToPage("/Accounts/Login");
    }
}
