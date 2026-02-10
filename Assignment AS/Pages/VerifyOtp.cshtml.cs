using Assignment_AS.Data;
using Assignment_AS.Models;
using Assignment_AS.Services;
using Assignment_AS.ViewModels;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using System.Security.Claims;

namespace Assignment_AS.Pages;

public class VerifyOtpModel : PageModel
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly AuditService _audit;
    private readonly EmailOtpService _otp;
    private readonly ApplicationDbContext _db;

    private const int RESEND_COOLDOWN_SECONDS = 30;

    public VerifyOtpModel(
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        AuditService audit,
        EmailOtpService otp,
        ApplicationDbContext db)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _audit = audit;
        _otp = otp;
        _db = db;
    }

    [BindProperty]
    public VerifyOtp Input { get; set; } = new();

    public int CooldownLeft { get; private set; }
    public string? StatusMessage { get; private set; }

    public IActionResult OnGet()
    {
        if (TempData["OtpEmail"] == null)
            return RedirectToPage("/Accounts/Login");

        Input.Email = TempData["OtpEmail"]!.ToString()!;
        TempData.Keep("OtpEmail");

        // Read msg once
        StatusMessage = TempData["Msg"] as string;
        if (!string.IsNullOrEmpty(StatusMessage)) TempData.Keep("Msg");

        CalculateCooldown();
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        TempData.Keep("OtpEmail");
        CalculateCooldown();

        if (string.IsNullOrWhiteSpace(Input.Email) && TempData["OtpEmail"] != null)
            Input.Email = TempData["OtpEmail"]!.ToString()!;

        if (!ModelState.IsValid)
        {
            ModelState.AddModelError(string.Empty, "Please enter the OTP.");
            return Page();
        }

        var user = await _userManager.FindByEmailAsync(Input.Email);
        if (user == null)
        {
            ModelState.AddModelError(string.Empty, "Invalid OTP session. Please login again.");
            return Page();
        }

        var valid = await _otp.VerifyOtpAsync(user, Input.Otp);
        if (!valid)
        {
            await _audit.LogAsync("OTP_Fail", user.Id, user.Email);
            ModelState.AddModelError(string.Empty, "Invalid or expired OTP. Please try again.");
            return Page();
        }

        // revoke sessions
        var activeSessions = _db.UserSessions
            .Where(s => s.UserId == user.Id && s.IsValid && s.ExpiresUtc > DateTime.UtcNow)
            .ToList();

        foreach (var s in activeSessions)
        {
            s.IsValid = false;
            s.ExpiresUtc = DateTime.UtcNow;
            _db.UserSessions.Update(s);
            await _audit.LogAsync("Session_Revoked", user.Id, user.Email);
        }

        var session = new UserSession
        {
            UserId = user.Id,
            UserAgent = Request.Headers["User-Agent"].ToString(),
            IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
            CreatedUtc = DateTime.UtcNow,
            LastSeenUtc = DateTime.UtcNow,
            ExpiresUtc = DateTime.UtcNow.AddMinutes(15),
            IsValid = true
        };

        _db.UserSessions.Add(session);
        await _db.SaveChangesAsync();

        var principal = await _signInManager.CreateUserPrincipalAsync(user);
        if (principal.Identity is ClaimsIdentity id)
            id.AddClaim(new Claim("SessionId", session.Id));

        await HttpContext.SignInAsync(IdentityConstants.ApplicationScheme, principal);

        await _audit.LogAsync("OTP_Success_Login", user.Id, user.Email);

        TempData.Remove("OtpEmail");
        TempData.Remove("OtpResendAt");
        TempData.Remove("Msg");

        return RedirectToPage("/Index");
    }

    public async Task<IActionResult> OnPostResendAsync()
    {
        TempData.Keep("OtpEmail");

        if (TempData["OtpEmail"] == null)
            return RedirectToPage("/Accounts/Login");

        if (TempData["OtpResendAt"] != null &&
            DateTime.TryParse(TempData["OtpResendAt"]!.ToString(), out var last))
        {
            var diff = (int)(DateTime.UtcNow - last).TotalSeconds;
            if (diff < RESEND_COOLDOWN_SECONDS)
            {
                TempData["Msg"] = $"Please wait {RESEND_COOLDOWN_SECONDS - diff}s before resending OTP.";
                TempData.Keep("OtpResendAt");
                return RedirectToPage();
            }
        }

        var email = TempData["OtpEmail"]!.ToString()!;
        var user = await _userManager.FindByEmailAsync(email);
        if (user == null) return RedirectToPage("/Accounts/Login");

        var code = await _otp.GenerateOtpAsync(user);
        await _otp.SendOtpAsync(user, code);

        await _audit.LogAsync("OTP_Resent", user.Id, user.Email);

        TempData["OtpResendAt"] = DateTime.UtcNow.ToString("O");
        TempData["Msg"] = "A new OTP has been sent to your email.";

        return RedirectToPage();
    }

    private void CalculateCooldown()
    {
        CooldownLeft = 0;

        if (TempData["OtpResendAt"] != null &&
            DateTime.TryParse(TempData["OtpResendAt"]!.ToString(), out var last))
        {
            var diff = (int)(DateTime.UtcNow - last).TotalSeconds;
            CooldownLeft = Math.Max(0, RESEND_COOLDOWN_SECONDS - diff);
            TempData.Keep("OtpResendAt");
        }
    }
}
