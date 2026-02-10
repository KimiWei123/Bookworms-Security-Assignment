using Assignment_AS.Data;
using Assignment_AS.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Assignment_AS.Services;

public class PasswordHistoryService
{
 private readonly ApplicationDbContext _db;
 private readonly IPasswordHasher<ApplicationUser> _hasher;
 private readonly ILogger<PasswordHistoryService> _logger;

 public PasswordHistoryService(ApplicationDbContext db, IPasswordHasher<ApplicationUser> hasher, ILogger<PasswordHistoryService> logger)
 {
 _db = db;
 _hasher = hasher;
 _logger = logger;
 }

 // Check whether the provided plain-text password matches any of the last `historyLimit` hashed passwords
 public async Task<bool> IsReusedAsync(ApplicationUser user, string plainPassword, int historyLimit =5)
 {
 if (user == null) return false;

 // collect current password hash and recent history
 var recentHashes = new List<string>();
 if (!string.IsNullOrWhiteSpace(user.PasswordHash)) recentHashes.Add(user.PasswordHash);

 var hist = await _db.PasswordHistories
 .Where(p => p.UserId == user.Id)
 .OrderByDescending(p => p.CreatedUtc)
 .Select(p => p.HashedPassword)
 .Take(historyLimit)
 .ToListAsync();

 recentHashes.AddRange(hist);

 foreach (var hashed in recentHashes)
 {
 if (string.IsNullOrWhiteSpace(hashed)) continue;

 var result = _hasher.VerifyHashedPassword(user, hashed, plainPassword);
 if (result == PasswordVerificationResult.Success || result == PasswordVerificationResult.SuccessRehashNeeded)
 {
 _logger.LogInformation("Password reuse detected for user {UserId}", user.Id);
 return true;
 }
 }

 return false;
 }

 // Record the previous hash (if any) for a user
 public async Task RecordPreviousPasswordAsync(string userId, string previousHashedPassword)
 {
 if (string.IsNullOrWhiteSpace(previousHashedPassword)) return;
 if (string.IsNullOrWhiteSpace(userId)) return;

 var ph = new PasswordHistory
 {
 UserId = userId,
 HashedPassword = previousHashedPassword,
 CreatedUtc = DateTime.UtcNow
 };

 _db.PasswordHistories.Add(ph);
 await _db.SaveChangesAsync();
 }

 // Prune history to keep only `historyLimit` most recent entries
 public async Task PruneHistoryAsync(string userId, int historyLimit =5)
 {
 if (string.IsNullOrWhiteSpace(userId)) return;

 var toRemove = await _db.PasswordHistories
 .Where(p => p.UserId == userId)
 .OrderByDescending(p => p.CreatedUtc)
 .Skip(historyLimit)
 .ToListAsync();

 if (toRemove.Any())
 {
 _db.PasswordHistories.RemoveRange(toRemove);
 await _db.SaveChangesAsync();
 }
 }
}
