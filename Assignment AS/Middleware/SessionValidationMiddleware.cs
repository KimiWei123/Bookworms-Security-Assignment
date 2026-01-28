using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Assignment_AS.Data;
using Assignment_AS.Models;

namespace Assignment_AS.Middleware
{
    public class SessionValidationMiddleware
    {
        private readonly RequestDelegate _next;

        public SessionValidationMiddleware(RequestDelegate next) => _next = next;

        public async Task InvokeAsync(HttpContext httpContext, ApplicationDbContext db)
        {
            try
            {
                var user = httpContext.User;
                if (user?.Identity?.IsAuthenticated == true)
                {
                    var sid = user.FindFirst("SessionId")?.Value;
                    var userId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;

                    if (string.IsNullOrEmpty(sid) || string.IsNullOrEmpty(userId))
                    {
                        await httpContext.SignOutAsync(IdentityConstants.ApplicationScheme);
                        httpContext.Response.Redirect("/Accounts/Login");
                        return;
                    }

                    var session = await db.UserSessions
                        .FirstOrDefaultAsync(s => s.Id == sid && s.UserId == userId);

                    if (session == null || !session.IsValid || session.ExpiresUtc <= DateTime.UtcNow)
                    {
                        await httpContext.SignOutAsync(IdentityConstants.ApplicationScheme);
                        httpContext.Response.Redirect("/Accounts/Login");
                        return;
                    }

                    // update last seen and optionally extend ExpiresUtc for sliding server-side sessions
                    session.LastSeenUtc = DateTime.UtcNow;
                    // optionally extend session.ExpiresUtc = DateTime.UtcNow.AddMinutes(15);
                    db.UserSessions.Update(session);
                    await db.SaveChangesAsync();
                }
            }
            catch
            {
                // on any error, sign out to be safe
                await httpContext.SignOutAsync(IdentityConstants.ApplicationScheme);
                httpContext.Response.Redirect("/Accounts/Login");
                return;
            }

            await _next(httpContext);
        }
    }
}