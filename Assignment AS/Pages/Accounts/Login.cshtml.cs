using Assignment_AS.Models;
using Assignment_AS.Services;
using Assignment_AS.ViewModels;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using System.Text.Json;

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
        SignInManager<ApplicationUser> signInManager,
        UserManager<ApplicationUser> userManager,
        AuditService audit,
        EmailOtpService otp,
        ReCaptchaService recaptcha,
        IConfiguration config)
    {
        _signInManager = signInManager;
        _userManager = userManager;
        _audit = audit;
        _otp = otp;
        _recaptcha = recaptcha;
        _config = config;
    }

    [BindProperty]
    public Login Input { get; set; } = new();

    public string ReCaptchaSiteKey => _config["GoogleReCaptcha:SiteKey"] ?? "";

    public void OnGet() { }

    public async Task<IActionResult> OnPostAsync()
    {
        // verify captcha first (reCAPTCHA v3)
        var token = Request.Form["g-recaptcha-response"].ToString();
        var verify = await _recaptcha.VerifyTokenAsync(token);

        const double MinScore = 0.5;
        if (!verify.Success || verify.Score < MinScore || !string.Equals(verify.Action, "login", StringComparison.OrdinalIgnoreCase))
        {
            ModelState.AddModelError(string.Empty, "CAPTCHA verification failed. Please try again.");
            return Page();
        }

        if (!ModelState.IsValid)
            return Page();

        var user = await _userManager.FindByEmailAsync(Input.Email);

        // Prevent user enumeration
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

        // ✅ Generate + Send OTP
        var otp = await _otp.GenerateOtpAsync(user);

        System.Diagnostics.Debug.WriteLine($"[OTP DEBUG] {user.Email} OTP: {otp}");
        Console.WriteLine($"[OTP DEBUG] {user.Email} OTP: {otp}");

        await _otp.SendOtpAsync(user, otp);

        await _audit.LogAsync("TwoFAChallenge", user.Id, user.Email);

        // Ensure NOT logged in yet
        await _signInManager.SignOutAsync();

        // Save email for VerifyOtp page
        TempData["OtpEmail"] = user.Email;

        // ✅ VerifyOtp is OUTSIDE Accounts
        return RedirectToPage("/VerifyOtp");
    }
}
