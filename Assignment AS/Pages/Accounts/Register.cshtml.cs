using Assignment_AS.Models;
using Assignment_AS.Services;
using Assignment_AS.ViewModels;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using System.Text.Json;


namespace Assignment_AS.Pages.Accounts;

public class RegisterModel : PageModel
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly IWebHostEnvironment _env;
    private readonly CryptoService _crypto;
    private readonly AuditService _audit;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _config;

    public RegisterModel(
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        IWebHostEnvironment env,
        CryptoService crypto,
        AuditService audit,
        IHttpClientFactory httpClientFactory,
        IConfiguration config)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _env = env;
        _crypto = crypto;
        _audit = audit;
        _httpClientFactory = httpClientFactory;
        _config = config;
    }

    [BindProperty]
    public RegisterAcc Input { get; set; } = new();

    // used in the view to render site key
    public string ReCaptchaSiteKey => _config["GoogleReCaptcha:SiteKey"] ?? "";

    // helper response model
    private class RecaptchaResponse
    {
        public bool Success { get; set; }
        public string[]? ErrorCodes { get; set; }
    }

    private async Task<bool> VerifyRecaptchaAsync(string token)
    {
        var secret = _config["GoogleReCaptcha:SecretKey"];
        if (string.IsNullOrWhiteSpace(secret) || string.IsNullOrWhiteSpace(token))
            return false;

        var client = _httpClientFactory.CreateClient();
        var content = new FormUrlEncodedContent(new[]
        {
            new KeyValuePair<string,string>("secret", secret),
            new KeyValuePair<string,string>("response", token)
        });

        var res = await client.PostAsync("https://www.google.com/recaptcha/api/siteverify", content);
        if (!res.IsSuccessStatusCode) return false;

        var json = await res.Content.ReadAsStringAsync();
        var obj = JsonSerializer.Deserialize<RecaptchaResponse>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        return obj?.Success ?? false;
    }

    public void OnGet() { }

    public async Task<IActionResult> OnPostAsync()
    {
        // First validate model binding so we don't dereference nulls (e.g. Input.Photo)
        if (!ModelState.IsValid) return Page();

        // verify captcha after basic validation
        var token = Request.Form["g-recaptcha-response"].ToString();
        if (!await VerifyRecaptchaAsync(token))
        {
            ModelState.AddModelError(string.Empty, "CAPTCHA verification failed. Please try again.");
            return Page();
        }

        // 1) duplicate email (friendly)
        if (await _userManager.FindByEmailAsync(Input.Email) != null)
        {
            ModelState.AddModelError(string.Empty, "Email already exists. Please use another email.");
            return Page();
        }

        // Ensure photo provided
        if (Input.Photo == null || Input.Photo.Length == 0)
        {
            ModelState.AddModelError("Input.Photo", "Photo is required.");
            return Page();
        }

        // 2) JPG validation
        var ext = Path.GetExtension(Input.Photo.FileName ?? "").ToLowerInvariant();
        if (ext != ".jpg" && ext != ".jpeg")
        {
            ModelState.AddModelError("Input.Photo", "Only .JPG files are allowed.");
            return Page();
        }
        if (!string.Equals(Input.Photo.ContentType, "image/jpeg", StringComparison.OrdinalIgnoreCase))
        {
            ModelState.AddModelError("Input.Photo", "Invalid file type. Upload a real JPG image.");
            return Page();
        }

        const long maxBytes = 2 * 1024 * 1024; // 2MB
        if (Input.Photo.Length > maxBytes)
        {
            ModelState.AddModelError("Input.Photo", "File too large. Max 2MB.");
            return Page();
        }

        // 3) Save photo to wwwroot/uploads
        var webRoot = _env.WebRootPath ?? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");
        var uploadsDir = Path.Combine(webRoot, "uploads");
        Directory.CreateDirectory(uploadsDir);

        var fileName = $"{Guid.NewGuid()}.jpg";
        var savePath = Path.Combine(uploadsDir, fileName);

        try
        {
            using (var fs = new FileStream(savePath, FileMode.Create))
            {
                await Input.Photo.CopyToAsync(fs);
            }
        }
        catch
        {
            // if saving file fails, return friendly message
            ModelState.AddModelError("Input.Photo", "Failed to save uploaded file. Try again.");
            return Page();
        }

        // 4) Create user + encrypt CC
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
            try { System.IO.File.Delete(savePath); } catch { /* ignore cleanup errors */ }

            return Page();
        }

        // add to role, but do not fail the whole flow if role assignment fails
        var roleResult = await _userManager.AddToRoleAsync(user, "Member");
        if (!roleResult.Succeeded)
        {
            // log audit about role failure if needed; but continue
            await _audit.LogAsync("Register:RoleAssignFailed", user.Id, user.Email);
        }
        else
        {
            await _audit.LogAsync("Register", user.Id, user.Email);
        }

        TempData["Msg"] = "Registration successful. Please login to continue.";
        return RedirectToPage("/Accounts/Login");
    }
}
