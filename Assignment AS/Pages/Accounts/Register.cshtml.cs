using Assignment_AS.Models;
using Assignment_AS.Services;
using Assignment_AS.ViewModels;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using System.Text.Json;
using Assignment_AS.Data;
using System.Text.RegularExpressions;


namespace Assignment_AS.Pages.Accounts;

public class RegisterModel : PageModel
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly IWebHostEnvironment _env;
    private readonly CryptoService _crypto;
    private readonly AuditService _audit;
    private readonly ReCaptchaService _recaptcha;
    private readonly IConfiguration _config;
    private readonly ApplicationDbContext _db;
    private readonly InputSanitizer _sanitizer;

    public RegisterModel(
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        IWebHostEnvironment env,
        CryptoService crypto,
        AuditService audit,
        ReCaptchaService recaptcha,
        IConfiguration config,
        ApplicationDbContext db,
        InputSanitizer sanitizer)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _env = env;
        _crypto = crypto;
        _audit = audit;
        _recaptcha = recaptcha;
        _config = config;
        _db = db;
        _sanitizer = sanitizer;
    }

    [BindProperty]
    public RegisterAcc Input { get; set; } = new();

    // used in the view to render site key
    public string ReCaptchaSiteKey => _config["GoogleReCaptcha:SiteKey"] ?? "";

    // compiled regex patterns matching ViewModel
    private static readonly Regex NameRegex = new(@"^[A-Za-z]+(?:[ '\-][A-Za-z]+)*$", RegexOptions.Compiled);
    private static readonly Regex MobileRegex = new(@"^\d{8}$", RegexOptions.Compiled);
    private static readonly Regex CardRegex = new(@"^\d{16}$", RegexOptions.Compiled);

    public void OnGet() { }

    public async Task<IActionResult> OnPostAsync()
    {
        // verify captcha first (reCAPTCHA v3)
        var token = Request.Form["g-recaptcha-response"].ToString();
        var verify = await _recaptcha.VerifyTokenAsync(token);

        const double MinScore = 0.5;
        if (!verify.Success || verify.Score < MinScore || !string.Equals(verify.Action, "register", StringComparison.OrdinalIgnoreCase))
        {
            ModelState.AddModelError(string.Empty, "CAPTCHA verification failed. Please try again.");
            return Page();
        }

        // server-side model validation
        if (!ModelState.IsValid)
            return Page();

        // additional strict server-side checks (cannot be bypassed by client JS)
        if (!NameRegex.IsMatch(Input.FirstName ?? string.Empty))
        {
            ModelState.AddModelError(nameof(Input.FirstName), "First name may only contain letters, spaces, hyphens or apostrophes.");
            return Page();
        }

        if (!NameRegex.IsMatch(Input.LastName ?? string.Empty))
        {
            ModelState.AddModelError(nameof(Input.LastName), "Last name may only contain letters, spaces, hyphens or apostrophes.");
            return Page();
        }

        if (!MobileRegex.IsMatch(Input.MobileNo ?? string.Empty))
        {
            ModelState.AddModelError(nameof(Input.MobileNo), "Mobile No must be exactly8 digits.");
            return Page();
        }

        if (!CardRegex.IsMatch(Input.CreditCardNo ?? string.Empty))
        {
            ModelState.AddModelError(nameof(Input.CreditCardNo), "Credit Card must be16 digits.");
            return Page();
        }

        //1) duplicate email (friendly)
        if (await _userManager.FindByEmailAsync(Input.Email) != null)
        {
            ModelState.AddModelError(string.Empty, "Email already exists. Please use another email.");
            return Page();
        }

        // Photo must be present
        if (Input.Photo == null)
        {
            ModelState.AddModelError("Input.Photo", "Please upload a JPG photo.");
            return Page();
        }

        //2) JPG validation (extension + content type + magic bytes + size)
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

        if (!_sanitizer.IsLikelyJpeg(Input.Photo))
        {
            ModelState.AddModelError("Input.Photo", "File content does not appear to be a valid JPG image.");
            return Page();
        }

        const long maxBytes = 2 * 1024 * 1024; // 2MB
        if (Input.Photo.Length > maxBytes)
        {
            ModelState.AddModelError("Input.Photo", "File too large. Max 2MB.");
            return Page();
        }

        // sanitize addresses and names before storage
        Input.BillingAddress = _sanitizer.SanitizeForStorage(Input.BillingAddress);
        Input.ShippingAddress = _sanitizer.SanitizeForStorage(Input.ShippingAddress);
        Input.FirstName = _sanitizer.SanitizeForStorage(Input.FirstName);
        Input.LastName = _sanitizer.SanitizeForStorage(Input.LastName);

        //3) Save photo to wwwroot/uploads
        var uploadsDir = Path.Combine(_env.WebRootPath, "uploads");
        Directory.CreateDirectory(uploadsDir);

        var fileName = $"{Guid.NewGuid()}.jpg";
        var savePath = Path.Combine(uploadsDir, fileName);

        using (var fs = new FileStream(savePath, FileMode.Create))
        {
            await Input.Photo.CopyToAsync(fs);
        }

        //4) Create user + encrypt CC
        var user = new ApplicationUser
        {
            UserName = Input.Email,
            Email = Input.Email,
            FirstName = Input.FirstName,
            LastName = Input.LastName,
            MobileNo = Input.MobileNo,
            BillingAddress = Input.BillingAddress,
            ShippingAddress = Input.ShippingAddress,
            CreditCardEncrypted = _crypto.Encrypt(Input.CreditCardNo),
            PhotoPath = "/uploads/" + fileName
        };

        var result = await _userManager.CreateAsync(user, Input.Password);

        if (!result.Succeeded)
        {
            foreach (var e in result.Errors)
                ModelState.AddModelError(string.Empty, e.Description);

            // cleanup photo if user create fails
            System.IO.File.Delete(savePath);

            return Page();
        }

        // save initial password history
        if (!string.IsNullOrWhiteSpace(user.PasswordHash))
        {
            _db.PasswordHistories.Add(new Models.PasswordHistory
            {
                UserId = user.Id,
                HashedPassword = user.PasswordHash,
                CreatedUtc = DateTime.UtcNow
            });
            await _db.SaveChangesAsync();
        }

        await _userManager.AddToRoleAsync(user, "Member");
        await _audit.LogAsync("Register", user.Id, user.Email);

        TempData["Msg"] = "Registration successful. Please login to continue.";
        return RedirectToPage("/Accounts/Login");
    }
}
