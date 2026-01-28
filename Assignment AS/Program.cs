using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Assignment_AS.Data;
using Assignment_AS.Models;
using Assignment_AS.Services;

var builder = WebApplication.CreateBuilder(args);

// DB context (adjust connection string to your project)
builder.Services.AddDbContext<ApplicationDbContext>(options =>
 options.UseSqlite(builder.Configuration.GetConnectionString("DefaultConnection") ?? "Data Source=app.db"));

// Identity with strong password policy
builder.Services.AddDefaultIdentity<ApplicationUser>(options =>
{
 options.Password.RequireDigit = true;
 options.Password.RequiredLength =12;
 options.Password.RequireNonAlphanumeric = true;
 options.Password.RequireUppercase = true;
 options.Password.RequireLowercase = true;
 options.Password.RequiredUniqueChars =1;
 // lockout/user settings as needed...
})
 .AddEntityFrameworkStores<ApplicationDbContext>();

// register application services required by pages
builder.Services.AddHttpClient(); // for IHttpClientFactory usage (reCAPTCHA, etc.)
builder.Services.AddHttpContextAccessor(); // required by AuditService
builder.Services.AddScoped<CryptoService>(); // CryptoService used in Register/Index pages
builder.Services.AddScoped<AuditService>(); // Audit logging
builder.Services.AddScoped<ReCaptchaService>(); // if you have a ReCaptchaService class
builder.Services.AddScoped<EmailOtpService>(); // Email OTP service used by Login/OTP pages

builder.Services.AddRazorPages();

var app = builder.Build();

// Ensure database is created for SQLite (avoids applying SQL Server migrations at startup)
using (var scope = app.Services.CreateScope())
{
 var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
 db.Database.EnsureCreated();
}

if (!app.Environment.IsDevelopment())
{
 app.UseExceptionHandler("/Error");
 app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapRazorPages();

app.Run();
