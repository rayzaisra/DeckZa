using System.Security.Claims;

namespace DeckZa.Api.Services;

/// <summary>
/// TASK3-008 §4b: rate limit per user, bukan per IP. Untuk request terautentikasi,
/// header <c>X-ClientId</c> (dipakai AspNetCoreRateLimit sebagai kunci client) di-set
/// <b>server-side</b> dari user_id — nilai dari klien ditimpa, bukan dipercaya.
/// Harus terpasang setelah UseAuthentication dan sebelum UseIpRateLimiting.
/// Endpoint anonim (/api/auth/*) tetap dibatasi per IP.
/// </summary>
public class ClientUserIdMiddleware
{
    private readonly RequestDelegate _next;

    public ClientUserIdMiddleware(RequestDelegate next) => _next = next;

    public async Task InvokeAsync(HttpContext context)
    {
        var userId = context.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (!string.IsNullOrWhiteSpace(userId))
        {
            context.Request.Headers["X-ClientId"] = userId;
        }
        else
        {
            // Hapus header bawaan klien agar tidak dapat memalsukan identitas limit.
            context.Request.Headers.Remove("X-ClientId");
        }

        await _next(context);
    }
}
