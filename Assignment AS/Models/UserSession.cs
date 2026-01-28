using System;

namespace Assignment_AS.Models;

public class UserSession
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string UserId { get; set; } = "";
    public string? UserAgent { get; set; }
    public string? IpAddress { get; set; }
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
    public DateTime ExpiresUtc { get; set; }
    public bool IsValid { get; set; } = true;
    public DateTime? LastSeenUtc { get; set; }
}