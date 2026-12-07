using ShopSphere.Core.DTOs;
using ShopSphere.Core.Entities;
using ShopSphere.Core.Enums;
using ShopSphere.Core.Exceptions;
using ShopSphere.Core.Interfaces;
using ShopSphere.Core.Interfaces.Services;
using ShopSphere.Services.Mapping;

namespace ShopSphere.Services.Auth;

public sealed class AuthService(IUnitOfWork uow, IPasswordHasher hasher, ITokenService tokens) : IAuthService
{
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
        await uow.SaveChangesAsync(ct);
        return BuildResponse(user);
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken ct = default)
    {
        var user = await uow.Users.GetByEmailAsync(NormalizeEmail(request.Email), ct);

        // Same message for unknown email and wrong password to avoid account enumeration.
        if (user is null || !hasher.Verify(user.PasswordHash, request.Password))
            throw new UnauthorizedException("Invalid email or password.");

        return BuildResponse(user);
    }

    public async Task<UserDto> GetUserAsync(int userId, CancellationToken ct = default)
    {
        var user = await uow.Users.GetByIdAsync(userId, ct) ?? throw NotFoundException.For("User", userId);
        return user.ToDto();
    }

    private AuthResponse BuildResponse(User user)
    {
        var (token, expiresAt) = tokens.CreateToken(user);
        return new AuthResponse(token, expiresAt, user.ToDto());
    }

    private static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();
}
