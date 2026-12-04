using System.Security.Claims;
using System.Threading;

using DeckZa.Application.DTOs.Auth;
using DeckZa.Application.DTOs.General;
using DeckZa.Domain.Entities;

namespace DeckZa.Application.Interfaces;
public interface IAuthService
{
    Task<LoginResponseDto> LoginAsync(LoginRequestDto request);
    Task<LoginResponseDto> RefreshTokenAsync(string refreshToken);
    Task LogoutAsync(string userId, string refreshToken);
    Task<UserResponseDto?> GetUserByIdAsync(string userId);
    Task<UserResponseDto?> UpdateProfileAsync(string userId, UpdateProfileDto request);
    Task ChangeFirstLoginPasswordAsync(FirstLoginPasswordDto request);
    Task ChangePasswordAsync(string userId, ChangePasswordDto request);
    Task<BaseGeneralResponse> RegisterAsync(RegisterRequestDto request, CancellationToken cancellationToken = default);

    /// <summary>TASK3-012: sisa waktu idle sesi (additive/compatible session-time).</summary>
    Task<SessionTimeResponseDto> GetSessionTimeRemainingAsync(string userId);
}

public interface IJWTService
{
    string GenerateAccessToken(um_user_app user, IEnumerable<string> roles, string sessionId);
    string GenerateRefreshToken();
    ClaimsPrincipal? ValidateToken(string token);
    string? GetUserIdFromToken(string token);
}

public interface IPasswordHasherService
{
    string HashPassword(string password);
    bool ValidatePassword(string enteredPassword, string storedHash);
}

public interface ICurrentUserService
{
    string? UserId { get; }
    string? UserName { get; }
    string? Email { get; }
    string? IpAddress { get; }
    bool IsAuthenticated { get; }

    /// <summary>TASK3-007: hak administrator dibaca dari DB (bukan claim JWT).</summary>
    Task<bool> IsAdministratorAsync(CancellationToken cancellationToken = default);
}
