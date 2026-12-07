using System.ComponentModel.DataAnnotations;

namespace ShopSphere.Core.DTOs;

public sealed record RegisterRequest(
    [Required, EmailAddress, MaxLength(256)] string Email,
    [Required, MinLength(8), MaxLength(100)] string Password,
    [Required, MaxLength(100)] string FullName);

public sealed record LoginRequest(
    [Required, EmailAddress] string Email,
    [Required] string Password);

public sealed record UserDto(int Id, string Email, string FullName, string Role);

public sealed record AuthResponse(string Token, DateTime ExpiresAt, UserDto User);
