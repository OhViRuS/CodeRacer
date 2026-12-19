using System.Security.Cryptography;
using System.Text;
using CodeRacer.Server.Interfaces;
using Microsoft.AspNetCore.WebUtilities;

namespace CodeRacer.Server.Services;

/// <summary>
/// Tokens are 32 random bytes (256 bits) from the operating system's secure random generator,
/// written in URL-safe base64. Because they are this long and random, a fast hash is enough to
/// store them safely; the slow password hashing is only needed for guessable secrets.
/// </summary>
public class SecureTokenService : ISecureTokenService
{
    private const int TokenByteLength = 32;

    public string GenerateToken() => WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(TokenByteLength));

    public string ComputeHash(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token))).ToLowerInvariant();
}
