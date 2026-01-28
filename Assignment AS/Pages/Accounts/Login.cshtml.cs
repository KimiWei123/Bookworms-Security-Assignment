using Assignment_AS.Models;
using Assignment_AS.Services;
using Assignment_AS.ViewModels;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Assignment_AS.Pages.Accounts;

public class LoginModel : PageModel
{
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly AuditService _audit;
    private readonly EmailOtpService _otp;
    private readonly ReCaptchaService _recaptcha;
    private readonly IConfiguration _config;

    public LoginModel(
        ReCaptchaService recaptcha,
        IConfiguration config,
        SignInManager<ApplicationUser> signInManager,
        UserManager<ApplicationUser> userManager,
        AuditService audit,
        EmailOtpService otp)
    {
        _recaptcha = recaptcha;
        _config = config;
        _signInManager = signInManager;
        _userManager = userManager;
        _audit = audit;
        _otp = otp;
    }

    [BindProperty]
    public Login Input { get; set; } = new();

    public string ReCaptchaSiteKey => _config["GoogleReCaptcha:SiteKey"] ?? "";

    public async Task<IActionResult> OnPostAsync()
    {
        var token = Request.Form["g-recaptcha-response"].ToString();

        // For v2 keys, only success is available. Accept success==true.
        var (success, score, action, errors) = await _recaptcha.VerifyTokenAsync(token);
        if (!success)
        {
            ModelState.AddModelError(string.Empty, "CAPTCHA verification failed. Please try again.");
            return Page();
        }

        if (!ModelState.IsValid)
            return Page();

        var user = await _userManager.FindByEmailAsync(Input.Email);

        if (user == null)
        {
            await _audit.LogAsync("LoginFail", null, Input.Email);
            ModelState.AddModelError(string.Empty, "Invalid login credentials.");
            return Page();
        }

        var result = await _signInManager.PasswordSignInAsync(
            user, Input.Password, false, lockoutOnFailure: true);

        if (result.IsLockedOut)
        {
            await _audit.LogAsync("LockedOut", user.Id, user.Email);
            ModelState.AddModelError(string.Empty,
                "Account locked due to too many failed attempts. Try again later.");
            return Page();
        }

        if (!result.Succeeded)
        {
            await _audit.LogAsync("LoginFail", user.Id, user.Email);
            ModelState.AddModelError(string.Empty, "Invalid login credentials.");
            return Page();
        }

        var otp = await _otp.GenerateOtpAsync(user);
        await _otp.SendOtpAsync(user, otp);
        await _audit.LogAsync("TwoFAChallenge", user.Id, user.Email);

        // TEMP DEBUG: surface OTP to next page — remove in production
        TempData["OtpDebug"] = otp;

        await _signInManager.SignOutAsync();
        TempData["OtpEmail"] = user.Email;
        return RedirectToPage("/VerifyOtp");
    }
}