using Assignment_AS.Models;
using Assignment_AS.Services;
using Assignment_AS.ViewModels;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Assignment_AS.Data;

namespace Assignment_AS.Pages.Accounts;

public class ResetPasswordModel : PageModel
{
 private readonly UserManager<ApplicationUser> _userManager;
 private readonly ApplicationDbContext _db;
 private readonly AuditService _audit;
 private readonly PasswordHistoryService _pwdHistory;

 public ResetPasswordModel(UserManager<ApplicationUser> userManager, ApplicationDbContext db, AuditService audit, PasswordHistoryService pwdHistory)
 {
 _userManager = userManager;
 _db = db;
 _audit = audit;
 _pwdHistory = pwdHistory;
 }

 [BindProperty]
 public ResetPasswordViewModel Input { get; set; } = new();

 public void OnGet(string email, string token)
 {
 Input.Email = email;
 Input.Token = token;
 }

 public async Task<IActionResult> OnPostAsync()
 {
 if (!ModelState.IsValid) return Page();

 var user = await _userManager.FindByEmailAsync(Input.Email);
 if (user == null)
 {
 TempData["Msg"] = "Password reset completed.";
 return RedirectToPage();
 }

 // check password reuse
 if (await _pwdHistory.IsReusedAsync(user, Input.NewPassword))
 {
 ModelState.AddModelError(string.Empty, "This password was used recently. Please choose a different password.");
 return Page();
 }

 var result = await _userManager.ResetPasswordAsync(user, Input.Token!, Input.NewPassword);
 if (!result.Succeeded)
 {
 foreach (var e in result.Errors) ModelState.AddModelError(string.Empty, e.Description);
 return Page();
 }

 // store previous password hash in history
 if (!string.IsNullOrWhiteSpace(user.PasswordHash))
 {
 await _pwdHistory.RecordPreviousPasswordAsync(user.Id, user.PasswordHash);
 await _pwdHistory.PruneHistoryAsync(user.Id);
 }

 await _audit.LogAsync("Password_Reset_Completed", user.Id, user.Email);
 TempData["Msg"] = "Password has been reset. You can now login.";
 return RedirectToPage("/Accounts/Login");
 }
}
