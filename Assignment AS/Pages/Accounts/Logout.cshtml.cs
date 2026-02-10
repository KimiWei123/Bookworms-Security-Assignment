using Assignment_AS.Models;
using Assignment_AS.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Assignment_AS.Data;
using System.Security.Claims;

namespace Assignment_AS.Pages.Accounts;

public class LogoutModel : PageModel
{
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly AuditService _audit;
    private readonly ApplicationDbContext _db;

    public LogoutModel(SignInManager<ApplicationUser> signInManager,
        UserManager<ApplicationUser> userManager,
        AuditService audit,
        ApplicationDbContext db)
    {
        _signInManager = signInManager;
        _userManager = userManager;
        _audit = audit;
        _db = db;
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var user = await _userManager.GetUserAsync(User);
        await _audit.LogAsync("Logout", user?.Id, user?.Email);

        // Invalidate server-side session if present
        var sid = User.FindFirst("SessionId")?.Value;
        if (!string.IsNullOrEmpty(sid))
        {
            var session = await _db.UserSessions.FindAsync(sid);
            if (session != null)
            {
                session.IsValid = false;
                session.ExpiresUtc = DateTime.UtcNow;
                _db.UserSessions.Update(session);
                await _db.SaveChangesAsync();
                await _audit.LogAsync("Session_Invalidated", user?.Id, user?.Email);
            }
        }

        await _signInManager.SignOutAsync();
        return RedirectToPage("/Accounts/Login");
    }
}
