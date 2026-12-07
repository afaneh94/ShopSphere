using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ShopSphere.Core.DTOs;
using ShopSphere.Core.Entities;
using ShopSphere.Core.Enums;
using ShopSphere.Core.Exceptions;
using ShopSphere.Core.Interfaces;
using ShopSphere.Core.Interfaces.Services;
using ShopSphere.Services.Mapping;

namespace ShopSphere.Services.Auth;

public sealed class AuthService(
    IUnitOfWork uow,
    IPasswordHasher hasher,
    ITokenService tokens,
    IOptions<JwtSettings> jwtOptions,
    TimeProvider clock,
    ILogger<AuthService> logger) : IAuthService
{
    private const string InvalidRefreshToken = "The refresh token is invalid or has expired. Please sign in again.";

    public async Task<AuthResponse> RegisterAsync(RegisterRequest request, CancellationToken ct = default)
    {
        var email = NormalizeEmail(request.Email);
        if (await uow.Users.AnyAsync(u => u.Email == email, ct))
            throw new ConflictException("An account with this email already exists.");

        var user = new User
        {
            Email = email,
            FullName = request.FullName.Trim(),
            PasswordHash = hasher.Hash(request.Password),
            Role = UserRole.Customer // self-registration never grants Admin
        };

        await uow.Users.AddAsync(user, ct);
        await uow.SaveChangesAsync(ct); // the access token's "sub" needs the generated user id

        var response = await IssueAsync(user, familyId: Guid.NewGuid(), ct);
        await uow.SaveChangesAsync(ct);
        return response;
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken ct = default)
    {
        var user = await uow.Users.GetByEmailAsync(NormalizeEmail(request.Email), ct);

        // Same message for unknown email and wrong password to avoid account enumeration.
        if (user is null || !hasher.Verify(user.PasswordHash, request.Password))
            throw new UnauthorizedException("Invalid email or password.");

        var response = await IssueAsync(user, familyId: Guid.NewGuid(), ct);
        await uow.SaveChangesAsync(ct);
        return response;
    }

    public async Task<UserDto> GetUserAsync(int userId, CancellationToken ct = default)
    {
        var user = await uow.Users.GetByIdAsync(userId, ct) ?? throw NotFoundException.For("User", userId);
        return user.ToDto();
    }

    /// <summary>
    /// Refresh token rotation with reuse detection (OAuth 2.0 Security BCP). A token can be used exactly once.
    /// Seeing a token that was already rotated means two parties hold it, one of them presumably an attacker,
    /// so the whole family is revoked and both have to sign in again.
    /// </summary>
    public async Task<AuthResponse> RefreshAsync(string refreshToken, CancellationToken ct = default)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var stored = await uow.RefreshTokens.GetByHashAsync(RefreshTokenGenerator.Hash(refreshToken), ct)
                     ?? throw new UnauthorizedException(InvalidRefreshToken);

        if (stored.RevokedAt is not null)
        {
            await RevokeFamilyOnReuseAsync(stored, now, ct);
            throw new UnauthorizedException(InvalidRefreshToken);
        }

        if (stored.IsExpired(now))
            throw new UnauthorizedException(InvalidRefreshToken);

        var user = await uow.Users.GetByIdAsync(stored.UserId, ct) ?? throw new UnauthorizedException(InvalidRefreshToken);

        await using var transaction = await uow.BeginTransactionAsync(ct);
        var (newToken, newHash) = RefreshTokenGenerator.Create();

        // Conditional revoke: if a concurrent request rotated the same token first, this one lost the race
        // and is handled exactly like a replay.
        if (!await uow.RefreshTokens.TryRevokeAsync(stored.Id, now, RefreshTokenRevocation.Rotated, newHash, ct))
        {
            await transaction.RollbackAsync(ct);
            await RevokeFamilyOnReuseAsync(stored, now, ct);
            throw new UnauthorizedException(InvalidRefreshToken);
        }

        var response = await IssueAsync(user, stored.FamilyId, ct, (newToken, newHash));
        await uow.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return response;
    }

    public async Task LogoutAsync(string refreshToken, CancellationToken ct = default)
    {
        var stored = await uow.RefreshTokens.GetByHashAsync(RefreshTokenGenerator.Hash(refreshToken), ct);
        if (stored is null) return; // idempotent: nothing to revoke, and no hint whether the token ever existed

        await uow.RefreshTokens.RevokeFamilyAsync(stored.FamilyId, clock.GetUtcNow().UtcDateTime, RefreshTokenRevocation.Logout, ct);
    }

    private async Task RevokeFamilyOnReuseAsync(RefreshToken stored, DateTime now, CancellationToken ct)
    {
        var revoked = await uow.RefreshTokens.RevokeFamilyAsync(stored.FamilyId, now, RefreshTokenRevocation.ReuseDetected, ct);
        logger.LogWarning(
            "Refresh token reuse detected for user {UserId}; revoked {Count} active token(s) in family {FamilyId}",
            stored.UserId, revoked, stored.FamilyId);
    }

    /// <summary>Creates an access token and a new refresh token in <paramref name="familyId"/> (persisted by the caller's SaveChanges).</summary>
    private async Task<AuthResponse> IssueAsync(User user, Guid familyId, CancellationToken ct, (string Token, string Hash)? refresh = null)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var (token, hash) = refresh ?? RefreshTokenGenerator.Create();
        var refreshEntity = new RefreshToken
        {
            User = user,
            TokenHash = hash,
            FamilyId = familyId,
            CreatedAt = now,
            ExpiresAt = now.AddDays(jwtOptions.Value.RefreshTokenDays)
        };
        await uow.RefreshTokens.AddAsync(refreshEntity, ct);

        var (accessToken, accessExpiresAt) = tokens.CreateToken(user);
        return new AuthResponse(accessToken, accessExpiresAt, token, refreshEntity.ExpiresAt, user.ToDto());
    }

    private static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();
}
