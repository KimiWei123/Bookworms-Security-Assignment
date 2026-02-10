using System;

namespace Assignment_AS.Models;

public class PasswordHistory
{
 public int Id { get; set; }
 public string UserId { get; set; } = "";
 public string HashedPassword { get; set; } = "";
 public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
}
