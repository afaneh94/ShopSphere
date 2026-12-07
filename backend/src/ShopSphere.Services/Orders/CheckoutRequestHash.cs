using System.Security.Cryptography;
using System.Text.Json;
using ShopSphere.Core.DTOs;

namespace ShopSphere.Services.Orders;

/// <summary>Fingerprint of a checkout payload, used to detect an Idempotency-Key reused for a different request.</summary>
public static class CheckoutRequestHash
{
    public static string Compute(CheckoutRequest request) =>
        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(request)));
}
