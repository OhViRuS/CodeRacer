namespace CodeRacer.Server.Interfaces;

/// <summary>Creates secret tokens and the hashes that are stored instead of them.</summary>
public interface ISecureTokenService
{
    /// <summary>Creates a new random, URL-safe token.</summary>
    string GenerateToken();

    /// <summary>Hashes a token (SHA-256, lowercase hexadecimal) for storing and lookup.</summary>
    string ComputeHash(string token);
}
