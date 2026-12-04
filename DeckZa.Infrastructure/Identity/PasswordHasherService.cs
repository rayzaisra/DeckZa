using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using DeckZa.Application.Interfaces;
using DeckZa.Domain.Entities;
using DeckZa.Domain.Enums;
using DeckZa.Infrastructure.Data;

namespace DeckZa.Infrastructure.Identity;

public class PasswordHasherService : IPasswordHasherService
{
    private readonly PasswordHasher<um_user_app> _hasher = new();

    public string HashPassword(string password)
        => _hasher.HashPassword(new um_user_app(), password);

    public bool ValidatePassword(string enteredPassword, string storedHash)
    {
        if (string.IsNullOrEmpty(enteredPassword) || string.IsNullOrEmpty(storedHash))
        {
            return false;
        }

        var result = _hasher.VerifyHashedPassword(new um_user_app(), storedHash, enteredPassword);
        return result is PasswordVerificationResult.Success or PasswordVerificationResult.SuccessRehashNeeded;
    }
}

public class CurrentUserService : ICurrentUserService
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    // TASK3-010-fix: DeckZaDbContext juga meng-inject ICurrentUserService (audit actor).
    // Meng-inject DbContext langsung di sini menciptakan siklus dependensi
    // DbContext -> ICurrentUserService -> DbContext yang gagal saat builder.Build().
    // Siklus diputus dengan membuat scope baru saat query hak admin.
    private readonly IServiceScopeFactory _scopeFactory;
    private bool? _isAdministrator;

    public CurrentUserService(IHttpContextAccessor httpContextAccessor, IServiceScopeFactory scopeFactory)
    {
        _httpContextAccessor = httpContextAccessor;
        _scopeFactory = scopeFactory;
    }
    public string? UserId => _httpContextAccessor.HttpContext?.User?.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
    public string? UserName => _httpContextAccessor.HttpContext?.User?.Identity?.Name;
    public string? Email => _httpContextAccessor.HttpContext?.User?.FindFirst(System.Security.Claims.ClaimTypes.Email)?.Value;
    public bool IsAuthenticated => _httpContextAccessor.HttpContext?.User?.Identity?.IsAuthenticated ?? false;

    /// <summary>
    /// TASK3-007: hak administrator dibaca dari DB setiap pemanggilan (bukan dari
    /// claim JWT) agar pencabutan grup 00 langsung berlaku. Hasil di-memo per request.
    /// </summary>
    public async Task<bool> IsAdministratorAsync(CancellationToken cancellationToken = default)
    {
        if (_isAdministrator.HasValue)
        {
            return _isAdministrator.Value;
        }

        var userId = UserId;
        if (string.IsNullOrWhiteSpace(userId))
        {
            _isAdministrator = false;
            return false;
        }

        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DeckZaDbContext>();
        var groupId = await db.um_user_group
            .AsNoTracking()
            .Where(e => e.user_id == userId && e.isActive == true && e.isDeleted == false)
            .Select(e => e.group_id)
            .FirstOrDefaultAsync(cancellationToken);
        _isAdministrator = string.Equals(groupId, Const.DEFAULT_GROUP_ID_ADMINISTRATOR_CODE, StringComparison.Ordinal);
        return _isAdministrator.Value;
    }
    public string? IpAddress
    {
        get
        {
            var context = _httpContextAccessor.HttpContext;
            if (context == null) return null;

            var forwarded = context.Request.Headers["X-Forwarded-For"].FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(forwarded))
            {
                return forwarded.Split(',').First().Trim();
            }

            return context.Connection.RemoteIpAddress?.ToString();
        }
    }
}
