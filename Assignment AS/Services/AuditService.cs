using Assignment_AS.Data;
using Assignment_AS.Models;

namespace Assignment_AS.Services;

public class AuditService
{
    private readonly ApplicationDbContext _db;
    private readonly IHttpContextAccessor _http;

    public AuditService(ApplicationDbContext db, IHttpContextAccessor http)
    {
        _db = db;
        _http = http;
    }

    public async Task LogAsync(string action, string? userId, string? email)
    {
        var ctx = _http.HttpContext;

        _db.AuditLogs.Add(new AuditLog
        {
            Action = action,
            UserId = userId,
            Email = email,
            Ip = ctx?.Connection.RemoteIpAddress?.ToString(),
            UserAgent = ctx?.Request.Headers.UserAgent.ToString(),
            TimeUtc = DateTime.UtcNow
        });

        await _db.SaveChangesAsync();
    }
}
