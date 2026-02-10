using Assignment_AS.Models;
using Assignment_AS.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using System.ComponentModel.DataAnnotations;

namespace Assignment_AS.Pages.Accounts;

public class EditProfileModel : PageModel
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IWebHostEnvironment _env;
    private readonly InputSanitizer _sanitizer;

    public EditProfileModel(UserManager<ApplicationUser> userManager, IWebHostEnvironment env, InputSanitizer sanitizer)
    {
        _userManager = userManager;
        _env = env;
        _sanitizer = sanitizer;
    }

    public string? CurrentPhotoPath { get; set; }

    public class EditProfileInput
    {
        [Required, MaxLength(50)]
        [RegularExpression(@"^[A-Za-z]+(?:[ '\-][A-Za-z]+)*$", ErrorMessage = "First name may only contain letters, spaces, hyphens or apostrophes.")]
        public string FirstName { get; set; } = "";

        [Required, MaxLength(50)]
        [RegularExpression(@"^[A-Za-z]+(?:[ '\-][A-Za-z]+)*$", ErrorMessage = "Last name may only contain letters, spaces, hyphens or apostrophes.")]
        public string LastName { get; set; } = "";

        [Required, MaxLength(20)]
        [RegularExpression(@"^\d{8,20}$", ErrorMessage = "Mobile No must be digits only (8–20 digits).")]
        public string MobileNo { get; set; } = "";

        [Required, MaxLength(200)]
        public string BillingAddress { get; set; } = "";

        // allow special chars: don't restrict, just length
        [Required, MaxLength(300)]
        public string ShippingAddress { get; set; } = "";

        // optional photo update
        public IFormFile? Photo { get; set; }
    }

    [BindProperty]
    public EditProfileInput Input { get; set; } = new();

    public async Task<IActionResult> OnGetAsync()
    {
        if (User.Identity?.IsAuthenticated != true)
            return RedirectToPage("/Accounts/Login");

        var user = await _userManager.GetUserAsync(User);
        if (user == null)
            return RedirectToPage("/Accounts/Login");

        Input.FirstName = user.FirstName;
        Input.LastName = user.LastName;
        Input.MobileNo = user.MobileNo;
        Input.BillingAddress = user.BillingAddress;
        Input.ShippingAddress = user.ShippingAddress;

        CurrentPhotoPath = user.PhotoPath;

        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (User.Identity?.IsAuthenticated != true)
            return RedirectToPage("/Accounts/Login");

        var user = await _userManager.GetUserAsync(User);
        if (user == null)
            return RedirectToPage("/Accounts/Login");

        CurrentPhotoPath = user.PhotoPath;

        if (!ModelState.IsValid)
            return Page();

        //1) Sanitize and update text fields to prevent stored XSS
        user.FirstName = _sanitizer.SanitizeForStorage(Input.FirstName).Trim();
        user.LastName = _sanitizer.SanitizeForStorage(Input.LastName).Trim();
        // Mobile is digits-only by regex; still trim
        user.MobileNo = Input.MobileNo.Trim();
        user.BillingAddress = _sanitizer.SanitizeForStorage(Input.BillingAddress).Trim();
        user.ShippingAddress = _sanitizer.SanitizeForStorage(Input.ShippingAddress).Trim();

        //2) Optional Photo update
        if (Input.Photo != null && Input.Photo.Length > 0)
        {
            var ext = Path.GetExtension(Input.Photo.FileName).ToLowerInvariant();

            if (ext != ".jpg" && ext != ".jpeg")
            {
                ModelState.AddModelError("Input.Photo", "Only .JPG files are allowed.");
                return Page();
            }

            if (Input.Photo.ContentType != "image/jpeg")
            {
                ModelState.AddModelError("Input.Photo", "Invalid file type. Upload a real JPG image.");
                return Page();
            }

            const long maxBytes = 2 * 1024 * 1024; //2MB
            if (Input.Photo.Length > maxBytes)
            {
                ModelState.AddModelError("Input.Photo", "File too large. Max 2MB.");
                return Page();
            }

            var uploadsDir = Path.Combine(_env.WebRootPath, "uploads");
            Directory.CreateDirectory(uploadsDir);

            var fileName = $"{Guid.NewGuid()}.jpg";
            var savePath = Path.Combine(uploadsDir, fileName);

            using (var fs = new FileStream(savePath, FileMode.Create))
            {
                await Input.Photo.CopyToAsync(fs);
            }

            // Optional: delete old photo (if it exists and is in uploads)
            if (!string.IsNullOrWhiteSpace(user.PhotoPath) && user.PhotoPath.StartsWith("/uploads/"))
            {
                try
                {
                    var oldFile = user.PhotoPath.Replace("/uploads/", "");
                    var oldPath = Path.Combine(uploadsDir, oldFile);
                    if (System.IO.File.Exists(oldPath))
                        System.IO.File.Delete(oldPath);
                }
                catch { /* ignore cleanup errors */ }
            }

            user.PhotoPath = "/uploads/" + fileName;
            CurrentPhotoPath = user.PhotoPath;
        }

        //3) Save
        var result = await _userManager.UpdateAsync(user);
        if (!result.Succeeded)
        {
            foreach (var e in result.Errors)
                ModelState.AddModelError(string.Empty, e.Description);

            return Page();
        }

        TempData["Msg"] = "Profile updated successfully!";
        return RedirectToPage("/Index");
    }
}
