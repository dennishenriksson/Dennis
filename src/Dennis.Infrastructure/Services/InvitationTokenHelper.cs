using System.Security.Cryptography;
using System.Text;

namespace Dennis.Infrastructure.Services;

/// <summary>Creates and hashes invitation tokens. Raw tokens are never persisted.</summary>
public static class InvitationTokenHelper
{
    /// <summary>Generates a cryptographically random URL-safe token.</summary>
    public static string GenerateToken()
    {
        var bytes = RandomNumberGenerator.GetBytes(32);
        return Base64UrlEncode(bytes);
    }

    /// <summary>SHA-256 hash (Base64) used for storage and lookup.</summary>
    public static string HashToken(string token)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(token));
        return Convert.ToBase64String(hash);
    }

    private static string Base64UrlEncode(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
