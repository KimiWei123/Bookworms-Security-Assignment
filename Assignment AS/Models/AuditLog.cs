using System;
using System.ComponentModel.DataAnnotations;

namespace Assignment_AS.Models;

public class AuditLog
{
    public int Id { get; set; }

    public string? UserId { get; set; }

    [MaxLength(256)]
    public string? Email { get; set; }

    [Required, MaxLength(40)]
    public string Action { get; set; } = "";

    public DateTime TimeUtc { get; set; } = DateTime.UtcNow;

    [MaxLength(50)]
    public string? Ip { get; set; }

    [MaxLength(300)]
    public string? UserAgent { get; set; }
}
