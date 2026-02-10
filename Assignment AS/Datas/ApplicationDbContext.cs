using Assignment_AS.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;


namespace Assignment_AS.Data;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options) { }

    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    // Added UserSessions DbSet used by SessionValidationMiddleware
    public DbSet<UserSession> UserSessions => Set<UserSession>();

    // Password history
    public DbSet<PasswordHistory> PasswordHistories => Set<PasswordHistory>();
}
