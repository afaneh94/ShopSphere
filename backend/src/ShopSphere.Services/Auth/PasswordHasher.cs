using Microsoft.AspNetCore.Identity;
using ShopSphere.Core.Entities;
using IPasswordHasher = ShopSphere.Core.Interfaces.Services.IPasswordHasher;

namespace ShopSphere.Services.Auth;

/// <summary>Wraps ASP.NET Core Identity's PBKDF2 hasher without pulling in the full Identity stack.</summary>
public sealed class PasswordHasher : IPasswordHasher
{
    private readonly PasswordHasher<User> _inner = new();
    private static readonly User HashSubject = new();

    public string Hash(string password) => _inner.HashPassword(HashSubject, password);

    public bool Verify(string hash, string password) =>
        _inner.VerifyHashedPassword(HashSubject, hash, password) != PasswordVerificationResult.Failed;
}
