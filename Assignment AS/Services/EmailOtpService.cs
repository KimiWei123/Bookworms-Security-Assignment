using Assignment_AS.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using System.Net;
using System.Net.Mail;

namespace Assignment_AS.Services;

public class EmailOtpService
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IConfiguration _config;
    private readonly ILogger<EmailOtpService> _logger;

    public EmailOtpService(
        UserManager<ApplicationUser> userManager,
        IConfiguration config,
        ILogger<EmailOtpService> logger)
    {
        _userManager = userManager;
        _config = config;
        _logger = logger;
    }

    public async Task<string> GenerateOtpAsync(ApplicationUser user)
    {
        user.TwoFactorEnabled = true;
        await _userManager.UpdateAsync(user);

        return await _userManager.GenerateTwoFactorTokenAsync(
            user, TokenOptions.DefaultEmailProvider);
    }

    public async Task SendOtpAsync(ApplicationUser user, string otp)
    {
        // Always log OTP to debug output while troubleshooting. Remove in production.
        _logger.LogInformation("[OTP DEBUG] To={Email} OTP={Otp}", user.Email, otp);

        var host = _config["Smtp:Host"];
        var portStr = _config["Smtp:Port"];
        var smtpUser = _config["Smtp:User"];
        var pass = _config["Smtp:Pass"];
        var from = _config["Smtp:From"];

        var displayName = $"{user.FirstName} {user.LastName}".Trim();
        if (string.IsNullOrWhiteSpace(displayName))
            displayName = user.Email!;

        // If SMTP not configured, show demo fallback
        if (string.IsNullOrWhiteSpace(host) ||
            string.IsNullOrWhiteSpace(portStr) ||
            string.IsNullOrWhiteSpace(smtpUser) ||
            string.IsNullOrWhiteSpace(pass) ||
            string.IsNullOrWhiteSpace(from))
        {
            _logger.LogWarning("[OTP DEMO] Missing SMTP config — OTP for {Email}: {Otp}", user.Email, otp);
            return;
        }

        try
        {
            int port = int.Parse(portStr);

            using var smtp = new SmtpClient(host, port)
            {
                EnableSsl = true,
                UseDefaultCredentials = false,
                Credentials = new NetworkCredential(smtpUser, pass)
            };

            using var msg = new MailMessage(from, user.Email!)
            {
                Subject = "Your OTP Code",
                Body = $@"
Hello {displayName},

Your One-Time Password (OTP) is:

{otp}

This OTP is valid for 5 minutes.

Regards,
Bookworms Security Team
"
            };

            await smtp.SendMailAsync(msg);

            _logger.LogInformation("[OTP SENT] To={Email}", user.Email);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[SMTP FAILED] Sending OTP to {Email} failed: {Message}", user.Email, ex.Message);
            _logger.LogWarning("[OTP DEMO FALLBACK] Hello {DisplayName}, OTP: {Otp}", displayName, otp);
        }
    }

    public async Task<bool> VerifyOtpAsync(ApplicationUser user, string otp)
    {
        return await _userManager.VerifyTwoFactorTokenAsync(
            user, TokenOptions.DefaultEmailProvider, otp);
    }
}
