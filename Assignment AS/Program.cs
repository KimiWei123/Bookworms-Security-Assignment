using Assignment_AS.Data;
using Assignment_AS.Models;
using Assignment_AS.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

//1) Razor Pages
builder.Services.AddRazorPages();

// HttpClient (for reCAPTCHA)
builder.Services.AddHttpClient();

// ReCaptcha service
builder.Services.AddScoped<ReCaptchaService>();
// Input sanitizer
builder.Services.AddSingleton<InputSanitizer>();

//2) DbContext
builder.Services.AddDbContext<ApplicationDbContext>(options =>
 options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

//3) Services
builder.Services.AddDataProtection();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<CryptoService>();
builder.Services.AddScoped<AuditService>();
builder.Services.AddScoped<EmailOtpService>();
builder.Services.AddScoped<PasswordHistoryService>();

// ✅ TempData cookie must be configured BEFORE builder.Build()
builder.Services.Configure<CookieTempDataProviderOptions>(o =>
{
 o.Cookie.SecurePolicy = CookieSecurePolicy.Always;
 o.Cookie.SameSite = SameSiteMode.Lax;
 o.Cookie.HttpOnly = true;
});

//4) Identity
builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
{
 options.User.RequireUniqueEmail = true;

 options.Password.RequiredLength =12;
 options.Password.RequireLowercase = true;
 options.Password.RequireUppercase = true;
 options.Password.RequireDigit = true;
 options.Password.RequireNonAlphanumeric = true;

 options.Lockout.MaxFailedAccessAttempts =3;
 options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
})
.AddEntityFrameworkStores<ApplicationDbContext>()
.AddDefaultTokenProviders();

//5) App cookie
builder.Services.ConfigureApplicationCookie(options =>
{
 options.LoginPath = "/Accounts/Login";
 options.AccessDeniedPath = "/Error/AccessDenied";
 options.ExpireTimeSpan = TimeSpan.FromMinutes(15);
 options.SlidingExpiration = true;

 options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
 options.Cookie.SameSite = SameSiteMode.Lax;
 options.Cookie.HttpOnly = true;
});

// ✅ Antiforgery cookie secure policy
builder.Services.AddAntiforgery(o =>
{
 o.Cookie.SecurePolicy = CookieSecurePolicy.Always;
 o.Cookie.SameSite = SameSiteMode.Lax;
 o.Cookie.HttpOnly = true;
});

//6) OTP lifespan
builder.Services.Configure<DataProtectionTokenProviderOptions>(options =>
{
 options.TokenLifespan = TimeSpan.FromMinutes(5);
});

var app = builder.Build();

// Seed Roles + Admin
using (var scope = app.Services.CreateScope())
{
 var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
 var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

 string[] roles = { "Admin", "Member" };
 foreach (var role in roles)
 {
 if (!await roleManager.RoleExistsAsync(role))
 await roleManager.CreateAsync(new IdentityRole(role));
 }

 var adminEmail = "admin@bookworms.com";
 var admin = await userManager.FindByEmailAsync(adminEmail);

 if (admin == null)
 {
 admin = new ApplicationUser
 {
 UserName = adminEmail,
 Email = adminEmail,
 FirstName = "System",
 LastName = "Admin",
 MobileNo = "00000000",
 BillingAddress = "N/A",
 ShippingAddress = "N/A",
 CreditCardEncrypted = "",
 PhotoPath = ""
 };

 await userManager.CreateAsync(admin, "Admin@1234567!");
 }

 if (!await userManager.IsInRoleAsync(admin, "Admin"))
 await userManager.AddToRoleAsync(admin, "Admin");
}

// pipeline
if (!app.Environment.IsDevelopment())
{
 // Production: use generic exception handler and HSTS
 app.UseExceptionHandler("/Error/ServerError");
 app.UseHsts();
}
else
{
 // Development: show detailed errors
 app.UseDeveloperExceptionPage();
}

// Status code pages mapping for404 and403
app.UseStatusCodePagesWithReExecute("/Error/NotFound", "?code={0}");

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

app.UseAuthentication();

// Session validation middleware checks server-side sessions
app.UseMiddleware<Assignment_AS.Middleware.SessionValidationMiddleware>();

app.UseAuthorization();

app.MapRazorPages();

app.Run();
