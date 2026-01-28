using System.Security.Claims;
using System.Linq;
using System;
using System.Threading.Tasks;
using Assignment_AS.Data;
using Assignment_AS.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Assignment_AS.Pages;

public class VerifyOtpModel : PageModel
{       
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly ApplicationDbContext _db;

    public VerifyOtpModel(
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        ApplicationDbContext db)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _db = db;
    }

    public class InputModel
    {
        public string Email { get; set; } = "";
        public string Otp { get; set; } = "";
    }

    [BindProperty]
    public InputModel Input { get; set; } = new();

    public int CooldownLeft { get; set; } = 0;

    public void OnGet()
    {
        // populate hidden email from TempData so the form posts it reliably
        if (TempData["OtpEmail"] is string email && !string.IsNullOrEmpty(email))
        {
            Input.Email = email;
            // keep TempData so Resend handler can still use it if needed
            TempData.Keep("OtpEmail");
        }

        // Optionally populate CooldownLeft if stored in TempData
        if (TempData.TryGetValue("CooldownLeft", out var val) && int.TryParse(val?.ToString(), out var v))
            CooldownLeft = v;
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var email = Input.Email;
        if (string.IsNullOrEmpty(email)) return RedirectToPage("/Accounts/Login");

        var user = await _userManager.FindByEmailAsync(email);
        if (user == null) return RedirectToPage("/Accounts/Login");

        var otpIsValid = await _userManager.VerifyTwoFactorTokenAsync(
            user, TokenOptions.DefaultEmailProvider, Input.Otp);

        if (!otpIsValid)
        {
            ModelState.AddModelError(string.Empty, "Invalid OTP");
            return Page();
        }

        // OPTIONAL: invalidate other sessions
        var existing = _db.UserSessions.Where(s => s.UserId == user.Id && s.IsValid);
        foreach (var e in existing) e.IsValid = false;
        await _db.SaveChangesAsync();

        var session = new UserSession
        {
            UserId = user.Id,
            UserAgent = Request.Headers["User-Agent"].ToString(),
            IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
            CreatedUtc = DateTime.UtcNow,
            ExpiresUtc = DateTime.UtcNow.AddMinutes(15),
            IsValid = true
        };
        _db.UserSessions.Add(session);
        await _db.SaveChangesAsync();

        var principal = await _signInManager.CreateUserPrincipalAsync(user);
        var identity = (ClaimsIdentity)principal.Identity!;
        identity.AddClaim(new Claim("SessionId", session.Id));

        await HttpContext.SignInAsync(IdentityConstants.ApplicationScheme, principal);

        return RedirectToPage("/Index");
    }

    // Add handler for Resend if you have that logic
    public async Task<IActionResult> OnPostResendAsync()
    {
        var email = TempData["OtpEmail"] as string;
        if (string.IsNullOrEmpty(email)) return RedirectToPage("/Accounts/Login");

        var user = await _userManager.FindByEmailAsync(email);
        if (user == null) return RedirectToPage("/Accounts/Login");

        // call your EmailOtpService to generate/send OTP (not shown here)
        // TempData.Keep("OtpEmail"); // keep for next request
        TempData["Msg"] = "OTP resent (check email).";
        return RedirectToPage();
    }
}
