using Assignment_AS.Models;
using Assignment_AS.ViewModels;
using Assignment_AS.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Assignment_AS.Data;

namespace Assignment_AS.Pages.Accounts;

public class ChangePasswordModel : PageModel
{
 private readonly UserManager<ApplicationUser> _userManager;
 private readonly EmailOtpService _emailOtp;
 private readonly AuditService _audit;
 private readonly ApplicationDbContext _db;
 private readonly PasswordHistoryService _pwdHistory;

 public ChangePasswordModel(UserManager<ApplicationUser> userManager,
 EmailOtpService emailOtp,
 AuditService audit,
 ApplicationDbContext db,
 PasswordHistoryService pwdHistory)
 {
 _userManager = userManager;
 _emailOtp = emailOtp;
 _audit = audit;
 _db = db;
 _pwdHistory = pwdHistory;
 }

 [BindProperty]
 public ChangePasswordViewModel Input { get; set; } = new();

 // Indicates whether OTP was sent; stored in TempData
 public bool OtpSent => TempData["ChangePwdOtpSent"] != null;

 public void OnGet()
 {
 }

 // Handler to send OTP to provided email
 public async Task<IActionResult> OnPostSendOtpAsync()
 {
 if (string.IsNullOrWhiteSpace(Input.Email) || !ModelState.IsValid)
 {
 ModelState.AddModelError(string.Empty, "Please provide a valid email.");
 return Page();
 }

 var user = await _userManager.FindByEmailAsync(Input.Email);
 if (user == null)
 {
 // Do not reveal user existence
 TempData["Msg"] = "If an account exists, an OTP has been sent to the email.";
 return RedirectToPage();
 }

 var otp = await _emailOtp.GenerateOtpAsync(user);
 await _emailOtp.SendOtpAsync(user, otp);

 TempData["ChangePwdEmail"] = Input.Email;
 TempData["ChangePwdOtpSent"] = "1";
 TempData["ChangePwdOtpSentAt"] = DateTime.UtcNow.ToString("O");

 await _audit.LogAsync("ChangePassword_OTP_Sent", user.Id, user.Email);

 TempData["Msg"] = "OTP sent. Please check your email.";
 return RedirectToPage();
 }

 // Handler to verify OTP and reset password
 public async Task<IActionResult> OnPostChangeAsync()
 {
 // Recover email from TempData if not posted
 var email = Input.Email;
 if (string.IsNullOrWhiteSpace(email) && TempData["ChangePwdEmail"] != null)
 email = TempData["ChangePwdEmail"]!.ToString();

 if (string.IsNullOrWhiteSpace(email))
 {
 ModelState.AddModelError(string.Empty, "Email is required.");
 return Page();
 }

 if (!ModelState.IsValid)
 return Page();

 var user = await _userManager.FindByEmailAsync(email);
 if (user == null)
 {
 ModelState.AddModelError(string.Empty, "Invalid OTP session. Please request a new OTP.");
 return Page();
 }

 // verify OTP
 var valid = await _emailOtp.VerifyOtpAsync(user, Input.Otp);
 if (!valid)
 {
 ModelState.AddModelError(string.Empty, "Invalid or expired OTP.");
 return Page();
 }

 // check for password reuse
 if (await _pwdHistory.IsReusedAsync(user, Input.NewPassword))
 {
 ModelState.AddModelError(string.Empty, "This password was used recently. Please choose a different password.");
 return Page();
 }

 // generate password reset token and reset password
 var token = await _userManager.GeneratePasswordResetTokenAsync(user);
 var res = await _userManager.ResetPasswordAsync(user, token, Input.NewPassword);
 if (!res.Succeeded)
 {
 foreach (var e in res.Errors)
 ModelState.AddModelError(string.Empty, e.Description);
 return Page();
 }

 // save password history (previous hash)
 if (!string.IsNullOrWhiteSpace(user.PasswordHash))
 {
 await _pwdHistory.RecordPreviousPasswordAsync(user.Id, user.PasswordHash);
 await _pwdHistory.PruneHistoryAsync(user.Id);
 }

 await _audit.LogAsync("Password_Changed_By_OTP", user.Id, user.Email);

 // clear TempData
 TempData.Remove("ChangePwdEmail");
 TempData.Remove("ChangePwdOtpSent");
 TempData.Remove("ChangePwdOtpSentAt");

 TempData["Msg"] = "Password changed successfully. Please login with your new password.";
 return RedirectToPage("/Accounts/Login");
 }
}
