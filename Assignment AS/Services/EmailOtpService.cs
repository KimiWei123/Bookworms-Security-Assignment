using Assignment_AS.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using System.Net;
using System.Net.Mail;

namespace Assignment_AS.Services;

public class EmailOtpService
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IConfiguration _config;

    public EmailOtpService(UserManager<ApplicationUser> userManager, IConfiguration config)
    {
        _userManager = userManager;
        _config = config;
    }

    public async Task<string> GenerateOtpAsync(ApplicationUser user)
    {
        // Ensure user has email
        if (string.IsNullOrWhiteSpace(user.Email))
            throw new InvalidOperationException("User email is required for OTP.");

        // Turning on 2FA just for OTP: OK for assignment, but be aware it affects account state.
        if (!user.TwoFactorEnabled)
        {
            user.TwoFactorEnabled = true;
            await _userManager.UpdateAsync(user);
        }

        // Email provider token (often 6 digits if EmailSender is configured)
        return await _userManager.GenerateTwoFactorTokenAsync(user, TokenOptions.DefaultEmailProvider);
    }

    public async Task SendOtpAsync(ApplicationUser user, string otp)
    {
        var host = _config["Smtp:Host"];
        var portStr = _config["Smtp:Port"];
        var smtpUser = _config["Smtp:User"];
        var pass = _config["Smtp:Pass"];
        var from = _config["Smtp:From"];

        var displayName = $"{user.FirstName} {user.LastName}".Trim();
        if (string.IsNullOrWhiteSpace(displayName))
            displayName = user.Email ?? "User";

        // Fallback (demo-safe)
        if (string.IsNullOrWhiteSpace(host) ||
            string.IsNullOrWhiteSpace(portStr) ||
            string.IsNullOrWhiteSpace(smtpUser) ||
            string.IsNullOrWhiteSpace(pass) ||
            string.IsNullOrWhiteSpace(from) ||
            !int.TryParse(portStr, out var port))
        {
            Console.WriteLine($"[OTP DEMO] Hello {displayName}, OTP: {otp}");
            return;
        }

        try
        {
            using var smtp = new SmtpClient(host, port)
            {
                EnableSsl = true,
                UseDefaultCredentials = false,
                Credentials = new NetworkCredential(smtpUser, pass)
            };

            using var msg = new MailMessage(from, user.Email!)
            {
                Subject = "Your OTP Code",
                Body = $"""
Hello {displayName},

Your One-Time Password (OTP) is:

{otp}

This OTP is valid for 5 minutes.

Regards,
Bookworms Security Team
"""
            };

            await smtp.SendMailAsync(msg);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[SMTP FAILED] {ex.Message}");
            Console.WriteLine($"[OTP DEMO FALLBACK] Hello {displayName}, OTP: {otp}");
        }
    }

    public async Task<bool> VerifyOtpAsync(ApplicationUser user, string otp)
    {
        return await _userManager.VerifyTwoFactorTokenAsync(
            user, TokenOptions.DefaultEmailProvider, otp);
    }
}
