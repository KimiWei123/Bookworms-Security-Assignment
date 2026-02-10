using Assignment_AS.Models;
using Assignment_AS.Services;
using Assignment_AS.ViewModels;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Assignment_AS.Pages.Accounts;

public class ForgotPasswordModel : PageModel
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly EmailOtpService _otp;
    private readonly AuditService _audit;
    private readonly IWebHostEnvironment _env;
    private readonly ReCaptchaService _recaptcha;

    private const int RESEND_COOLDOWN_SECONDS = 60;

    public ForgotPasswordModel(
        UserManager<ApplicationUser> userManager,
        EmailOtpService otp,
        AuditService audit,
        IWebHostEnvironment env,
        ReCaptchaService recaptcha)
    {
        _userManager = userManager;
        _otp = otp;
        _audit = audit;
        _env = env;
        _recaptcha = recaptcha;
    }

    [BindProperty]
    public ForgotPasswordViewModel Input { get; set; } = new();

    // ✅ allow POST to set these so UI can render immediately
    public bool OtpSent { get; private set; }
    public bool OtpVerified { get; private set; }
    public int ResendSecondsRemaining { get; private set; }
    public string? StatusMessage { get; private set; }

    public void OnGet()
    {
        // Read once
        var email = TempData["ForgotEmail"] as string;
        var sent = TempData["ForgotOtpSent"] as string;
        var verified = TempData["ForgotOtpVerified"] as string;
        var sentAtStr = TempData["ForgotOtpSentAt"] as string;
        var msg = TempData["Msg"] as string;

        if (!string.IsNullOrWhiteSpace(email))
        {
            Input.Email = email;
            TempData.Keep("ForgotEmail");
        }

        OtpSent = !string.IsNullOrEmpty(sent);
        if (OtpSent) TempData.Keep("ForgotOtpSent");

        OtpVerified = !string.IsNullOrEmpty(verified);
        if (OtpVerified) TempData.Keep("ForgotOtpVerified");

        StatusMessage = msg;
        if (!string.IsNullOrEmpty(msg)) TempData.Keep("Msg");

        // Cooldown
        if (!string.IsNullOrEmpty(sentAtStr) && DateTime.TryParse(sentAtStr, out var last))
        {
            var diff = (int)(DateTime.UtcNow - last).TotalSeconds;
            ResendSecondsRemaining = diff < RESEND_COOLDOWN_SECONDS ? RESEND_COOLDOWN_SECONDS - diff : 0;
            TempData.Keep("ForgotOtpSentAt");
        }
        else
        {
            ResendSecondsRemaining = 0;
        }
    }

    public async Task<IActionResult> OnPostSendOtpAsync()
    {
        // Always show OTP section after submit (even if user not found)
        if (string.IsNullOrWhiteSpace(Input.Email))
        {
            ModelState.AddModelError(string.Empty, "Please enter a valid email.");
            return Page();
        }

        // Verify reCAPTCHA token (v3)
        var token = Request.Form["g-recaptcha-response"].ToString();
        const double MinScore = 0.5;
        if (string.IsNullOrWhiteSpace(token))
        {
            ModelState.AddModelError(string.Empty, "CAPTCHA verification failed. Please try again.");
            return Page();
        }

        var verify = await _recaptcha.VerifyTokenAsync(token);
        if (!verify.Success || verify.Score < MinScore || !string.Equals(verify.Action, "forgot", StringComparison.OrdinalIgnoreCase))
        {
            ModelState.AddModelError(string.Empty, "CAPTCHA verification failed. Please try again.");
            return Page();
        }

        // Cooldown check (still keep the same-page flow)
        var sentAtStr = TempData["ForgotOtpSentAt"] as string;
        if (!string.IsNullOrEmpty(sentAtStr) && DateTime.TryParse(sentAtStr, out var last))
        {
            var diff = (int)(DateTime.UtcNow - last).TotalSeconds;
            if (diff < RESEND_COOLDOWN_SECONDS)
            {
                StatusMessage = $"Please wait {RESEND_COOLDOWN_SECONDS - diff}s before resending OTP.";
                Input.Email = Input.Email.Trim();

                // ✅ keep state in TempData for refresh
                TempData["ForgotEmail"] = Input.Email;
                TempData["ForgotOtpSent"] = "1";
                TempData["ForgotOtpSentAt"] = sentAtStr;

                // ✅ render same page + OTP visible
                OtpSent = true;
                ResendSecondsRemaining = RESEND_COOLDOWN_SECONDS - diff;
                return Page();
            }
        }

        Input.Email = Input.Email.Trim();
        var user = await _userManager.FindByEmailAsync(Input.Email);

        // ✅ Always behave the same (no user enumeration)
        if (user != null)
        {
            var code = await _otp.GenerateOtpAsync(user);
            await _otp.SendOtpAsync(user, code);

            await _audit.LogAsync("ForgotPassword_OTP_Sent", user.Id, user.Email);

            StatusMessage = _env.IsDevelopment()
                ? $"DEBUG: OTP generated: {code} (development only)"
                : "An OTP has been sent to your email. Please check your inbox.";
        }
        else
        {
            StatusMessage = "If an account exists, an OTP has been sent.";
        }

        // ✅ Save state so refresh still works
        TempData["ForgotEmail"] = Input.Email;
        TempData["ForgotOtpSent"] = "1";
        TempData["ForgotOtpSentAt"] = DateTime.UtcNow.ToString("O");
        TempData.Remove("ForgotOtpVerified");
        TempData["Msg"] = StatusMessage;

        // ✅ IMPORTANT: show OTP field immediately
        OtpSent = true;
        ResendSecondsRemaining = RESEND_COOLDOWN_SECONDS;

        // Optional: clear previous errors so OTP field is clean
        ModelState.Clear();

        return Page();
    }

    public async Task<IActionResult> OnPostVerifyOtpAsync()
    {
        // Ensure OTP form stays visible on errors
        OtpSent = true;

        if (string.IsNullOrWhiteSpace(Input.Email) || string.IsNullOrWhiteSpace(Input.Otp))
        {
            StatusMessage = "Please enter the OTP.";
            TempData["Msg"] = StatusMessage;
            TempData["ForgotEmail"] = Input.Email;
            TempData["ForgotOtpSent"] = "1";
            return Page();
        }

        var user = await _userManager.FindByEmailAsync(Input.Email);
        if (user == null)
        {
            StatusMessage = "Invalid OTP session. Please try again.";
            TempData["Msg"] = StatusMessage;
            TempData["ForgotEmail"] = Input.Email;
            TempData["ForgotOtpSent"] = "1";
            return Page();
        }

        var ok = await _otp.VerifyOtpAsync(user, Input.Otp);
        if (!ok)
        {
            await _audit.LogAsync("ForgotPassword_OTP_Fail", user.Id, user.Email);
            StatusMessage = "Invalid or expired OTP. Please try again.";
            TempData["Msg"] = StatusMessage;
            TempData["ForgotEmail"] = Input.Email;
            TempData["ForgotOtpSent"] = "1";
            return Page();
        }

        await _audit.LogAsync("ForgotPassword_OTP_Verified", user.Id, user.Email);

        // ✅ mark verified
        TempData["ForgotOtpVerified"] = "1";
        TempData["ForgotEmail"] = Input.Email;
        TempData["ForgotOtpSent"] = "1";
        TempData.Keep("ForgotOtpSentAt");

        OtpVerified = true;
        StatusMessage = "OTP verified. You may reset your password now.";
        TempData["Msg"] = StatusMessage;

        return Page();
    }

    public async Task<IActionResult> OnPostResetAsync()
    {
        // Keep UI state if errors
        OtpSent = true;
        OtpVerified = true;

        var verified = TempData["ForgotOtpVerified"] as string;
        if (string.IsNullOrEmpty(verified))
        {
            StatusMessage = "Please verify OTP first.";
            TempData["Msg"] = StatusMessage;
            return Page();
        }

        if (!ModelState.IsValid)
        {
            StatusMessage = "Please fix the errors and try again.";
            TempData["Msg"] = StatusMessage;
            return Page();
        }

        var user = await _userManager.FindByEmailAsync(Input.Email);
        if (user == null)
        {
            StatusMessage = "Invalid session. Please try again.";
            TempData["Msg"] = StatusMessage;
            return Page();
        }

        var token = await _userManager.GeneratePasswordResetTokenAsync(user);
        var result = await _userManager.ResetPasswordAsync(user, token, Input.NewPassword);

        if (!result.Succeeded)
        {
            StatusMessage = string.Join(" ", result.Errors.Select(e => e.Description));
            TempData["Msg"] = StatusMessage;
            return Page();
        }

        await _audit.LogAsync("ForgotPassword_Reset_Success", user.Id, user.Email);

        // clear flow state
        TempData.Remove("ForgotEmail");
        TempData.Remove("ForgotOtpSent");
        TempData.Remove("ForgotOtpSentAt");
        TempData.Remove("ForgotOtpVerified");

        TempData["Msg"] = "Password reset successfully. Please login.";
        return RedirectToPage("/Accounts/Login");
    }
}
